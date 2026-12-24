using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Contracts;

/// <summary>
/// Serializes simulation traces and comparison metrics into portable text formats.
/// </summary>
public interface ISimulationExporter
{
    string ExportTraceToCsv(SimulationResult result);

    string ExportResultToJson(SimulationResult result);

    string ExportComparisonToJson(AlgorithmComparisonResult comparison);
}
