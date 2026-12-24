using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Engine;

internal static class OptimalFramesAnalyzer
{
    public static FrameAnalysisResult Analyze(
        VirtualMemorySimulator simulator,
        SimulationConfig config,
        IReadOnlyList<long> virtualAddresses,
        int maxFramesToTest)
    {
        ArgumentNullException.ThrowIfNull(simulator);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(virtualAddresses);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxFramesToTest, 1);

        if (virtualAddresses.Count == 0)
        {
            throw new ArgumentException("At least one virtual address is required.", nameof(virtualAddresses));
        }

        var points = new List<FrameAnalysisPoint>(maxFramesToTest);
        for (int frameCount = 1; frameCount <= maxFramesToTest; frameCount++)
        {
            var testConfig = new SimulationConfig(
                config.VirtualAddressBits,
                config.PageSizeBytes,
                frameCount,
                config.TlbSize,
                config.TlbAccessTimeNs,
                config.RamAccessTimeNs,
                config.PageFaultTimeNs,
                config.Algorithm);

            SimulationResult result = simulator.Run(testConfig, virtualAddresses);
            points.Add(new FrameAnalysisPoint(
                frameCount,
                result.Summary.PageFaults,
                result.Summary.PageFaultRate,
                result.Eat.EffectiveAccessTimeNs));
        }

        int optimalFrames = FindKneePoint(points);
        int? thrashingThreshold = FindThrashingThreshold(points);
        string summary = BuildRecommendationSummary(optimalFrames, thrashingThreshold);

        return new FrameAnalysisResult(points, optimalFrames, thrashingThreshold, summary);
    }

    private static int FindKneePoint(IReadOnlyList<FrameAnalysisPoint> points)
    {
        if (points.Count == 1)
        {
            return points[0].FrameCount;
        }

        FrameAnalysisPoint first = points[0];
        FrameAnalysisPoint last = points[^1];

        double minFaults = points.Min(p => p.PageFaults);
        double maxFaults = points.Max(p => p.PageFaults);
        double faultRange = maxFaults - minFaults;
        double frameRange = last.FrameCount - first.FrameCount;

        if (faultRange <= 0 || frameRange <= 0)
        {
            return first.FrameCount;
        }

        double x1 = 0.0;
        double y1 = (first.PageFaults - minFaults) / faultRange;
        double x2 = 1.0;
        double y2 = (last.PageFaults - minFaults) / faultRange;
        double dx = x2 - x1;
        double dy = y2 - y1;
        double lineLength = Math.Sqrt((dx * dx) + (dy * dy));

        int bestFrame = first.FrameCount;
        double maxDistance = -1.0;

        foreach (FrameAnalysisPoint point in points)
        {
            double x = (point.FrameCount - first.FrameCount) / frameRange;
            double y = (point.PageFaults - minFaults) / faultRange;
            double distance = Math.Abs(((y2 - y1) * x) - ((x2 - x1) * y) + (x2 * y1) - (y2 * x1)) / lineLength;

            if (distance > maxDistance)
            {
                maxDistance = distance;
                bestFrame = point.FrameCount;
            }
        }

        return bestFrame;
    }

    private static int? FindThrashingThreshold(IReadOnlyList<FrameAnalysisPoint> points)
    {
        int? highestThrashingFrames = null;
        foreach (FrameAnalysisPoint point in points)
        {
            if (point.PageFaultRate >= 0.5)
            {
                highestThrashingFrames = point.FrameCount;
            }
        }

        return highestThrashingFrames;
    }

    private static string BuildRecommendationSummary(int optimalFrames, int? thrashingThreshold)
    {
        string baseMessage = $"Recommended optimal allocation: {optimalFrames} frame(s) (knee point).";
        return thrashingThreshold is int threshold
            ? $"{baseMessage} Thrashing risk detected at or below {threshold} frame(s)."
            : $"{baseMessage} No thrashing risk detected across the tested range.";
    }
}
