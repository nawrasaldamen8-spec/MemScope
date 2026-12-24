using MemScope.Core.Contracts;
using MemScope.Core.Models.Simulation;

namespace MemScope.UI.State;

/// <summary>
/// Holds shared simulation configuration, workload, and playback state across UI tabs.
/// </summary>
public sealed class SimulatorSessionState
{
    private readonly IVirtualMemorySimulator _simulator;
    private readonly IWorkloadGenerator _workloadGenerator;

    public SimulatorSessionState(
        IVirtualMemorySimulator simulator,
        IWorkloadGenerator workloadGenerator)
    {
        _simulator = simulator;
        _workloadGenerator = workloadGenerator;

        Config = new SimulationConfig(
            virtualAddressBits: 16,
            pageSizeBytes: 256,
            frameCount: 3,
            tlbSize: 2,
            algorithm: ReplacementAlgorithm.Lru);

        Addresses = _workloadGenerator.GeneratePreset(WorkloadPreset.LocalityOfReference, Config);
        ReferenceInput = FormatPageNumbers(Addresses, Config.PageSizeBytes);
        InputIsPageNumbers = true;
        RunSimulation();
    }

    public event Action? OnChange;

    public SimulationConfig Config { get; private set; }
    public IReadOnlyList<long> Addresses { get; private set; }
    public SimulationResult? Result { get; private set; }
    public string ReferenceInput { get; set; }
    public bool InputIsPageNumbers { get; set; }
    public string? InputError { get; private set; }
    public int CurrentStepIndex { get; private set; }
    public double SpeedMultiplier { get; private set; } = SimulationTiming.DefaultSpeed;
    public bool FollowCamera { get; private set; }
    public bool IsPlaying { get; private set; }
    public bool IsPaused { get; private set; }

    public void SetSpeed(double speed)
    {
        double clamped = Math.Round(SimulationTiming.ClampSpeed(speed), 2);
        if (Math.Abs(clamped - SpeedMultiplier) < 0.001)
        {
            return;
        }

        SpeedMultiplier = clamped;
        NotifyStateChanged();
    }

    public void SetFollowCamera(bool enabled)
    {
        if (FollowCamera == enabled)
        {
            return;
        }

        FollowCamera = enabled;
        NotifyStateChanged();
    }

    public void ToggleFollowCamera() => SetFollowCamera(!FollowCamera);

    public void SetPaused(bool paused)
    {
        if (IsPaused == paused)
        {
            return;
        }

        IsPaused = paused;
        NotifyStateChanged();
    }

    public void TogglePause() => SetPaused(!IsPaused);

    public SimulationStep? CurrentStep =>
        Result is not null && CurrentStepIndex >= 0 && CurrentStepIndex < Result.Steps.Count
            ? Result.Steps[CurrentStepIndex]
            : null;

    public bool CanStepForward => Result is not null && CurrentStepIndex < Result.Steps.Count - 1;
    public bool CanStepBackward => Result is not null && CurrentStepIndex > 0;

    public void UpdateConfig(
        ReplacementAlgorithm algorithm,
        int frameCount,
        int tlbSize,
        int pageSizeBytes = 256)
    {
        Config = new SimulationConfig(
            virtualAddressBits: 16,
            pageSizeBytes: pageSizeBytes,
            frameCount: frameCount,
            tlbSize: tlbSize,
            algorithm: algorithm);

        if (ApplyReferenceInput())
        {
            RunSimulation();
        }
        NotifyStateChanged();
    }

    public void LoadPreset(WorkloadPreset preset)
    {
        IsPlaying = false;
        IsPaused = false;
        Addresses = _workloadGenerator.GeneratePreset(preset, Config);
        InputIsPageNumbers = true;
        ReferenceInput = FormatPageNumbers(Addresses, Config.PageSizeBytes);
        InputError = null;
        RunSimulation();
        NotifyStateChanged();
    }

    public void ApplyInputAndRun()
    {
        IsPlaying = false;
        IsPaused = false;
        if (ApplyReferenceInput())
        {
            RunSimulation();
        }
        NotifyStateChanged();
    }

    public void AppendPageAndRun(int pageNumber)
    {
        IsPlaying = false;
        IsPaused = false;
        if (!InputIsPageNumbers)
        {
            InputIsPageNumbers = true;
            ReferenceInput = FormatPageNumbers(Addresses, Config.PageSizeBytes);
        }

        ReferenceInput = string.IsNullOrWhiteSpace(ReferenceInput)
            ? pageNumber.ToString()
            : $"{ReferenceInput.TrimEnd(',', ' ')}, {pageNumber}";

        if (ApplyReferenceInput())
        {
            RunSimulation();
            if (Result is not null && Result.Steps.Count > 0)
            {
                CurrentStepIndex = Result.Steps.Count - 1;
            }
        }

        NotifyStateChanged();
    }

    public void StepForward()
    {
        IsPaused = false;
        if (!CanStepForward)
        {
            IsPlaying = false;
            NotifyStateChanged();
            return;
        }

        CurrentStepIndex++;
        if (!CanStepForward)
        {
            IsPlaying = false;
        }
        NotifyStateChanged();
    }

    public void StepBackward()
    {
        IsPlaying = false;
        IsPaused = false;
        if (CanStepBackward)
        {
            CurrentStepIndex--;
            NotifyStateChanged();
        }
    }

    public void SelectStep(int index)
    {
        if (Result is null || index < 0 || index >= Result.Steps.Count)
        {
            return;
        }

        IsPlaying = false;
        IsPaused = false;
        CurrentStepIndex = index;
        NotifyStateChanged();
    }

    public void ResetPlayback()
    {
        IsPlaying = false;
        IsPaused = false;
        CurrentStepIndex = 0;
        NotifyStateChanged();
    }

    public void SetPlaying(bool playing)
    {
        if (playing)
        {
            bool wasPaused = IsPaused;
            IsPaused = false;

            if (Result is null || Result.Steps.Count <= 1)
            {
                IsPlaying = false;
                NotifyStateChanged();
                return;
            }

            if (SpeedMultiplier <= SimulationTiming.MinSpeed)
            {
                SpeedMultiplier = SimulationTiming.DefaultSpeed;
            }

            if (!CanStepForward)
            {
                CurrentStepIndex = 0;
            }
            else if (!wasPaused)
            {
                CurrentStepIndex++;
            }
        }
        else
        {
            IsPaused = false;
        }

        IsPlaying = playing && Result is not null && Result.Steps.Count > 1;
        NotifyStateChanged();
    }

    private bool ApplyReferenceInput()
    {
        if (_workloadGenerator.TryParseReferenceString(
            ReferenceInput, Config, out IReadOnlyList<long> parsed, out string? error, InputIsPageNumbers))
        {
            Addresses = parsed;
            InputError = null;
            return true;
        }

        InputError = error;
        return false;
    }

    private void RunSimulation()
    {
        Result = _simulator.Run(Config, Addresses);
        CurrentStepIndex = 0;
        IsPlaying = false;
    }

    private static string FormatPageNumbers(IReadOnlyList<long> addresses, int pageSize) =>
        string.Join(", ", addresses.Select(a => a / pageSize));

    private void NotifyStateChanged() => OnChange?.Invoke();
}
