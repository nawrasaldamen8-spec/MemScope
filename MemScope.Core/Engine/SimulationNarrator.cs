using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Engine;

internal static class SimulationNarrator
{
    public static string Describe(
        int pageNumber,
        long offset,
        StepOutcome outcome,
        int frameNumber,
        int? evictedPageNumber,
        bool evictedFromTlb)
    {
        return outcome switch
        {
            StepOutcome.TlbHit =>
                $"TLB Hit: Page {pageNumber} was found in the TLB and mapped directly to Frame {frameNumber} (offset {offset}).",

            StepOutcome.PageHit =>
                $"Page Hit: Page {pageNumber} missed the TLB, was located in the Page Table at Frame {frameNumber}, and was cached in the TLB.",

            StepOutcome.PageFault when evictedPageNumber is int victim =>
                BuildEvictionNarrative(pageNumber, frameNumber, victim, evictedFromTlb),

            StepOutcome.PageFault =>
                $"Page Fault: Page {pageNumber} was not in RAM. Loaded from disk into free Frame {frameNumber}.",

            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unsupported step outcome.")
        };
    }

    private static string BuildEvictionNarrative(
        int loadedPage,
        int frameNumber,
        int victimPage,
        bool evictedFromTlb)
    {
        string tlbNote = evictedFromTlb
            ? $" Page {victimPage} was also invalidated from the TLB."
            : string.Empty;

        return $"Page Fault: RAM is full. Evicted Page {victimPage} from Frame {frameNumber} and loaded Page {loadedPage} from disk.{tlbNote}";
    }
}
