using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using MemScope.Core.Contracts;
using MemScope.Core.Models.Desktop;
using MemScope.Desktop.Native;

namespace MemScope.Desktop.Services;

public sealed class WindowsProcessLifecycleService : IProcessLifecycleService
{
    private readonly Lock _stateLock = new();
    private readonly HashSet<(int Pid, DateTime StartTimeUtc)> _suspendedByApp = [];

    public IReadOnlyList<TopMemoryProcess> GetTopMemoryConsumers(int count = 10)
    {
        int clampedCount = Math.Clamp(count, 1, 50);
        int currentPid = Environment.ProcessId;
        Process[] processes = Process.GetProcesses();
        var suspended = new List<TopMemoryProcess>();
        var running = new List<(TopMemoryProcess Item, long WorkingSet)>(processes.Length);
        var aliveSuspendedKeys = new HashSet<(int Pid, DateTime StartTimeUtc)>();

        foreach (Process proc in processes)
        {
            using (proc)
            {
                try
                {
                    if (proc.Id <= 0 || proc.HasExited)
                    {
                        continue;
                    }

                    long workingSet = proc.WorkingSet64;
                    bool isProtected = ProcessFilterPolicy.IsProtected(proc, currentPid);
                    bool isTrackedSuspended = false;
                    DateTime startUtc = DateTime.MinValue;

                    if (!isProtected)
                    {
                        startUtc = TryGetStartTimeUtc(proc);
                        lock (_stateLock)
                        {
                            isTrackedSuspended = _suspendedByApp.Contains((proc.Id, startUtc));
                        }
                    }

                    string title = SafeWindowTitle(proc);
                    ProcessRunState state = isTrackedSuspended ? ProcessRunState.Suspended : ProcessRunState.Running;
                    var item = new TopMemoryProcess(proc.Id, proc.ProcessName, title, workingSet, state, isProtected);

                    if (isTrackedSuspended)
                    {
                        aliveSuspendedKeys.Add((proc.Id, startUtc));
                        suspended.Add(item);
                    }
                    else
                    {
                        running.Add((item, workingSet));
                    }
                }
                catch
                {
                    // Skip transient or inaccessible processes cleanly.
                }
            }
        }

        // Remove entries for processes that have already exited.
        lock (_stateLock)
        {
            _suspendedByApp.IntersectWith(aliveSuspendedKeys);
        }

        var pinnedSuspended = suspended
            .OrderBy(p => p.ProcessName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.ProcessId);

        var topRunning = running
            .OrderByDescending(c => c.WorkingSet)
            .Take(clampedCount)
            .Select(c =>
            {
                TopMemoryProcess item = c.Item;
                if (item.IsProtected)
                {
                    return item;
                }

                // Only inspect thread states for the small visible top-N slice.
                return IsExternallySuspended(item.ProcessId)
                    ? item with { State = ProcessRunState.Suspended }
                    : item;
            });

        return pinnedSuspended.Concat(topRunning).ToArray();
    }

    public ProcessActionResult SuspendAndTrim(int processId)
    {
        if (!TryValidateTarget(processId, out DateTime startUtc, out string? error))
        {
            return new ProcessActionResult(false, error);
        }

        nint handle = Kernel32Interop.OpenProcess(
            ProcessAccessFlags.SuspendResume | ProcessAccessFlags.SetQuota | ProcessAccessFlags.QueryInformation,
            false,
            processId);

        if (handle == nint.Zero)
        {
            return new ProcessActionResult(false, FormatWin32Error("Cannot open process", Marshal.GetLastWin32Error()));
        }

        try
        {
            int status = Kernel32Interop.NtSuspendProcess(handle);
            if (status != 0)
            {
                return new ProcessActionResult(false, $"NtSuspendProcess failed (NTSTATUS 0x{status:X8}).");
            }

            lock (_stateLock)
            {
                _suspendedByApp.Add((processId, startUtc));
            }

            if (!Kernel32Interop.K32EmptyWorkingSet(handle))
            {
                return new ProcessActionResult(true, "Suspended (RAM trim unavailable for this process).");
            }

            return new ProcessActionResult(true);
        }
        finally
        {
            Kernel32Interop.CloseHandle(handle);
        }
    }

    public ProcessActionResult ResumeProcess(int processId)
    {
        if (!TryValidateTarget(processId, out DateTime startUtc, out string? error))
        {
            return new ProcessActionResult(false, error);
        }

        nint handle = Kernel32Interop.OpenProcess(
            ProcessAccessFlags.SuspendResume | ProcessAccessFlags.QueryInformation,
            false,
            processId);

        if (handle == nint.Zero)
        {
            return new ProcessActionResult(false, FormatWin32Error("Cannot open process", Marshal.GetLastWin32Error()));
        }

        try
        {
            int status = Kernel32Interop.NtResumeProcess(handle);
            if (status != 0)
            {
                return new ProcessActionResult(false, $"NtResumeProcess failed (NTSTATUS 0x{status:X8}).");
            }

            lock (_stateLock)
            {
                _suspendedByApp.Remove((processId, startUtc));
            }

            return new ProcessActionResult(true);
        }
        finally
        {
            Kernel32Interop.CloseHandle(handle);
        }
    }

    public ProcessActionResult TerminateProcess(int processId)
    {
        if (!TryValidateTarget(processId, out DateTime startUtc, out string? error))
        {
            return new ProcessActionResult(false, error);
        }

        try
        {
            using Process proc = Process.GetProcessById(processId);
            if (ProcessFilterPolicy.IsProtected(proc, Environment.ProcessId))
            {
                return new ProcessActionResult(false, "Protected system process cannot be terminated.");
            }

            proc.Kill(entireProcessTree: true);
            lock (_stateLock)
            {
                _suspendedByApp.Remove((processId, startUtc));
            }

            return new ProcessActionResult(true);
        }
        catch (Win32Exception ex)
        {
            return new ProcessActionResult(false, $"Terminate denied: {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            return new ProcessActionResult(false, $"Terminate denied: {ex.Message}");
        }
        catch (InvalidOperationException)
        {
            return new ProcessActionResult(false, "Process already exited.");
        }
    }

    private static bool IsExternallySuspended(int processId)
    {
        try
        {
            using Process proc = Process.GetProcessById(processId);
            ProcessThreadCollection threads = proc.Threads;
            if (threads.Count == 0)
            {
                return false;
            }

            bool allSuspended = true;
            foreach (ProcessThread thread in threads)
            {
                using (thread)
                {
                    if (allSuspended && (thread.ThreadState != System.Diagnostics.ThreadState.Wait
                        || thread.WaitReason != ThreadWaitReason.Suspended))
                    {
                        allSuspended = false;
                    }
                }
            }

            return allSuspended;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryValidateTarget(int processId, out DateTime startUtc, out string? error)
    {
        startUtc = DateTime.MinValue;
        error = null;

        try
        {
            using Process proc = Process.GetProcessById(processId);
            if (proc.HasExited)
            {
                error = "Process has already exited.";
                return false;
            }

            if (ProcessFilterPolicy.IsProtected(proc, Environment.ProcessId))
            {
                error = "Action blocked: protected system or MemScope process.";
                return false;
            }

            startUtc = TryGetStartTimeUtc(proc);
            return true;
        }
        catch (ArgumentException)
        {
            error = "Process no longer exists.";
            return false;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            error = $"Cannot access process: {ex.Message}";
            return false;
        }
    }

    private static DateTime TryGetStartTimeUtc(Process proc)
    {
        try
        {
            return proc.StartTime.ToUniversalTime();
        }
        catch
        {
            return DateTime.MinValue;
        }
    }

    private static string SafeWindowTitle(Process proc)
    {
        try
        {
            return proc.MainWindowTitle ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string FormatWin32Error(string prefix, int code) =>
        code == 5
            ? $"{prefix}: Access denied (try running MemScope.Desktop as Administrator)."
            : $"{prefix} (Win32 error {code}).";
}
