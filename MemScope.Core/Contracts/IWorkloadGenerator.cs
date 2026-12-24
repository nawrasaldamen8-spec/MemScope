using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Contracts;

/// <summary>
/// Generates and parses virtual address workloads for simulation.
/// </summary>
public interface IWorkloadGenerator
{
    IReadOnlyList<long> GeneratePreset(WorkloadPreset preset, SimulationConfig config);

    IReadOnlyList<long> GenerateRandom(SimulationConfig config, int length, int? seed = null);

    bool TryParseReferenceString(
        string input,
        SimulationConfig config,
        out IReadOnlyList<long> addresses,
        out string? errorMessage,
        bool inputIsPageNumbers = false);
}
