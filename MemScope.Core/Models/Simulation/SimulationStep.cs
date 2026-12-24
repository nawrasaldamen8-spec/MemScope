namespace MemScope.Core.Models.Simulation;

public sealed record TlbEntry(int PageNumber, int FrameNumber, int LastUsedStep);

public sealed record PageTableEntry(int PageNumber, int? FrameNumber, bool IsValid);

public sealed record FrameEntry(int FrameNumber, int? PageNumber, int LoadedAtStep, int LastAccessedStep);

public sealed record SimulationStep(
    int StepIndex,
    long VirtualAddress,
    int PageNumber,
    long Offset,
    StepOutcome Outcome,
    int FrameNumber,
    int? EvictedPageNumber,
    bool EvictedFromTlb,
    double AccessTimeNs,
    IReadOnlyList<TlbEntry> TlbSnapshot,
    IReadOnlyList<PageTableEntry> PageTableSnapshot,
    IReadOnlyList<FrameEntry> FramesSnapshot,
    string Narrative);
