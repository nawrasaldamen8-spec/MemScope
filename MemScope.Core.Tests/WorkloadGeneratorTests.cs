using MemScope.Core.Engine;
using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Tests;

public sealed class WorkloadGeneratorTests
{
    private readonly WorkloadGenerator _generator = new();
    private readonly VirtualMemorySimulator _simulator = new();

    [Fact]
    public void GeneratePreset_BeladysAnomaly_CausesMoreFaultsWith4FramesThan3OnFifo()
    {
        var baseConfig = new SimulationConfig(frameCount: 3, algorithm: ReplacementAlgorithm.Fifo);
        IReadOnlyList<long> workload = _generator.GeneratePreset(WorkloadPreset.BeladysAnomaly, baseConfig);

        SimulationResult result3 = _simulator.Run(baseConfig, workload);
        SimulationResult result4 = _simulator.Run(new SimulationConfig(frameCount: 4, algorithm: ReplacementAlgorithm.Fifo), workload);

        Assert.True(result4.Summary.PageFaults > result3.Summary.PageFaults);
    }

    [Fact]
    public void GeneratePreset_Thrashing_TriggersThrashingDetection()
    {
        var config = new SimulationConfig(frameCount: 3, algorithm: ReplacementAlgorithm.Lru);
        IReadOnlyList<long> workload = _generator.GeneratePreset(WorkloadPreset.Thrashing, config);

        SimulationResult result = _simulator.Run(config, workload);

        Assert.True(result.Summary.IsThrashingDetected);
    }

    [Fact]
    public void GenerateRandom_WithSameSeed_ProducesIdenticalAddressesWithinBounds()
    {
        var config = new SimulationConfig(virtualAddressBits: 12, pageSizeBytes: 256);

        IReadOnlyList<long> first = _generator.GenerateRandom(config, length: 10, seed: 42);
        IReadOnlyList<long> second = _generator.GenerateRandom(config, length: 10, seed: 42);

        Assert.Equal(first, second);
        Assert.All(first, addr => Assert.InRange(addr, 0, (1L << 12) - 1));
    }

    [Fact]
    public void TryParseReferenceString_SupportsDecimalAndHex()
    {
        var config = new SimulationConfig(virtualAddressBits: 16, pageSizeBytes: 256);

        bool success = _generator.TryParseReferenceString("0x0100, 512 0x03FF", config, out IReadOnlyList<long> addresses, out string? error);

        Assert.True(success);
        Assert.Null(error);
        Assert.Equal([256L, 512L, 0x03FFL], addresses);
    }

    [Fact]
    public void TryParseReferenceString_WhenPageNumbersMode_MultipliesByPageSize()
    {
        var config = new SimulationConfig(virtualAddressBits: 16, pageSizeBytes: 256);

        bool success = _generator.TryParseReferenceString("1, 2, 3", config, out IReadOnlyList<long> addresses, out string? error, inputIsPageNumbers: true);

        Assert.True(success);
        Assert.Null(error);
        Assert.Equal([256L, 512L, 768L], addresses);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("10, abc, 20")]
    [InlineData("999999")]
    public void TryParseReferenceString_WithInvalidInput_ReturnsFalseWithErrorMessage(string input)
    {
        var config = new SimulationConfig(virtualAddressBits: 16, pageSizeBytes: 256);

        bool success = _generator.TryParseReferenceString(input, config, out IReadOnlyList<long> addresses, out string? error);

        Assert.False(success);
        Assert.Empty(addresses);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }
}
