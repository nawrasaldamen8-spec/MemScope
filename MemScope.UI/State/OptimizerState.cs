using MemScope.Core.Contracts;
using MemScope.Core.Models.Simulation;

namespace MemScope.UI.State;

internal sealed class OptimizerState
{
    private readonly IVirtualMemorySimulator _simulator;
    private readonly IWorkloadGenerator _workloadGenerator;

    public OptimizerState(IVirtualMemorySimulator simulator, IWorkloadGenerator workloadGenerator)
    {
        _simulator = simulator;
        _workloadGenerator = workloadGenerator;

        Config = new SimulationConfig(
            virtualAddressBits: 16,
            pageSizeBytes: 256,
            frameCount: 3,
            tlbSize: 2,
            tlbAccessTimeNs: 10,
            ramAccessTimeNs: 100,
            pageFaultTimeNs: 8_000_000,
            algorithm: ReplacementAlgorithm.Lru);

        Addresses = _workloadGenerator.GeneratePreset(WorkloadPreset.LocalityOfReference, Config);
        ActivePreset = WorkloadPreset.LocalityOfReference;
        ReferenceInput = FormatPageNumbers(Addresses, Config.PageSizeBytes);
        InputIsPageNumbers = true;
        Recompute(recomputeAnalysis: true);
    }

    public SimulationConfig Config { get; private set; }
    public IReadOnlyList<long> Addresses { get; private set; }
    public WorkloadPreset? ActivePreset { get; private set; }
    public string ReferenceInput { get; set; }
    public bool InputIsPageNumbers { get; set; }
    public string? InputError { get; private set; }
    public int MaxFramesToTest { get; private set; } = 10;
    public SimulationResult? Result { get; private set; }
    public FrameAnalysisResult? FrameAnalysis { get; private set; }

    public void LoadPreset(WorkloadPreset preset)
    {
        ActivePreset = preset;
        Addresses = _workloadGenerator.GeneratePreset(preset, Config);
        InputIsPageNumbers = true;
        ReferenceInput = FormatPageNumbers(Addresses, Config.PageSizeBytes);
        InputError = null;
        Recompute(recomputeAnalysis: true);
    }

    public void ToggleInputMode()
    {
        InputIsPageNumbers = !InputIsPageNumbers;
        ReferenceInput = InputIsPageNumbers
            ? FormatPageNumbers(Addresses, Config.PageSizeBytes)
            : FormatHexAddresses(Addresses);
        InputError = null;
    }

    public void UpdateReferenceInput(string text)
    {
        ReferenceInput = text;
        if (!_workloadGenerator.TryParseReferenceString(
            ReferenceInput, Config, out IReadOnlyList<long> parsed, out string? error, InputIsPageNumbers))
        {
            InputError = error;
            return;
        }

        ActivePreset = null;
        Addresses = parsed;
        InputError = null;
        Recompute(recomputeAnalysis: true);
    }

    public void UpdateParams(
        ReplacementAlgorithm algorithm,
        int frameCount,
        int tlbSize,
        double tlbNs,
        double ramNs,
        double faultNs,
        int maxFramesToTest)
    {
        int clampedFrames = Math.Clamp(frameCount, 1, 20);
        int clampedTlb = Math.Clamp(tlbSize, 0, 8);
        double safeTlbNs = SanitizeNonNegative(tlbNs, Config.TlbAccessTimeNs);
        double safeRamNs = SanitizeNonNegative(ramNs, Config.RamAccessTimeNs);
        double safeFaultNs = SanitizeNonNegative(faultNs, Config.PageFaultTimeNs);
        int nextMaxFrames = Math.Clamp(Math.Max(maxFramesToTest, clampedFrames), 2, 20);

        bool analysisAffected = algorithm != Config.Algorithm
            || clampedTlb != Config.TlbSize
            || Math.Abs(safeTlbNs - Config.TlbAccessTimeNs) > 0.0001
            || Math.Abs(safeRamNs - Config.RamAccessTimeNs) > 0.0001
            || Math.Abs(safeFaultNs - Config.PageFaultTimeNs) > 0.0001
            || nextMaxFrames != MaxFramesToTest;

        MaxFramesToTest = nextMaxFrames;
        Config = new SimulationConfig(
            virtualAddressBits: Config.VirtualAddressBits,
            pageSizeBytes: Config.PageSizeBytes,
            frameCount: clampedFrames,
            tlbSize: clampedTlb,
            tlbAccessTimeNs: safeTlbNs,
            ramAccessTimeNs: safeRamNs,
            pageFaultTimeNs: safeFaultNs,
            algorithm: algorithm);

        Recompute(recomputeAnalysis: analysisAffected || FrameAnalysis is null);
    }

    public void ApplyOptimalFrames()
    {
        if (FrameAnalysis is null || FrameAnalysis.RecommendedOptimalFrames == Config.FrameCount)
        {
            return;
        }

        int optimal = Math.Clamp(FrameAnalysis.RecommendedOptimalFrames, 1, 20);
        Config = new SimulationConfig(
            virtualAddressBits: Config.VirtualAddressBits,
            pageSizeBytes: Config.PageSizeBytes,
            frameCount: optimal,
            tlbSize: Config.TlbSize,
            tlbAccessTimeNs: Config.TlbAccessTimeNs,
            ramAccessTimeNs: Config.RamAccessTimeNs,
            pageFaultTimeNs: Config.PageFaultTimeNs,
            algorithm: Config.Algorithm);

        Recompute(recomputeAnalysis: false);
    }

    private void Recompute(bool recomputeAnalysis)
    {
        if (Addresses.Count == 0)
        {
            Result = null;
            FrameAnalysis = null;
            return;
        }

        MaxFramesToTest = Math.Clamp(Math.Max(MaxFramesToTest, Config.FrameCount), 2, 20);
        Result = _simulator.Run(Config, Addresses);
        if (recomputeAnalysis)
        {
            FrameAnalysis = _simulator.AnalyzeOptimalFrames(Config, Addresses, MaxFramesToTest);
        }
    }

    private static double SanitizeNonNegative(double value, double fallback) =>
        double.IsFinite(value) ? Math.Max(0, value) : fallback;

    private static string FormatPageNumbers(IReadOnlyList<long> addresses, int pageSize) =>
        string.Join(", ", addresses.Select(a => a / pageSize));

    private static string FormatHexAddresses(IReadOnlyList<long> addresses) =>
        string.Join(", ", addresses.Select(a => $"0x{a:X4}"));
}
