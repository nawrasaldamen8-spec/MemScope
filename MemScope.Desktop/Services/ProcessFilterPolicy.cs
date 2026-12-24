using System.Diagnostics;

namespace MemScope.Desktop.Services;

internal static class ProcessFilterPolicy
{
    private static readonly HashSet<string> SensitiveProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "svchost",
        "csrss",
        "lsass",
        "smss",
        "wininit",
        "winlogon",
        "services",
        "explorer",
        "dwm",
        "taskmgr",
        "system",
        "idle",
        "registry",
        "memory compression",
        "fontdrvhost",
        "sihost",
        "ctfmon",
        "conhost",
        "RuntimeBroker",
        "SearchHost",
        "StartMenuExperienceHost",
        "ShellExperienceHost",
        "ApplicationFrameHost",
        "TextInputHost",
        "Secure System",
        "audiodg",
        "msedgewebview2"
    };

    public static bool IsProtected(Process process, int currentProcessId)
    {
        ArgumentNullException.ThrowIfNull(process);

        try
        {
            return process.Id == currentProcessId
                || process.Id <= 4
                || SensitiveProcesses.Contains(process.ProcessName);
        }
        catch
        {
            return true;
        }
    }

    public static bool IsInspectable(Process process, int currentProcessId)
    {
        ArgumentNullException.ThrowIfNull(process);

        try
        {
            if (process.Id == currentProcessId || process.HasExited)
            {
                return false;
            }

            if (process.MainWindowHandle == nint.Zero || string.IsNullOrWhiteSpace(process.MainWindowTitle))
            {
                return false;
            }

            return !SensitiveProcesses.Contains(process.ProcessName);
        }
        catch
        {
            return false;
        }
    }
}
