namespace MemScope.Core.Models.Simulation;

public sealed record EatBreakdown(
    double TlbHitRate,
    double PageFaultRate,
    double EffectiveAccessTimeNs,
    string FormulaSummary);

public sealed record SimulationSummary(
    int TotalAccesses,
    int TlbHits,
    int TlbMisses,
    int PageHits,
    int PageFaults,
    double HitRatio,
    double PageFaultRate,
    bool IsThrashingDetected);

public sealed record SimulationResult(
    SimulationConfig Config,
    IReadOnlyList<SimulationStep> Steps,
    SimulationSummary Summary,
    EatBreakdown Eat);
