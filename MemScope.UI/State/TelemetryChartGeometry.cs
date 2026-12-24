using System.Globalization;

namespace MemScope.UI.State;

internal static class TelemetryChartGeometry
{
    private const double BytesPerGiB = 1024.0 * 1024.0 * 1024.0;
    private const double PadX = 6.0;
    private const double PadY = 10.0;

    public sealed record SparklineLayout(
        string PolylinePoints,
        double SingleX,
        double SingleY,
        bool IsSinglePoint,
        double MaxY,
        double Current,
        double Peak,
        double GridTopY,
        double GridMidY,
        double GridBotY);

    public static string FormatGiB(long bytes) =>
        $"{(Math.Max(0L, bytes) / BytesPerGiB).ToString("0.00", CultureInfo.InvariantCulture)} GiB";

    public static double SafePercent(long part, long total) =>
        total > 0 ? Math.Clamp((double)part / total * 100.0, 0.0, 100.0) : 0.0;

    public static SparklineLayout BuildSparkline(
        IReadOnlyList<double> values,
        double minY = 0.0,
        double? fixedMaxY = null,
        double width = 460.0,
        double height = 140.0)
    {
        double gridTop = PadY;
        double gridBot = height - PadY;
        double gridMid = (gridTop + gridBot) / 2.0;

        if (values.Count == 0)
        {
            double emptyMax = fixedMaxY ?? 10.0;
            return new SparklineLayout(string.Empty, 0, 0, false, emptyMax, 0, 0, gridTop, gridMid, gridBot);
        }

        double maxObserved = values.Max();
        double peak = Math.Max(0.0, maxObserved);
        double current = values[^1];
        double maxY = fixedMaxY ?? Math.Max(10.0, peak * 1.15);
        double range = Math.Max(0.0001, maxY - minY);
        double plotW = Math.Max(1.0, width - (PadX * 2.0));
        double plotH = Math.Max(1.0, gridBot - gridTop);

        double MapY(double v) =>
            gridBot - (Math.Clamp((v - minY) / range, 0.0, 1.0) * plotH);

        if (values.Count == 1)
        {
            double sx = width / 2.0;
            double sy = MapY(values[0]);
            return new SparklineLayout(string.Empty, sx, sy, true, maxY, current, peak, gridTop, gridMid, gridBot);
        }

        double stepX = plotW / (values.Count - 1);
        var pts = new string[values.Count];
        for (int i = 0; i < values.Count; i++)
        {
            double x = PadX + (i * stepX);
            double y = MapY(values[i]);
            pts[i] = $"{Fmt(x)},{Fmt(y)}";
        }

        return new SparklineLayout(
            string.Join(' ', pts), 0, 0, false, maxY, current, peak, gridTop, gridMid, gridBot);
    }

    public static string Fmt(double value) =>
        value.ToString("0.##", CultureInfo.InvariantCulture);
}
