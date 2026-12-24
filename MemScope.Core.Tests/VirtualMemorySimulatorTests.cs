using MemScope.Core.Engine;
using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Tests;

public sealed class VirtualMemorySimulatorTests
{
    private readonly VirtualMemorySimulator _simulator = new();

    [Fact]
    public void Run_ExtractsPageAndOffset_AndTracksTlbHits()
    {
        var config = new SimulationConfig(virtualAddressBits: 16, pageSizeBytes: 256, frameCount: 2, tlbSize: 2);
        long[] addresses = [0x0105, 0x010A, 0x0210];

        SimulationResult result = _simulator.Run(config, addresses);

        Assert.Equal(3, result.Steps.Count);
        Assert.Equal(StepOutcome.PageFault, result.Steps[0].Outcome);
        Assert.Equal(1, result.Steps[0].PageNumber);
        Assert.Equal(5, result.Steps[0].Offset);

        Assert.Equal(StepOutcome.TlbHit, result.Steps[1].Outcome);
        Assert.Equal(1, result.Steps[1].PageNumber);
        Assert.Equal(10, result.Steps[1].Offset);

        Assert.Equal(StepOutcome.PageFault, result.Steps[2].Outcome);
        Assert.Equal(1, result.Summary.TlbHits);
        Assert.Equal(2, result.Summary.PageFaults);
    }

    [Fact]
    public void Run_WhenPageIsEvictedFromRam_InvalidatesTlbEntry()
    {
        var config = new SimulationConfig(
            virtualAddressBits: 16,
            pageSizeBytes: 256,
            frameCount: 2,
            tlbSize: 4,
            algorithm: ReplacementAlgorithm.Fifo);

        // Load page 1, page 2, then page 3 (evicts page 1 from RAM & TLB), then access page 1 again (must be PageFault, not TlbHit!)
        long[] addresses = [0x0100, 0x0200, 0x0300, 0x0100];

        SimulationResult result = _simulator.Run(config, addresses);

        SimulationStep evictionStep = result.Steps[2];
        Assert.Equal(1, evictionStep.EvictedPageNumber);
        Assert.True(evictionStep.EvictedFromTlb);
        Assert.DoesNotContain(evictionStep.TlbSnapshot, e => e.PageNumber == 1);

        SimulationStep reAccessStep = result.Steps[3];
        Assert.Equal(StepOutcome.PageFault, reAccessStep.Outcome);
    }

    [Fact]
    public void Run_WithZeroTlbSize_SkipsTlbAndProducesPageHits()
    {
        var config = new SimulationConfig(virtualAddressBits: 16, pageSizeBytes: 256, frameCount: 2, tlbSize: 0);
        long[] addresses = [0x0100, 0x0120];

        SimulationResult result = _simulator.Run(config, addresses);

        Assert.Equal(StepOutcome.PageFault, result.Steps[0].Outcome);
        Assert.Equal(StepOutcome.PageHit, result.Steps[1].Outcome);
        Assert.Empty(result.Steps[1].TlbSnapshot);
        Assert.Equal(0, result.Summary.TlbHits);
    }

    [Fact]
    public void Run_SnapshotsAreIsolatedBetweenSteps()
    {
        var config = new SimulationConfig(virtualAddressBits: 16, pageSizeBytes: 256, frameCount: 2, tlbSize: 2);
        long[] addresses = [0x0100, 0x0200, 0x0300];

        SimulationResult result = _simulator.Run(config, addresses);

        Assert.Null(result.Steps[0].FramesSnapshot[1].PageNumber);
        Assert.Equal(2, result.Steps[1].FramesSnapshot[1].PageNumber);
        Assert.Equal(3, result.Steps[2].FramesSnapshot[0].PageNumber);
    }

    [Fact]
    public void Run_FifoExhibitsBeladysAnomaly_OnClassicSequence()
    {
        int[] pages = [1, 2, 3, 4, 1, 2, 5, 1, 2, 3, 4, 5];
        long[] addresses = pages.Select(p => (long)p * 256).ToArray();

        var config3Frames = new SimulationConfig(frameCount: 3, algorithm: ReplacementAlgorithm.Fifo);
        var config4Frames = new SimulationConfig(frameCount: 4, algorithm: ReplacementAlgorithm.Fifo);

        SimulationResult result3 = _simulator.Run(config3Frames, addresses);
        SimulationResult result4 = _simulator.Run(config4Frames, addresses);

        Assert.Equal(9, result3.Summary.PageFaults);
        Assert.Equal(10, result4.Summary.PageFaults);
    }

    [Fact]
    public void CompareAlgorithms_ReturnsAllThreeAlgorithms_WithOptimalHavingLeastOrEqualFaults()
    {
        int[] pages = [1, 2, 3, 4, 1, 2, 5, 1, 2, 3, 4, 5];
        long[] addresses = pages.Select(p => (long)p * 256).ToArray();
        var config = new SimulationConfig(frameCount: 3);

        AlgorithmComparisonResult comparison = _simulator.CompareAlgorithms(config, addresses);

        Assert.Equal(3, comparison.Results.Count);
        int optimalFaults = comparison.Results.Single(r => r.Algorithm == ReplacementAlgorithm.Optimal).Summary.PageFaults;
        int fifoFaults = comparison.Results.Single(r => r.Algorithm == ReplacementAlgorithm.Fifo).Summary.PageFaults;
        int lruFaults = comparison.Results.Single(r => r.Algorithm == ReplacementAlgorithm.Lru).Summary.PageFaults;

        Assert.True(optimalFaults <= fifoFaults);
        Assert.True(optimalFaults <= lruFaults);
    }
}
