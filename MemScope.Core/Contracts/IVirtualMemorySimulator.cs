using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Contracts;

/// <summary>
/// Executes virtual memory simulations, algorithm comparisons, and optimal frame diagnostics.
/// </summary>
public interface IVirtualMemorySimulator
{
    SimulationResult Run(SimulationConfig config, IReadOnlyList<long> virtualAddresses);

    AlgorithmComparisonResult CompareAlgorithms(SimulationConfig config, IReadOnlyList<long> virtualAddresses);

    FrameAnalysisResult AnalyzeOptimalFrames(
        SimulationConfig config,
        IReadOnlyList<long> virtualAddresses,
        int maxFramesToTest);
}
