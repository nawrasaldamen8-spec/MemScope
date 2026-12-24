using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Tests;

public sealed class SimulationConfigTests
{
    [Fact]
    public void Constructor_WithValidDefaults_ComputesBitLayoutAndMasks()
    {
        var config = new SimulationConfig(
            virtualAddressBits: 16,
            pageSizeBytes: 256,
            frameCount: 4,
            tlbSize: 4);

        Assert.Equal(8, config.OffsetBits);
        Assert.Equal(8, config.VpnBits);
        Assert.Equal(0x00FFL, config.OffsetMask);
        Assert.Equal(0xFF00L, config.PageMask);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(63)]
    public void Constructor_WithInvalidVirtualAddressBits_ThrowsArgumentOutOfRangeException(int bits)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationConfig(virtualAddressBits: bits));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-64)]
    public void Constructor_WithNonPositivePageSize_ThrowsArgumentOutOfRangeException(int pageSize)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationConfig(pageSizeBytes: pageSize));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(100)]
    [InlineData(300)]
    public void Constructor_WithNonPowerOfTwoPageSize_ThrowsArgumentException(int pageSize)
    {
        Assert.Throws<ArgumentException>(() => new SimulationConfig(pageSizeBytes: pageSize));
    }

    [Fact]
    public void Constructor_WhenOffsetBitsConsumeEntireAddressSpace_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() =>
            new SimulationConfig(virtualAddressBits: 8, pageSizeBytes: 256));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_WithInvalidFrameCount_ThrowsArgumentOutOfRangeException(int frameCount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationConfig(frameCount: frameCount));
    }

    [Fact]
    public void Constructor_WithNegativeTlbOrAccessTimes_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationConfig(tlbSize: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationConfig(tlbAccessTimeNs: -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationConfig(ramAccessTimeNs: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationConfig(pageFaultTimeNs: -1));
    }
}
