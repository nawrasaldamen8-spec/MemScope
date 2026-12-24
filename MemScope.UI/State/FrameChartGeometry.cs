using System.Globalization;
using MemScope.Core.Models.Simulation;

namespace MemScope.UI.State;

internal static class FrameChartGeometry
{
    public const double ViewWidth = 520;
    public const double ViewHeight = 220;
    public const double PlotLeft = 44;
    public const double PlotRight = 500;
    public const double PlotTop = 22;
    public const double PlotBottom = 188;

    public sealed record ChartPoint(
        int FrameCount,
        int PageFaults,
        double FaultRate,
        double EatNs,
        double X,
        double Y,
        bool IsOptimal,
        bool IsThrashing,
        bool IsCurrent);

    public sealed record GridTick(double Y, int Label);

    public sealed record ChartLayout(
        IReadOnlyList<ChartPoint> Points,
        IReadOnlyList<GridTick> YTicks,
        string PolylinePoints,
        double ThrashingWidth,
        int OptimalFrames,
        double OptimalX,
        double OptimalY,
        string OptimalAnchor);

    public static ChartLayout Build(FrameAnalysisResult? analysis, int currentFrameCount)
    {
        if (analysis is null || analysis.Points.Count == 0)
        {
            return new ChartLayout([], [], string.Empty, 0, 0, 0, 0, "middle");
        }

        IReadOnlyList<FrameAnalysisPoint> raw = analysis.Points;
        int minFrame = raw[0].FrameCount;
        int maxFrame = raw[^1].FrameCount;
        int frameRange = maxFrame - minFrame;
        double plotW = PlotRight - PlotLeft;
        double plotH = PlotBottom - PlotTop;

        int minFaults = raw.Min(p => p.PageFaults);
        int maxFaults = Math.Max(1, raw.Max(p => p.PageFaults));
        bool isFlat = minFaults == maxFaults;
        int axisMin = isFlat ? Math.Max(0, minFaults - 1) : 0;
        int axisMax = isFlat ? minFaults + 1 : maxFaults;
        double faultRange = Math.Max(1, axisMax - axisMin);

        var points = new List<ChartPoint>(raw.Count);
        for (int i = 0; i < raw.Count; i++)
        {
            FrameAnalysisPoint p = raw[i];
            double x = frameRange > 0
                ? PlotLeft + ((p.FrameCount - minFrame) / (double)frameRange) * plotW
                : PlotLeft + (plotW / 2.0);

            double y = isFlat
                ? PlotTop + (plotH / 2.0)
                : PlotBottom - ((p.PageFaults - axisMin) / faultRange) * plotH;

            bool isOpt = p.FrameCount == analysis.RecommendedOptimalFrames;
            bool isThrash = analysis.ThrashingThresholdFrames is int thrash && p.FrameCount <= thrash;
            bool isCurr = p.FrameCount == currentFrameCount;

            points.Add(new ChartPoint(
                p.FrameCount, p.PageFaults, p.PageFaultRate, p.EffectiveAccessTimeNs,
                x, y, isOpt, isThrash, isCurr));
        }

        string polyline = string.Join(" ", points.Select(pt => $"{Fmt(pt.X)},{Fmt(pt.Y)}"));

        var ticks = new List<GridTick>(3)
        {
            new(PlotBottom, axisMin),
            new(PlotTop + (plotH / 2.0), (int)Math.Round(axisMin + (faultRange / 2.0))),
            new(PlotTop, axisMax)
        };

        double thrashWidth = 0;
        if (analysis.ThrashingThresholdFrames is int t)
        {
            ChartPoint? match = points.FirstOrDefault(p => p.FrameCount == t) ?? points.LastOrDefault(p => p.FrameCount <= t);
            if (match is not null)
            {
                double stepW = frameRange > 0 ? plotW / frameRange : 24;
                thrashWidth = Math.Max(stepW * 0.45, match.X - PlotLeft);
            }
        }

        ChartPoint optPoint = points.FirstOrDefault(p => p.IsOptimal) ?? points[0];
        string optAnchor = optPoint.FrameCount == maxFrame ? "end" : optPoint.FrameCount == minFrame ? "start" : "middle";

        return new ChartLayout(
            points, ticks, polyline, thrashWidth,
            analysis.RecommendedOptimalFrames, optPoint.X, optPoint.Y, optAnchor);
    }

    public static string Fmt(double value) =>
        value.ToString("0.##", CultureInfo.InvariantCulture);
}
