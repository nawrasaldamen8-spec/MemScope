using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using MemScope.Core.Contracts;
using MemScope.Core.Models.Desktop;
using MemScope.Desktop.Native;

namespace MemScope.Desktop.Services;

public sealed class WindowsProcessMemoryEditor : IProcessMemoryEditor
{
    private readonly ProcessEditHistoryStore _historyStore = new();

    public IReadOnlyList<InspectableProcess> GetInspectableProcesses()
    {
        int currentPid = Environment.ProcessId;
        var results = new List<InspectableProcess>();

        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                if (!ProcessFilterPolicy.IsInspectable(process, currentPid))
                {
                    continue;
                }

                results.Add(new InspectableProcess(
                    process.Id,
                    process.ProcessName,
                    process.MainWindowTitle,
                    process.WorkingSet64));
            }
        }

        return results.OrderBy(p => p.ProcessName, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public IReadOnlyList<MemoryMatch> ScanInt32(
        int processId,
        int targetValue,
        IReadOnlyList<long>? previousAddresses = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(processId, 0);

        byte[] pattern = BitConverter.GetBytes(targetValue);
        nint handle = OpenTargetProcess(processId, ProcessAccessFlags.QueryInformation | ProcessAccessFlags.VmRead);

        try
        {
            return MemoryPatternScanner.Scan(
                handle,
                pattern,
                previousAddresses,
                (buf, offset) => BitConverter.ToInt32(buf, offset).ToString(),
                (buf, _, offset) => $"Int32: {BitConverter.ToInt32(buf, offset)}",
                contextRadiusBytes: 0,
                cancellationToken);
        }
        finally
        {
            Kernel32Interop.CloseHandle(handle);
        }
    }

    public IReadOnlyList<MemoryMatch> ScanString(
        int processId,
        string targetText,
        TextEncodingKind encoding,
        IReadOnlyList<long>? previousAddresses = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(processId, 0);
        ArgumentException.ThrowIfNullOrEmpty(targetText);

        byte[] pattern = EncodeText(targetText, encoding);
        int radiusBytes = encoding == TextEncodingKind.Utf16 ? 32 : 16;
        nint handle = OpenTargetProcess(processId, ProcessAccessFlags.QueryInformation | ProcessAccessFlags.VmRead);

        try
        {
            return MemoryPatternScanner.Scan(
                handle,
                pattern,
                previousAddresses,
                (_, _) => targetText,
                (buf, validLen, offset) => MemoryPatternScanner.FormatStringContext(buf, validLen, offset, pattern.Length, encoding),
                radiusBytes,
                cancellationToken);
        }
        finally
        {
            Kernel32Interop.CloseHandle(handle);
        }
    }

    public PageProtectionInfo InspectPageProtection(int processId, long address)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(processId, 0);

        nint handle = Kernel32Interop.OpenProcess(ProcessAccessFlags.QueryInformation, false, processId);
        if (handle == nint.Zero)
        {
            int pageSize = GetSystemPageSize();
            return new PageProtectionInfo(
                address, address / pageSize, PageProtectionState.Inaccessible, false, "AccessDenied", "Unknown", "Unknown");
        }

        try
        {
            return QueryAddressProtection(handle, address);
        }
        finally
        {
            Kernel32Interop.CloseHandle(handle);
        }
    }

    public IReadOnlyList<MemoryEditRecord> GetEditHistory(int processId) =>
        _historyStore.GetHistory(processId);

    public MemoryEditResult WriteInt32(int processId, long address, int newValue)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(processId, 0);
        byte[] newBytes = BitConverter.GetBytes(newValue);
        return ExecuteSafeWrite(processId, address, newBytes, recordHistory: true);
    }

    public MemoryEditResult WriteString(
        int processId,
        long address,
        string newText,
        TextEncodingKind encoding,
        int maxByteLength)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(processId, 0);
        ArgumentNullException.ThrowIfNull(newText);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxByteLength, 0);

        byte[] encoded = EncodeText(newText, encoding);
        if (encoded.Length > maxByteLength)
        {
            PageProtectionInfo protection = InspectPageProtection(processId, address);
            return new MemoryEditResult(
                false,
                null,
                $"Text length ({encoded.Length} bytes) exceeds original allocation ({maxByteLength} bytes).",
                new ArchitectureEditSummary(address, protection.PageNumber, protection.ProtectionFlags, string.Empty, Convert.ToHexString(encoded)));
        }

        var padded = new byte[maxByteLength];
        Array.Copy(encoded, padded, encoded.Length);
        return ExecuteSafeWrite(processId, address, padded, recordHistory: true);
    }

    public MemoryEditResult UndoEdit(int processId, Guid editId)
    {
        MemoryEditRecord? target = _historyStore.GetUndoableRecord(processId, editId);
        if (target is null)
        {
            return new MemoryEditResult(false, null, "Edit record not found or already undone.", null);
        }

        MemoryEditResult result = ExecuteSafeWrite(processId, target.Address, target.OriginalBytes, recordHistory: false);
        if (result.Success)
        {
            _historyStore.MarkUndone(processId, editId);
        }

        return result;
    }

    private MemoryEditResult ExecuteSafeWrite(int processId, long address, byte[] newBytes, bool recordHistory)
    {
        nint handle = Kernel32Interop.OpenProcess(
            ProcessAccessFlags.QueryInformation | ProcessAccessFlags.VmRead | ProcessAccessFlags.VmWrite | ProcessAccessFlags.VmOperation,
            false,
            processId);

        if (handle == nint.Zero)
        {
            int pageSize = GetSystemPageSize();
            return new MemoryEditResult(
                false,
                null,
                "Unable to open process with write access. Try running MemScope as Administrator if needed.",
                new ArchitectureEditSummary(address, address / pageSize, "AccessDenied", string.Empty, Convert.ToHexString(newBytes)));
        }

        try
        {
            PageProtectionInfo protection = QueryAddressProtection(handle, address);
            if (!protection.IsWritable)
            {
                return new MemoryEditResult(
                    false,
                    null,
                    $"Write blocked by OS page protection: {protection.ProtectionFlags} ({protection.State}).",
                    new ArchitectureEditSummary(address, protection.PageNumber, protection.ProtectionFlags, string.Empty, Convert.ToHexString(newBytes)));
            }

            var originalBytes = new byte[newBytes.Length];
            if (!Kernel32Interop.ReadProcessMemory(handle, (nint)address, originalBytes, (nuint)originalBytes.Length, out nuint bytesRead) ||
                (int)bytesRead != originalBytes.Length)
            {
                return new MemoryEditResult(false, null, "Failed to read original bytes before writing.", null);
            }

            if (!Kernel32Interop.WriteProcessMemory(handle, (nint)address, newBytes, (nuint)newBytes.Length, out nuint bytesWritten) ||
                (int)bytesWritten != newBytes.Length)
            {
                return new MemoryEditResult(false, null, "WriteProcessMemory failed.", null);
            }

            Guid? editId = null;
            if (recordHistory)
            {
                editId = Guid.NewGuid();
                _historyStore.Add(new MemoryEditRecord(
                    editId.Value, processId, address, protection.PageNumber, originalBytes, newBytes, DateTime.UtcNow, true));
            }

            return new MemoryEditResult(
                true,
                editId,
                null,
                new ArchitectureEditSummary(
                    address,
                    protection.PageNumber,
                    protection.ProtectionFlags,
                    Convert.ToHexString(originalBytes),
                    Convert.ToHexString(newBytes)));
        }
        finally
        {
            Kernel32Interop.CloseHandle(handle);
        }
    }

    private static nint OpenTargetProcess(int processId, ProcessAccessFlags flags)
    {
        nint handle = Kernel32Interop.OpenProcess(flags, false, processId);
        if (handle == nint.Zero)
        {
            int err = Marshal.GetLastWin32Error();
            string hint = err == 5 ? " (Access Denied — try running MemScope as Administrator)" : string.Empty;
            throw new InvalidOperationException($"Unable to open process {processId} (Win32 error {err}{hint}).");
        }
        return handle;
    }

    private static PageProtectionInfo QueryAddressProtection(nint handle, long address)
    {
        int pageSize = GetSystemPageSize();
        nuint mbiSize = (nuint)Marshal.SizeOf<MEMORY_BASIC_INFORMATION>();

        if (Kernel32Interop.VirtualQueryEx(handle, (nint)address, out MEMORY_BASIC_INFORMATION mbi, mbiSize) == 0)
        {
            return new PageProtectionInfo(
                address, address / pageSize, PageProtectionState.Inaccessible, false, "QueryFailed", "Unknown", "Unknown");
        }

        return PageProtectionClassifier.BuildProtectionInfo(address, in mbi, pageSize);
    }

    private static int GetSystemPageSize()
    {
        Kernel32Interop.GetSystemInfo(out SYSTEM_INFO sysInfo);
        return sysInfo.dwPageSize > 0 ? (int)sysInfo.dwPageSize : 4096;
    }

    private static byte[] EncodeText(string text, TextEncodingKind encoding) => encoding switch
    {
        TextEncodingKind.Utf8 => Encoding.UTF8.GetBytes(text),
        TextEncodingKind.Utf16 => Encoding.Unicode.GetBytes(text),
        _ => throw new ArgumentOutOfRangeException(nameof(encoding), encoding, "Unsupported text encoding.")
    };
}
