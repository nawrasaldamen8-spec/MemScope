using System.Runtime.InteropServices;
using System.Text;
using MemScope.Core.Models.Desktop;
using MemScope.Desktop.Native;

namespace MemScope.Desktop.Services;

internal static class MemoryPatternScanner
{
    private const int MaxMatches = 500;
    private const int MaxRegionReadBytes = 4 * 1024 * 1024;
    private const int ContextRadiusChars = 16;
    private const ulong Wow64MaxAddress = 0xFFFFFFFFUL;

    public static IReadOnlyList<MemoryMatch> Scan(
        nint processHandle,
        byte[] pattern,
        IReadOnlyList<long>? previousAddresses,
        Func<byte[], int, string> displayFormatter,
        Func<byte[], int, int, string> contextFormatter,
        int contextRadiusBytes = 0,
        CancellationToken cancellationToken = default)
    {
        Kernel32Interop.GetSystemInfo(out SYSTEM_INFO sysInfo);
        int pageSize = sysInfo.dwPageSize > 0 ? (int)sysInfo.dwPageSize : 4096;

        return previousAddresses is null
            ? ScanAllRegions(processHandle, sysInfo, pageSize, pattern, displayFormatter, contextFormatter, cancellationToken)
            : FilterPreviousAddresses(processHandle, previousAddresses, pageSize, pattern, contextRadiusBytes, displayFormatter, contextFormatter, cancellationToken);
    }

    public static string FormatStringContext(
        byte[] buffer,
        int validLength,
        int matchOffset,
        int byteLength,
        TextEncodingKind encoding)
    {
        int safeLen = Math.Clamp(validLength, 0, buffer.Length);
        int radiusBytes = encoding == TextEncodingKind.Utf16 ? ContextRadiusChars * 2 : ContextRadiusChars;
        int start = Math.Max(0, matchOffset - radiusBytes);
        int end = Math.Min(safeLen, matchOffset + byteLength + radiusBytes);

        if (encoding == TextEncodingKind.Utf16)
        {
            if (((matchOffset - start) & 1) != 0)
            {
                start++;
            }
            if (((end - start) & 1) != 0)
            {
                end--;
            }
        }
        else
        {
            while (start < matchOffset && (buffer[start] & 0xC0) == 0x80)
            {
                start++;
            }
            while (end > matchOffset + byteLength && IsIncompleteUtf8Tail(buffer, start, end))
            {
                end--;
            }
        }

        if (end <= start)
        {
            return string.Empty;
        }

        Encoding textEncoding = encoding == TextEncodingKind.Utf16 ? Encoding.Unicode : Encoding.UTF8;
        string raw = textEncoding.GetString(buffer, start, end - start);
        var sb = new StringBuilder(raw.Length);
        foreach (char ch in raw)
        {
            sb.Append(char.IsControl(ch) ? '.' : ch);
        }

        return sb.ToString();
    }

    private static bool IsIncompleteUtf8Tail(byte[] buffer, int start, int end)
    {
        int i = end - 1;
        while (i >= start && (buffer[i] & 0xC0) == 0x80)
        {
            i--;
        }
        if (i < start)
        {
            return false;
        }

        byte lead = buffer[i];
        int expected = lead < 0x80 ? 1
            : (lead & 0xE0) == 0xC0 ? 2
            : (lead & 0xF0) == 0xE0 ? 3
            : (lead & 0xF8) == 0xF0 ? 4
            : 1;
        return (end - i) < expected;
    }

    private static List<MemoryMatch> ScanAllRegions(
        nint processHandle,
        in SYSTEM_INFO sysInfo,
        int pageSize,
        byte[] pattern,
        Func<byte[], int, string> displayFormatter,
        Func<byte[], int, int, string> contextFormatter,
        CancellationToken cancellationToken)
    {
        var matches = new List<MemoryMatch>();
        ulong current = (ulong)sysInfo.lpMinimumApplicationAddress;
        ulong max = (ulong)sysInfo.lpMaximumApplicationAddress;

        if (Kernel32Interop.IsWow64Process(processHandle, out bool isWow64) && isWow64)
        {
            max = Math.Min(max, Wow64MaxAddress);
        }

        nuint mbiSize = (nuint)Marshal.SizeOf<MEMORY_BASIC_INFORMATION>();

        while (current < max && matches.Count < MaxMatches)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (Kernel32Interop.VirtualQueryEx(processHandle, (nint)current, out MEMORY_BASIC_INFORMATION mbi, mbiSize) == 0)
            {
                break;
            }

            ulong regionSize = mbi.RegionSize;
            if (regionSize == 0)
            {
                break;
            }

            if (PageProtectionClassifier.IsReadableRegion(in mbi))
            {
                ScanSingleRegion(processHandle, in mbi, pageSize, pattern, displayFormatter, contextFormatter, matches, cancellationToken);
            }

            current = (ulong)mbi.BaseAddress + regionSize;
        }

        return matches;
    }

    private static void ScanSingleRegion(
        nint processHandle,
        in MEMORY_BASIC_INFORMATION mbi,
        int pageSize,
        byte[] pattern,
        Func<byte[], int, string> displayFormatter,
        Func<byte[], int, int, string> contextFormatter,
        List<MemoryMatch> matches,
        CancellationToken cancellationToken)
    {
        ulong regionSize = mbi.RegionSize;
        int overlap = Math.Max(0, pattern.Length - 1);
        int bufferSize = (int)Math.Min(regionSize, (ulong)MaxRegionReadBytes);
        var buffer = new byte[bufferSize];
        ReadOnlySpan<byte> needle = pattern.AsSpan();
        ulong offset = 0;

        while (offset < regionSize && matches.Count < MaxMatches)
        {
            cancellationToken.ThrowIfCancellationRequested();

            ulong remaining = regionSize - offset;
            int chunkLength = (int)Math.Min(remaining, (ulong)MaxRegionReadBytes);
            nint chunkAddress = (nint)((ulong)mbi.BaseAddress + offset);

            if (Kernel32Interop.ReadProcessMemory(processHandle, chunkAddress, buffer, (nuint)chunkLength, out nuint bytesRead))
            {
                int validLength = (int)Math.Min((ulong)chunkLength, bytesRead);
                ReadOnlySpan<byte> haystack = buffer.AsSpan(0, validLength);
                int searchOffset = 0;

                while (searchOffset <= validLength - pattern.Length && matches.Count < MaxMatches)
                {
                    int relativeIndex = haystack[searchOffset..].IndexOf(needle);
                    if (relativeIndex < 0)
                    {
                        break;
                    }

                    int matchOffset = searchOffset + relativeIndex;
                    long address = (long)chunkAddress + matchOffset;
                    PageProtectionInfo protection = PageProtectionClassifier.BuildProtectionInfo(address, in mbi, pageSize);

                    matches.Add(new MemoryMatch(
                        address,
                        address / pageSize,
                        address % pageSize,
                        displayFormatter(buffer, matchOffset),
                        contextFormatter(buffer, validLength, matchOffset),
                        protection));

                    searchOffset = matchOffset + 1;
                }
            }

            if (offset + (ulong)chunkLength >= regionSize)
            {
                break;
            }

            int advance = Math.Max(1, chunkLength - overlap);
            offset += (ulong)advance;
        }
    }

    private static List<MemoryMatch> FilterPreviousAddresses(
        nint processHandle,
        IReadOnlyList<long> previousAddresses,
        int pageSize,
        byte[] pattern,
        int contextRadiusBytes,
        Func<byte[], int, string> displayFormatter,
        Func<byte[], int, int, string> contextFormatter,
        CancellationToken cancellationToken)
    {
        var matches = new List<MemoryMatch>();
        var matchBuf = new byte[pattern.Length];
        var ctxBuf = contextRadiusBytes > 0 ? new byte[pattern.Length + (contextRadiusBytes * 2)] : null;
        nuint mbiSize = (nuint)Marshal.SizeOf<MEMORY_BASIC_INFORMATION>();

        foreach (long address in previousAddresses)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (matches.Count >= MaxMatches)
            {
                break;
            }

            if (!Kernel32Interop.ReadProcessMemory(processHandle, (nint)address, matchBuf, (nuint)pattern.Length, out nuint read) ||
                (int)read != pattern.Length ||
                !matchBuf.AsSpan().SequenceEqual(pattern))
            {
                continue;
            }

            if (Kernel32Interop.VirtualQueryEx(processHandle, (nint)address, out MEMORY_BASIC_INFORMATION mbi, mbiSize) == 0)
            {
                continue;
            }

            string context;
            if (ctxBuf is not null)
            {
                long regionStart = (long)mbi.BaseAddress;
                long regionEnd = regionStart + (long)mbi.RegionSize;
                long readStart = Math.Max(regionStart, address - contextRadiusBytes);
                long readEnd = Math.Min(regionEnd, address + pattern.Length + contextRadiusBytes);
                int toRead = (int)Math.Clamp(readEnd - readStart, pattern.Length, ctxBuf.Length);

                if (Kernel32Interop.ReadProcessMemory(processHandle, (nint)readStart, ctxBuf, (nuint)toRead, out nuint ctxRead) &&
                    (int)ctxRead >= pattern.Length)
                {
                    int localOffset = (int)(address - readStart);
                    context = contextFormatter(ctxBuf, (int)ctxRead, localOffset);
                }
                else
                {
                    context = contextFormatter(matchBuf, pattern.Length, 0);
                }
            }
            else
            {
                context = contextFormatter(matchBuf, pattern.Length, 0);
            }

            matches.Add(new MemoryMatch(
                address,
                address / pageSize,
                address % pageSize,
                displayFormatter(matchBuf, 0),
                context,
                PageProtectionClassifier.BuildProtectionInfo(address, in mbi, pageSize)));
        }

        return matches;
    }
}
