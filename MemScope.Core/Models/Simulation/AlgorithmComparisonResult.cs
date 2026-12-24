namespace MemScope.Core.Models.Simulation;

public sealed record AlgorithmMetrics(
    ReplacementAlgorithm Algorithm,
    SimulationSummary Summary,
    EatBreakdown Eat);

public sealed record AlgorithmComparisonResult(IReadOnlyList<AlgorithmMetrics> Results);

public sealed record FrameAnalysisPoint(
    int FrameCount,
    int PageFaults,
    double PageFaultRate,
    double EffectiveAccessTimeNs);

public sealed record FrameAnalysisResult(
    IReadOnlyList<FrameAnalysisPoint> Points,
    int RecommendedOptimalFrames,
    int? ThrashingThresholdFrames,
    string RecommendationSummary);
