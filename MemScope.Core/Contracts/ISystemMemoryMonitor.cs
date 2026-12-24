using MemScope.Core.Models.Desktop;

namespace MemScope.Core.Contracts;

/// <summary>
/// Reads live operating system memory telemetry on desktop hosts.
/// </summary>
public interface ISystemMemoryMonitor
{
    MemoryTelemetrySnapshot GetCurrentTelemetry();
}
