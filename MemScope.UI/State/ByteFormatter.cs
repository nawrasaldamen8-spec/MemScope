using System.Globalization;
using System.Text;
using MemScope.Core.Models.Desktop;

namespace MemScope.UI.State;

internal static class ByteFormatter
{
    private const double BytesPerGiB = 1024.0 * 1024.0 * 1024.0;

    public static string FormatGiB(long bytes) =>
        $"{(Math.Max(0L, bytes) / BytesPerGiB).ToString("0.00", CultureInfo.InvariantCulture)} GiB";

    public static double SafePercent(long part, long total) =>
        total > 0 ? Math.Clamp((double)part / total * 100.0, 0.0, 100.0) : 0.0;

    public static int GetEncodedByteCount(string? text, TextEncodingKind encoding) =>
        string.IsNullOrEmpty(text)
            ? 0
            : encoding == TextEncodingKind.Utf16
                ? Encoding.Unicode.GetByteCount(text)
                : Encoding.UTF8.GetByteCount(text);
}
