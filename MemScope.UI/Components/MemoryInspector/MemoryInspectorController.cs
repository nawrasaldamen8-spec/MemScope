using System.Text;
using MemScope.Core.Contracts;
using MemScope.Core.Models.Desktop;
using MemScope.UI.State;

namespace MemScope.UI.Components.MemoryInspector;

internal sealed class MemoryInspectorController : IDisposable
{
    private readonly IProcessMemoryEditor _editor;
    private readonly Action _onChanged;

    private CancellationTokenSource? _scanCts;
    private bool _disposed;
    private int _requestVersion;

    public MemoryInspectorController(IProcessMemoryEditor editor, Action onChanged)
    {
        _editor = editor;
        _onChanged = onChanged;
    }

    public IReadOnlyList<InspectableProcess> Processes { get; private set; } = [];
    public int SelectedProcessId { get; private set; }
    public bool IsStringMode { get; private set; }
    public TextEncodingKind EncodingKind { get; private set; } = TextEncodingKind.Utf8;
    public TextEncodingKind ScannedEncoding { get; private set; } = TextEncodingKind.Utf8;
    public int ScannedMaxByteLength { get; private set; }
    public string ScanInput { get; set; } = string.Empty;
    public bool HasScanned { get; private set; }
    public IReadOnlyList<MemoryMatch> Matches { get; private set; } = [];
    public MemoryMatch? SelectedMatch { get; private set; }
    public string EditValue { get; set; } = string.Empty;
    public MemoryEditResult? LastEditResult { get; private set; }
    public IReadOnlyList<MemoryEditRecord> History { get; private set; } = [];
    public string? ErrorMessage { get; private set; }
    public string? BusyAction { get; private set; }
    public bool IsBusy => BusyAction is not null;

    public async Task RefreshProcessesAsync()
    {
        if (IsBusy || _disposed) return;

        int version = ++_requestVersion;
        BusyAction = "Refreshing...";
        ErrorMessage = null;
        _onChanged();

        try
        {
            IReadOnlyList<InspectableProcess> list = await Task.Run(_editor.GetInspectableProcesses);
            if (_disposed || version != _requestVersion) return;

            Processes = list;
            if (list.Count == 0)
            {
                ErrorMessage = "No user-facing windowed applications found. Open a target app (e.g. MemScope.PracticeTarget) and click Refresh.";
            }

            if (SelectedProcessId > 0 && !Processes.Any(p => p.ProcessId == SelectedProcessId))
            {
                ClearScanState();
                SelectedProcessId = 0;
                History = [];
            }
        }
        catch (Exception ex)
        {
            if (!_disposed && version == _requestVersion) ErrorMessage = ex.Message;
        }
        finally
        {
            if (version == _requestVersion) BusyAction = null;
            if (!_disposed) _onChanged();
        }
    }

    public async Task HandleProcessChangedAsync(int pid)
    {
        if (_disposed) return;

        CancelInFlightScan();
        int version = ++_requestVersion;
        SelectedProcessId = pid;
        ClearScanState();
        History = [];
        _onChanged();

        if (pid <= 0) return;

        try
        {
            IReadOnlyList<MemoryEditRecord> hist = await Task.Run(() => _editor.GetEditHistory(pid));
            if (!_disposed && version == _requestVersion)
            {
                History = hist;
                _onChanged();
            }
        }
        catch (Exception ex)
        {
            if (!_disposed && version == _requestVersion)
            {
                ErrorMessage = ex.Message;
                _onChanged();
            }
        }
    }

    public void HandleModeChanged(bool isString)
    {
        if (IsStringMode == isString) return;
        CancelInFlightScan();
        _requestVersion++;
        IsStringMode = isString;
        ScanInput = string.Empty;
        ClearScanState();
        _onChanged();
    }

    public void HandleEncodingChanged(TextEncodingKind encoding)
    {
        if (EncodingKind == encoding) return;
        CancelInFlightScan();
        _requestVersion++;
        EncodingKind = encoding;
        ClearScanState();
        _onChanged();
    }

    public void ResetScan()
    {
        CancelInFlightScan();
        _requestVersion++;
        ClearScanState();
        _onChanged();
    }

    public async Task ExecuteScanAsync()
    {
        if (IsBusy || _disposed || SelectedProcessId <= 0) return;

        int parsedInt = 0;
        if (!IsStringMode && !int.TryParse(ScanInput, out parsedInt))
        {
            ErrorMessage = "Enter a valid 32-bit integer value.";
            return;
        }

        if (IsStringMode && string.IsNullOrEmpty(ScanInput))
        {
            ErrorMessage = "Enter non-empty target text to scan.";
            return;
        }

        CancelInFlightScan();
        var cts = new CancellationTokenSource();
        _scanCts = cts;
        CancellationToken token = cts.Token;

        int pid = SelectedProcessId;
        bool isFirstScan = Matches.Count == 0;
        IReadOnlyList<long>? prev = isFirstScan ? null : Matches.Select(m => m.Address).ToArray();
        TextEncodingKind enc = EncodingKind;
        string textTarget = ScanInput;
        int version = ++_requestVersion;
        BusyAction = "Scanning...";
        ErrorMessage = null;
        _onChanged();

        try
        {
            IReadOnlyList<MemoryMatch> found = await Task.Run(() => IsStringMode
                ? _editor.ScanString(pid, textTarget, enc, prev, token)
                : _editor.ScanInt32(pid, parsedInt, prev, token), token);

            if (_disposed || version != _requestVersion) return;

            HasScanned = true;
            Matches = found;
            SelectedMatch = null;
            EditValue = string.Empty;

            if (IsStringMode && isFirstScan)
            {
                ScannedEncoding = enc;
                ScannedMaxByteLength = ByteFormatter.GetEncodedByteCount(textTarget, enc);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (!_disposed && version == _requestVersion)
            {
                ErrorMessage = ex.Message;
                Matches = [];
                SelectedMatch = null;
            }
        }
        finally
        {
            if (version == _requestVersion) BusyAction = null;
            if (!_disposed) _onChanged();
        }
    }

    public async Task SelectMatchAsync(MemoryMatch match)
    {
        if (IsBusy || _disposed || SelectedProcessId <= 0) return;

        int version = ++_requestVersion;
        int pid = SelectedProcessId;
        BusyAction = "Inspecting...";
        ErrorMessage = null;
        _onChanged();

        try
        {
            PageProtectionInfo fresh = await Task.Run(() => _editor.InspectPageProtection(pid, match.Address));
            if (_disposed || version != _requestVersion) return;

            SelectedMatch = match with { Protection = fresh };
            EditValue = match.CurrentDisplayValue;
            if (IsStringMode && ScannedMaxByteLength <= 0)
            {
                ScannedMaxByteLength = ByteFormatter.GetEncodedByteCount(match.CurrentDisplayValue, ScannedEncoding);
            }
        }
        catch (Exception ex)
        {
            if (!_disposed && version == _requestVersion) ErrorMessage = ex.Message;
        }
        finally
        {
            if (version == _requestVersion) BusyAction = null;
            if (!_disposed) _onChanged();
        }
    }

    public async Task ApplyEditAsync()
    {
        if (IsBusy || _disposed || SelectedMatch is null || SelectedProcessId <= 0) return;

        int pid = SelectedProcessId;
        long address = SelectedMatch.Address;
        string requestedText = EditValue;
        int newInt = 0;
        if (!IsStringMode && !int.TryParse(EditValue, out newInt))
        {
            ErrorMessage = "Enter a valid 32-bit integer value.";
            return;
        }

        int version = ++_requestVersion;
        BusyAction = "Writing...";
        ErrorMessage = null;
        _onChanged();

        try
        {
            MemoryEditResult result = IsStringMode
                ? await Task.Run(() => _editor.WriteString(pid, address, requestedText, ScannedEncoding, ScannedMaxByteLength))
                : await Task.Run(() => _editor.WriteInt32(pid, address, newInt));

            PageProtectionInfo fresh = await Task.Run(() => _editor.InspectPageProtection(pid, address));
            IReadOnlyList<MemoryEditRecord> hist = await Task.Run(() => _editor.GetEditHistory(pid));

            if (_disposed || version != _requestVersion) return;

            LastEditResult = result;
            History = hist;
            if (result.Success)
            {
                string updatedDisplay = IsStringMode ? requestedText : newInt.ToString();
                string updatedContext = IsStringMode ? requestedText : $"Int32: {newInt}";
                UpdateMatchDisplay(address, updatedDisplay, updatedContext, fresh);
            }
            else
            {
                SelectedMatch = SelectedMatch with { Protection = fresh };
                if (result.ArchitectureSummary is null) ErrorMessage = result.ErrorMessage;
            }
        }
        catch (Exception ex)
        {
            if (!_disposed && version == _requestVersion) ErrorMessage = ex.Message;
        }
        finally
        {
            if (version == _requestVersion) BusyAction = null;
            if (!_disposed) _onChanged();
        }
    }

    public async Task UndoEditAsync(Guid editId)
    {
        if (IsBusy || _disposed || SelectedProcessId <= 0) return;

        MemoryEditRecord? rec = History.FirstOrDefault(r => r.EditId == editId);
        int pid = SelectedProcessId;
        int version = ++_requestVersion;
        BusyAction = "Restoring...";
        ErrorMessage = null;
        _onChanged();

        try
        {
            MemoryEditResult result = await Task.Run(() => _editor.UndoEdit(pid, editId));
            IReadOnlyList<MemoryEditRecord> hist = await Task.Run(() => _editor.GetEditHistory(pid));
            PageProtectionInfo? fresh = SelectedMatch is not null
                ? await Task.Run(() => _editor.InspectPageProtection(pid, SelectedMatch.Address))
                : null;

            if (_disposed || version != _requestVersion) return;

            LastEditResult = result;
            History = hist;

            if (result.Success && rec is not null)
            {
                string restored = DecodeOriginalValue(rec.OriginalBytes);
                if (fresh is not null && SelectedMatch is not null && SelectedMatch.Address == rec.Address)
                {
                    UpdateMatchDisplay(rec.Address, restored, IsStringMode ? restored : $"Int32: {restored}", fresh);
                    EditValue = restored;
                }
            }
            else if (fresh is not null && SelectedMatch is not null)
            {
                SelectedMatch = SelectedMatch with { Protection = fresh };
                if (!result.Success && result.ArchitectureSummary is null) ErrorMessage = result.ErrorMessage;
            }
        }
        catch (Exception ex)
        {
            if (!_disposed && version == _requestVersion) ErrorMessage = ex.Message;
        }
        finally
        {
            if (version == _requestVersion) BusyAction = null;
            if (!_disposed) _onChanged();
        }
    }

    private void UpdateMatchDisplay(long address, string displayValue, string contextPreview, PageProtectionInfo fresh)
    {
        var updatedList = Matches.ToArray();
        for (int i = 0; i < updatedList.Length; i++)
        {
            if (updatedList[i].Address == address)
            {
                updatedList[i] = updatedList[i] with
                {
                    CurrentDisplayValue = displayValue,
                    ContextPreview = contextPreview,
                    Protection = fresh
                };
            }
        }
        Matches = updatedList;

        if (SelectedMatch is not null && SelectedMatch.Address == address)
        {
            SelectedMatch = SelectedMatch with
            {
                CurrentDisplayValue = displayValue,
                ContextPreview = contextPreview,
                Protection = fresh
            };
        }
    }

    private string DecodeOriginalValue(byte[] originalBytes)
    {
        if (!IsStringMode && originalBytes.Length >= 4)
        {
            return BitConverter.ToInt32(originalBytes, 0).ToString();
        }

        Encoding enc = ScannedEncoding == TextEncodingKind.Utf16 ? Encoding.Unicode : Encoding.UTF8;
        return enc.GetString(originalBytes).TrimEnd('\0');
    }

    private void ClearScanState()
    {
        HasScanned = false;
        Matches = [];
        SelectedMatch = null;
        EditValue = string.Empty;
        LastEditResult = null;
        ErrorMessage = null;
        ScannedMaxByteLength = 0;
    }

    private void CancelInFlightScan()
    {
        _scanCts?.Cancel();
        _scanCts?.Dispose();
        _scanCts = null;
    }

    private static int GetByteCount(string text, TextEncodingKind encoding) =>
        ByteFormatter.GetEncodedByteCount(text, encoding);

    public void Dispose()
    {
        _disposed = true;
        _requestVersion++;
        CancelInFlightScan();
    }
}
