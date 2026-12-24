using System.ComponentModel;
using MemScope.Core.Contracts;
using MemScope.Core.Models.Desktop;
using MemScope.UI.State;

namespace MemScope.UI.Components.SystemMonitor;

internal sealed class TelemetryPollingController : IDisposable
{
    public const int MaxSamples = 60;

    private readonly ISystemMemoryMonitor _monitor;
    private readonly IProcessLifecycleService? _lifecycle;
    private readonly Func<Func<Task>, Task> _dispatchAsync;
    private readonly Action _onChanged;

    private readonly List<double> _ramSeries = new(MaxSamples);
    private readonly List<double> _faultSeries = new(MaxSamples);
    private CancellationTokenSource? _pollCts;
    private int _resetVersion;
    private bool _disposed;

    public TelemetryPollingController(
        ISystemMemoryMonitor monitor,
        IProcessLifecycleService? lifecycle,
        Func<Func<Task>, Task> dispatchAsync,
        Action onChanged)
    {
        _monitor = monitor;
        _lifecycle = lifecycle;
        _dispatchAsync = dispatchAsync;
        _onChanged = onChanged;
    }

    public MemoryTelemetrySnapshot? Latest { get; private set; }
    public IReadOnlyList<double> RamSeries => _ramSeries;
    public IReadOnlyList<double> FaultSeries => _faultSeries;
    public IReadOnlyList<TopMemoryProcess> TopProcesses { get; private set; } = [];
    public int SampleCount => _ramSeries.Count;
    public int IntervalMs { get; private set; } = 1000;
    public bool IsPaused { get; private set; }
    public bool IsActionBusy { get; private set; }
    public string? ErrorMessage { get; private set; }
    public string? ActionFeedback { get; private set; }
    public bool ActionIsError { get; private set; }

    public async Task InitializeAsync()
    {
        await SampleOnceAsync();
        StartPolling();
    }

    public async Task TogglePauseAsync()
    {
        IsPaused = !IsPaused;
        if (IsPaused)
        {
            StopPolling();
            _onChanged();
            return;
        }

        await SampleOnceAsync();
        StartPolling();
        _onChanged();
    }

    public void ChangeInterval(int intervalMs)
    {
        IntervalMs = intervalMs is 1000 or 2000 or 5000 ? intervalMs : 1000;
        if (!IsPaused)
        {
            StartPolling();
        }
        _onChanged();
    }

    public async Task ResetAsync()
    {
        _resetVersion++;
        StopPolling();
        _ramSeries.Clear();
        _faultSeries.Clear();
        Latest = null;
        ErrorMessage = null;
        await SampleOnceAsync();
        if (!IsPaused)
        {
            StartPolling();
        }
        _onChanged();
    }

    private void StartPolling()
    {
        StopPolling();
        if (_disposed || IsPaused)
        {
            return;
        }

        var cts = new CancellationTokenSource();
        _pollCts = cts;
        CancellationToken token = cts.Token;
        int interval = IntervalMs;

        _ = Task.Run(async () =>
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(interval));
            try
            {
                while (await timer.WaitForNextTickAsync(token))
                {
                    if (_disposed || token.IsCancellationRequested)
                    {
                        break;
                    }

                    int version = _resetVersion;
                    MemoryTelemetrySnapshot? snap = ReadSnapshotSafe(out string? err);
                    IReadOnlyList<TopMemoryProcess>? topProcs = ReadTopProcessesSafe();
                    if (_disposed || token.IsCancellationRequested || version != _resetVersion)
                    {
                        break;
                    }

                    try
                    {
                        await _dispatchAsync(() =>
                        {
                            if (_disposed || token.IsCancellationRequested || version != _resetVersion)
                            {
                                return Task.CompletedTask;
                            }

                            ApplySnapshot(snap, err);
                            if (topProcs is not null)
                            {
                                TopProcesses = topProcs;
                            }
                            _onChanged();
                            return Task.CompletedTask;
                        });
                    }
                    catch (ObjectDisposedException)
                    {
                        break;
                    }
                    catch (InvalidOperationException)
                    {
                        break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
        }, token);
    }

    private async Task SampleOnceAsync()
    {
        if (_disposed)
        {
            return;
        }

        int version = _resetVersion;
        (MemoryTelemetrySnapshot? snap, string? err, IReadOnlyList<TopMemoryProcess>? topProcs) = await Task.Run(() =>
        {
            MemoryTelemetrySnapshot? s = ReadSnapshotSafe(out string? e);
            IReadOnlyList<TopMemoryProcess>? procs = ReadTopProcessesSafe();
            return (s, e, procs);
        });

        if (!_disposed && version == _resetVersion)
        {
            ApplySnapshot(snap, err);
            if (topProcs is not null)
            {
                TopProcesses = topProcs;
            }
        }
    }

    public Task RefreshProcessesAsync() =>
        RunLifecycleActionAsync(() =>
        {
            IReadOnlyList<TopMemoryProcess>? procs = ReadTopProcessesSafe();
            return (new ProcessActionResult(true), procs, ReadSnapshotSafe(out _));
        }, clearFeedback: true);

    public Task PauseAndTrimAsync(int pid) =>
        RunLifecycleActionAsync(() =>
        {
            ProcessActionResult res = _lifecycle is not null
                ? _lifecycle.SuspendAndTrim(pid)
                : new ProcessActionResult(false, "Process lifecycle service unavailable.");
            return (res, ReadTopProcessesSafe(), ReadSnapshotSafe(out _));
        });

    public Task ResumeAsync(int pid) =>
        RunLifecycleActionAsync(() =>
        {
            ProcessActionResult res = _lifecycle is not null
                ? _lifecycle.ResumeProcess(pid)
                : new ProcessActionResult(false, "Process lifecycle service unavailable.");
            return (res, ReadTopProcessesSafe(), ReadSnapshotSafe(out _));
        });

    public Task KillAsync(int pid) =>
        RunLifecycleActionAsync(() =>
        {
            ProcessActionResult res = _lifecycle is not null
                ? _lifecycle.TerminateProcess(pid)
                : new ProcessActionResult(false, "Process lifecycle service unavailable.");
            return (res, ReadTopProcessesSafe(), ReadSnapshotSafe(out _));
        });

    private async Task RunLifecycleActionAsync(
        Func<(ProcessActionResult Result, IReadOnlyList<TopMemoryProcess>? Procs, MemoryTelemetrySnapshot? Snap)> action,
        bool clearFeedback = false)
    {
        if (_disposed || IsActionBusy || _lifecycle is null)
        {
            return;
        }

        IsActionBusy = true;
        if (clearFeedback)
        {
            ActionFeedback = null;
            ActionIsError = false;
        }
        _onChanged();

        try
        {
            (ProcessActionResult result, IReadOnlyList<TopMemoryProcess>? procs, MemoryTelemetrySnapshot? snap) =
                await Task.Run(action);

            if (_disposed)
            {
                return;
            }

            if (procs is not null)
            {
                TopProcesses = procs;
            }

            if (snap is not null)
            {
                ApplySnapshot(snap, null);
            }

            ActionFeedback = result.ErrorMessage;
            ActionIsError = !result.Success;
        }
        finally
        {
            IsActionBusy = false;
            if (!_disposed)
            {
                _onChanged();
            }
        }
    }

    private IReadOnlyList<TopMemoryProcess>? ReadTopProcessesSafe()
    {
        if (_lifecycle is null)
        {
            return null;
        }

        try
        {
            return _lifecycle.GetTopMemoryConsumers(50);
        }
        catch
        {
            return null;
        }
    }

    private MemoryTelemetrySnapshot? ReadSnapshotSafe(out string? error)
    {
        error = null;
        try
        {
            return _monitor.GetCurrentTelemetry();
        }
        catch (Win32Exception ex)
        {
            error = $"Telemetry read failed: {ex.Message}";
            return null;
        }
        catch (ObjectDisposedException)
        {
            return null;
        }
    }

    private void ApplySnapshot(MemoryTelemetrySnapshot? snap, string? error)
    {
        if (error is not null)
        {
            ErrorMessage = error;
            return;
        }

        if (snap is null)
        {
            return;
        }

        Latest = snap;
        ErrorMessage = null;

        if (_ramSeries.Count >= MaxSamples)
        {
            _ramSeries.RemoveAt(0);
            _faultSeries.RemoveAt(0);
        }

        _ramSeries.Add(ByteFormatter.SafePercent(snap.UsedPhysicalBytes, snap.TotalPhysicalBytes));
        double faults = double.IsFinite(snap.PageFaultsPerSec) ? Math.Max(0.0, snap.PageFaultsPerSec) : 0.0;
        _faultSeries.Add(faults);
    }

    private void StopPolling()
    {
        _pollCts?.Cancel();
        _pollCts?.Dispose();
        _pollCts = null;
    }

    public void Dispose()
    {
        _disposed = true;
        StopPolling();
    }
}
