using MemScope.Core.Engine;
using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Tests;

public sealed class SimulationNarratorTests
{
    [Fact]
    public void Describe_TlbHit_IncludesPageFrameAndOffset()
    {
        string text = SimulationNarrator.Describe(3, 12, StepOutcome.TlbHit, 1, null, false);

        Assert.Contains("TLB Hit", text);
        Assert.Contains("Page 3", text);
        Assert.Contains("Frame 1", text);
        Assert.Contains("12", text);
    }

    [Fact]
    public void Describe_PageFaultWithTlbEviction_MentionsBothVictimAndTlbInvalidation()
    {
        string text = SimulationNarrator.Describe(5, 0, StepOutcome.PageFault, 2, evictedPageNumber: 1, evictedFromTlb: true);

        Assert.Contains("Page Fault", text);
        Assert.Contains("Evicted Page 1", text);
        Assert.Contains("loaded Page 5", text);
        Assert.Contains("invalidated from the TLB", text);
    }
}
