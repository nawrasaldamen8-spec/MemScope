using System.Numerics;

namespace MemScope.Core.Models.Simulation;

/// <summary>
/// Immutable configuration for a virtual memory simulation run.
/// </summary>
public sealed record SimulationConfig
{
    public const int MinVirtualAddressBits = 4;
    public const int MaxVirtualAddressBits = 62;

    public int VirtualAddressBits { get; }
    public int PageSizeBytes { get; }
    public int FrameCount { get; }
    public int TlbSize { get; }
    public double TlbAccessTimeNs { get; }
    public double RamAccessTimeNs { get; }
    public double PageFaultTimeNs { get; }
    public ReplacementAlgorithm Algorithm { get; }

    public int OffsetBits { get; }
    public int VpnBits { get; }
    public long OffsetMask { get; }
    public long PageMask { get; }

    public SimulationConfig(
        int virtualAddressBits = 16,
        int pageSizeBytes = 256,
        int frameCount = 4,
        int tlbSize = 4,
        double tlbAccessTimeNs = 10,
        double ramAccessTimeNs = 100,
        double pageFaultTimeNs = 8_000_000,
        ReplacementAlgorithm algorithm = ReplacementAlgorithm.Lru)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(virtualAddressBits, MinVirtualAddressBits);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(virtualAddressBits, MaxVirtualAddressBits);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(pageSizeBytes, 0);

        if (!BitOperations.IsPow2(pageSizeBytes))
        {
            throw new ArgumentException("Page size must be a power of 2.", nameof(pageSizeBytes));
        }

        int offsetBits = BitOperations.TrailingZeroCount(pageSizeBytes);
        if (offsetBits >= virtualAddressBits)
        {
            throw new ArgumentException(
                "Page size must be smaller than the virtual address space so at least 1 VPN bit remains.",
                nameof(pageSizeBytes));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(frameCount, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(tlbSize);
        ArgumentOutOfRangeException.ThrowIfNegative(tlbAccessTimeNs);
        ArgumentOutOfRangeException.ThrowIfNegative(ramAccessTimeNs);
        ArgumentOutOfRangeException.ThrowIfNegative(pageFaultTimeNs);

        VirtualAddressBits = virtualAddressBits;
        PageSizeBytes = pageSizeBytes;
        FrameCount = frameCount;
        TlbSize = tlbSize;
        TlbAccessTimeNs = tlbAccessTimeNs;
        RamAccessTimeNs = ramAccessTimeNs;
        PageFaultTimeNs = pageFaultTimeNs;
        Algorithm = algorithm;

        OffsetBits = offsetBits;
        VpnBits = virtualAddressBits - offsetBits;
        OffsetMask = pageSizeBytes - 1L;
        PageMask = ((1L << virtualAddressBits) - 1L) & ~OffsetMask;
    }
}
