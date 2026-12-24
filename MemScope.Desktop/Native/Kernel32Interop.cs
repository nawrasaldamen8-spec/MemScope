using System.Runtime.InteropServices;

namespace MemScope.Desktop.Native;

internal static partial class Kernel32Interop
{
    private const string Kernel32 = "kernel32.dll";
    private const string Ntdll = "ntdll.dll";

    [LibraryImport(Kernel32, SetLastError = true)]
    internal static partial nint OpenProcess(
        ProcessAccessFlags dwDesiredAccess,
        [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle,
        int dwProcessId);

    [LibraryImport(Kernel32, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CloseHandle(nint hObject);

    [LibraryImport(Kernel32, SetLastError = true)]
    internal static partial nuint VirtualQueryEx(
        nint hProcess,
        nint lpAddress,
        out MEMORY_BASIC_INFORMATION lpBuffer,
        nuint dwLength);

    [LibraryImport(Kernel32, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool ReadProcessMemory(
        nint hProcess,
        nint lpBaseAddress,
        [Out] byte[] lpBuffer,
        nuint nSize,
        out nuint lpNumberOfBytesRead);

    [LibraryImport(Kernel32, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool WriteProcessMemory(
        nint hProcess,
        nint lpBaseAddress,
        byte[] lpBuffer,
        nuint nSize,
        out nuint lpNumberOfBytesWritten);

    [LibraryImport(Kernel32, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [LibraryImport(Kernel32, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool K32GetPerformanceInfo(
        ref PERFORMANCE_INFORMATION pPerformanceInformation,
        uint cb);

    [LibraryImport(Kernel32)]
    internal static partial void GetSystemInfo(out SYSTEM_INFO lpSystemInfo);

    [LibraryImport(Kernel32, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool IsWow64Process(
        nint hProcess,
        [MarshalAs(UnmanagedType.Bool)] out bool wow64Process);

    [LibraryImport(Kernel32, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool K32EmptyWorkingSet(nint hProcess);

    [LibraryImport(Ntdll)]
    internal static partial int NtSuspendProcess(nint hProcess);

    [LibraryImport(Ntdll)]
    internal static partial int NtResumeProcess(nint hProcess);
}
