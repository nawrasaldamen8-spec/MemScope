using System.Text.Json;
using MemScope.Core.Engine;
using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Tests;

public sealed class SimulationExporterTests
{
    private readonly VirtualMemorySimulator _simulator = new();
    private readonly SimulationExporter _exporter = new();

    [Fact]
    public void ExportTraceToCsv_IncludesHeaderAndAllSteps()
    {
        var config = new SimulationConfig(virtualAddressBits: 16, pageSizeBytes: 256, frameCount: 2);
        SimulationResult result = _simulator.Run(config, [0x0105, 0x010A]);

        string csv = _exporter.ExportTraceToCsv(result);
        string[] lines = csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(3, lines.Length);
        Assert.StartsWith("StepIndex,VirtualAddressHex,PageNumber,", lines[0]);
        Assert.Contains("0x105", lines[1]);
        Assert.Contains("TlbHit", lines[2]);
    }

    [Fact]
    public void ExportResultToJson_ProducesValidCamelCaseJson()
    {
        var config = new SimulationConfig();
        SimulationResult result = _simulator.Run(config, [0x0100, 0x0200]);

        string json = _exporter.ExportResultToJson(result);
        using JsonDocument doc = JsonDocument.Parse(json);

        Assert.True(doc.RootElement.TryGetProperty("summary", out JsonElement summary));
        Assert.Equal(2, summary.GetProperty("totalAccesses").GetInt32());
    }

    [Fact]
    public void ExportComparisonToJson_IncludesAllThreeAlgorithms()
    {
        var config = new SimulationConfig();
        AlgorithmComparisonResult comparison = _simulator.CompareAlgorithms(config, [0x0100, 0x0200, 0x0100]);

        string json = _exporter.ExportComparisonToJson(comparison);
        using JsonDocument doc = JsonDocument.Parse(json);

        Assert.Equal(3, doc.RootElement.GetProperty("results").GetArrayLength());
    }
}
