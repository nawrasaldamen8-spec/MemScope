using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using MemScope.Core.Contracts;
using MemScope.Core.Models.Desktop;
using MemScope.Desktop.Native;

namespace MemScope.Desktop.Services;

public sealed class WindowsSystemMemoryMonitor : ISystemMemoryMonitor, IDisposable
{
    private readonly PerformanceCounter? _pageFaultsCounter;
    private readonly PerformanceCounter? _hardFaultsCounter;
    private readonly Lock _counterLock = new();
    private bool _disposed;

    public WindowsSystemMemoryMonitor()
    {
        _pageFaultsCounter = TryCreateCounter("Memory", "Page Faults/sec");
        _hardFaultsCounter = TryCreateCounter("Memory", "Pages Input/sec");
    }

    public MemoryTelemetrySnapshot GetCurrentTelemetry()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var memStatus = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!Kernel32Interop.GlobalMemoryStatusEx(ref memStatus))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to query GlobalMemoryStatusEx.");
        }

        long totalPhysical = (long)memStatus.ullTotalPhys;
        long availablePhysical = (long)memStatus.ullAvailPhys;
        long usedPhysical = Math.Max(0, totalPhysical - availablePhysical);
        double memoryLoadPercent = totalPhysical > 0
            ? (double)usedPhysical / totalPhysical * 100.0
            : memStatus.dwMemoryLoad;

        (long commitTotal, long commitLimit) = ReadCommitCharge();
        (double pageFaultsPerSec, double hardFaultsPerSec, bool counterAvailable) = ReadFaultCounters();
        (SystemHealthStatus health, string message) = ClassifyHealth(memoryLoadPercent, hardFaultsPerSec, pageFaultsPerSec, counterAvailable);
        if (!counterAvailable)
        {
            message = $"{message} (Page Faults/sec counter unavailable.)";
        }

        return new MemoryTelemetrySnapshot(
            totalPhysical,
            availablePhysical,
            usedPhysical,
            memoryLoadPercent,
            commitTotal,
            commitLimit,
            pageFaultsPerSec,
            health,
            message,
            DateTime.UtcNow,
            hardFaultsPerSec,
            counterAvailable);
    }

    public void Dispose()
    {
        lock (_counterLock)
        {
            if (_disposed)
            {
                return;
            }

            _pageFaultsCounter?.Dispose();
            _hardFaultsCounter?.Dispose();
            _disposed = true;
        }
    }

    private static PerformanceCounter? TryCreateCounter(string category, string counter)
    {
        try
        {
            var pc = new PerformanceCounter(category, counter, readOnly: true);
            _ = pc.NextValue();
            return pc;
        }
        catch
        {
            return null;
        }
    }

    private static (long CommitTotalBytes, long CommitLimitBytes) ReadCommitCharge()
    {
        uint size = (uint)Marshal.SizeOf<PERFORMANCE_INFORMATION>();
        var perfInfo = new PERFORMANCE_INFORMATION { cb = size };
        if (!Kernel32Interop.K32GetPerformanceInfo(ref perfInfo, size))
        {
            return (0, 0);
        }

        long pageSize = (long)perfInfo.PageSize;
        return ((long)perfInfo.CommitTotal * pageSize, (long)perfInfo.CommitLimit * pageSize);
    }

    private (double TotalFaults, double HardFaults, bool Available) ReadFaultCounters()
    {
        lock (_counterLock)
        {
            if (_disposed || _pageFaultsCounter is null)
            {
                return (0, 0, false);
            }

            try
            {
                double total = SanitizeCounter(_pageFaultsCounter.NextValue());
                double hard = _hardFaultsCounter is not null ? SanitizeCounter(_hardFaultsCounter.NextValue()) : 0;
                return (total, hard, true);
            }
            catch
            {
                return (0, 0, false);
            }
        }
    }

    private static double SanitizeCounter(float raw) =>
        float.IsFinite(raw) ? Math.Round(Math.Max(0.0, raw), 1) : 0.0;

    private static (SystemHealthStatus Status, string Message) ClassifyHealth(
        double memoryLoadPercent,
        double hardFaultsPerSec,
        double pageFaultsPerSec,
        bool counterAvailable)
    {
        if (memoryLoadPercent >= 90.0 || (counterAvailable && hardFaultsPerSec >= 100.0))
        {
            return (SystemHealthStatus.ThrashingRisk,
                "High memory pressure or heavy disk paging detected. Close unused apps to reduce thrashing.");
        }

        if (memoryLoadPercent >= 75.0 || (counterAvailable && (hardFaultsPerSec >= 25.0 || pageFaultsPerSec >= 1500.0)))
        {
            return (SystemHealthStatus.ModeratePressure,
                "Moderate memory pressure. Working sets are actively paging.");
        }

        return (SystemHealthStatus.Stable,
            "Physical RAM headroom is healthy with normal paging activity.");
    }
}
