using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MemScope.Core.Contracts;
using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Engine;

/// <summary>
/// Exports simulation traces and algorithm comparison results to CSV and JSON.
/// </summary>
public sealed class SimulationExporter : ISimulationExporter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public string ExportTraceToCsv(SimulationResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var sb = new StringBuilder();
        sb.AppendLine("StepIndex,VirtualAddressHex,PageNumber,Offset,Outcome,FrameNumber,EvictedPageNumber,EvictedFromTlb,AccessTimeNs,Narrative");

        foreach (SimulationStep step in result.Steps)
        {
            string evicted = step.EvictedPageNumber?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            string line = string.Join(',',
                step.StepIndex.ToString(CultureInfo.InvariantCulture),
                $"0x{step.VirtualAddress:X}",
                step.PageNumber.ToString(CultureInfo.InvariantCulture),
                step.Offset.ToString(CultureInfo.InvariantCulture),
                step.Outcome.ToString(),
                step.FrameNumber.ToString(CultureInfo.InvariantCulture),
                evicted,
                step.EvictedFromTlb ? "true" : "false",
                step.AccessTimeNs.ToString(CultureInfo.InvariantCulture),
                EscapeCsv(step.Narrative));

            sb.AppendLine(line);
        }

        return sb.ToString();
    }

    public string ExportResultToJson(SimulationResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return JsonSerializer.Serialize(result, JsonOptions);
    }

    public string ExportComparisonToJson(AlgorithmComparisonResult comparison)
    {
        ArgumentNullException.ThrowIfNull(comparison);
        return JsonSerializer.Serialize(comparison, JsonOptions);
    }

    private static string EscapeCsv(string value)
    {
        if (!value.Contains(',') && !value.Contains('"') && !value.Contains('\n') && !value.Contains('\r'))
        {
            return value;
        }

        return $"\"{value.Replace("\"", "\"\"")}\"";
    }
}
