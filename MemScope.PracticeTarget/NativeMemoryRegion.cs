using System.Runtime.InteropServices;
using System.Text;

namespace MemScope.PracticeTarget;

internal sealed partial class NativeMemoryRegion : IDisposable
{
    private const uint MemCommitReserve = 0x1000 | 0x2000;
    private const uint MemRelease = 0x8000;
    private const uint PageReadWrite = 0x04;
    private const uint PageReadOnly = 0x02;
    private const int PageBytes = 4096;

    private const int ScoreOffset = 0;
    private const int HealthOffset = 16;
    private const int Utf8Offset = 64;
    private const int Utf8Capacity = 32;
    private const int Utf16Offset = 128;
    private const int Utf16Capacity = 64;

    private nint _rwPage;
    private nint _roPage;
    private bool _disposed;

    public NativeMemoryRegion()
    {
        _rwPage = VirtualAlloc(nint.Zero, (nuint)PageBytes, MemCommitReserve, PageReadWrite);
        _roPage = VirtualAlloc(nint.Zero, (nuint)PageBytes, MemCommitReserve, PageReadWrite);
        if (_rwPage == nint.Zero || _roPage == nint.Zero)
        {
            Dispose();
            throw new InvalidOperationException("Failed to allocate native practice pages.");
        }

        WriteInt32(_rwPage + ScoreOffset, 1234);
        WriteInt32(_rwPage + HealthOffset, 100);
        WriteNullTerminated(_rwPage + Utf8Offset, Encoding.UTF8.GetBytes("MemScopeDemo"), Utf8Capacity);
        WriteNullTerminated(_rwPage + Utf16Offset, Encoding.Unicode.GetBytes("HelloMemory"), Utf16Capacity);

        WriteInt32(_roPage, 99999);
        _ = VirtualProtect(_roPage, (nuint)PageBytes, PageReadOnly, out _);
    }

    public long ScoreAddress => _rwPage + ScoreOffset;
    public long HealthAddress => _rwPage + HealthOffset;
    public long Utf8Address => _rwPage + Utf8Offset;
    public long Utf16Address => _rwPage + Utf16Offset;
    public long LockedAddress => _roPage;

    public int ReadScore() => Marshal.ReadInt32(_rwPage + ScoreOffset);
    public int ReadHealth() => Marshal.ReadInt32(_rwPage + HealthOffset);
    public int ReadLocked() => Marshal.ReadInt32(_roPage);

    public void AddScore(int delta) => WriteInt32(_rwPage + ScoreOffset, ReadScore() + delta);
    public void AddHealth(int delta) => WriteInt32(_rwPage + HealthOffset, ReadHealth() + delta);

    public string ReadUtf8()
    {
        var buf = new byte[Utf8Capacity];
        Marshal.Copy(_rwPage + Utf8Offset, buf, 0, buf.Length);
        int end = Array.IndexOf(buf, (byte)0);
        return Encoding.UTF8.GetString(buf, 0, end >= 0 ? end : buf.Length);
    }

    public string ReadUtf16()
    {
        var buf = new byte[Utf16Capacity];
        Marshal.Copy(_rwPage + Utf16Offset, buf, 0, buf.Length);
        string text = Encoding.Unicode.GetString(buf);
        int end = text.IndexOf('\0');
        return end >= 0 ? text[..end] : text;
    }

    private static void WriteInt32(nint address, int value) =>
        Marshal.WriteInt32(address, value);

    private static void WriteNullTerminated(nint address, byte[] data, int capacity)
    {
        var padded = new byte[capacity];
        Array.Copy(data, padded, Math.Min(data.Length, capacity - 2));
        Marshal.Copy(padded, 0, address, capacity);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_rwPage != nint.Zero) { _ = VirtualFree(_rwPage, 0, MemRelease); _rwPage = nint.Zero; }
        if (_roPage != nint.Zero) { _ = VirtualFree(_roPage, 0, MemRelease); _roPage = nint.Zero; }
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint VirtualAlloc(nint lpAddress, nuint dwSize, uint flAllocationType, uint flProtect);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool VirtualProtect(nint lpAddress, nuint dwSize, uint flNewProtect, out uint lpflOldProtect);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool VirtualFree(nint lpAddress, nuint dwSize, uint dwFreeType);
}
