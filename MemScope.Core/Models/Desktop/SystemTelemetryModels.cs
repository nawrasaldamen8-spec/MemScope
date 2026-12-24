namespace MemScope.Core.Models.Desktop;

public enum SystemHealthStatus
{
    Stable,
    ModeratePressure,
    ThrashingRisk
}

public sealed record MemoryTelemetrySnapshot(
    long TotalPhysicalBytes,
    long AvailablePhysicalBytes,
    long UsedPhysicalBytes,
    double MemoryLoadPercent,
    long CommitTotalBytes,
    long CommitLimitBytes,
    double PageFaultsPerSec,
    SystemHealthStatus HealthStatus,
    string StatusMessage,
    DateTime CapturedAtUtc,
    double HardPageFaultsPerSec = 0,
    bool IsPageFaultCounterAvailable = true);

public enum ProcessRunState
{
    Running,
    Suspended
}

public sealed record TopMemoryProcess(
    int ProcessId,
    string ProcessName,
    string WindowTitle,
    long WorkingSetBytes,
    ProcessRunState State,
    bool IsProtected);

public sealed record ProcessActionResult(
    bool Success,
    string? ErrorMessage = null);
