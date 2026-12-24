namespace MemScope.Core.Models.Simulation;

public enum ReplacementAlgorithm
{
    Fifo,
    Lru,
    Optimal
}

public enum WorkloadPreset
{
    Thrashing,
    BeladysAnomaly,
    LocalityOfReference
}

public enum StepOutcome
{
    TlbHit,
    PageHit,
    PageFault
}
