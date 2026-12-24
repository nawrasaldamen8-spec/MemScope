using MemScope.Core.Engine;
using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Tests;

public sealed class OptimalFramesAnalyzerTests
{
    private readonly VirtualMemorySimulator _simulator = new();

    [Fact]
    public void AnalyzeOptimalFrames_FindsKneePointAndThrashingThreshold()
    {
        // Working set of 3 pages repeated: 1 & 2 frames thrash (>= 50% faults), 3+ frames drop to 3 faults total.
        int[] pages = [0, 1, 2, 0, 1, 2, 0, 1, 2, 0, 1, 2];
        long[] addresses = pages.Select(p => (long)p * 256).ToArray();
        var config = new SimulationConfig(frameCount: 1, algorithm: ReplacementAlgorithm.Lru);

        FrameAnalysisResult analysis = _simulator.AnalyzeOptimalFrames(config, addresses, maxFramesToTest: 5);

        Assert.Equal(5, analysis.Points.Count);
        Assert.Equal(3, analysis.RecommendedOptimalFrames);
        Assert.Equal(2, analysis.ThrashingThresholdFrames);
        Assert.Contains("3 frame(s)", analysis.RecommendationSummary);
    }

    [Fact]
    public void AnalyzeOptimalFrames_WithInvalidMaxFrames_ThrowsArgumentOutOfRangeException()
    {
        var config = new SimulationConfig();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _simulator.AnalyzeOptimalFrames(config, [0x0100], maxFramesToTest: 0));
    }
}
