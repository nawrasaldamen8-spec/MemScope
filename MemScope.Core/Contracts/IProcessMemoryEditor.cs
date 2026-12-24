using MemScope.Core.Models.Desktop;

namespace MemScope.Core.Contracts;

/// <summary>
/// Inspects and safely modifies live memory of user-facing processes on desktop hosts.
/// </summary>
public interface IProcessMemoryEditor
{
    IReadOnlyList<InspectableProcess> GetInspectableProcesses();

    IReadOnlyList<MemoryMatch> ScanInt32(
        int processId,
        int targetValue,
        IReadOnlyList<long>? previousAddresses = null,
        CancellationToken cancellationToken = default);

    IReadOnlyList<MemoryMatch> ScanString(
        int processId,
        string targetText,
        TextEncodingKind encoding,
        IReadOnlyList<long>? previousAddresses = null,
        CancellationToken cancellationToken = default);

    PageProtectionInfo InspectPageProtection(int processId, long address);

    IReadOnlyList<MemoryEditRecord> GetEditHistory(int processId);

    MemoryEditResult WriteInt32(int processId, long address, int newValue);

    MemoryEditResult WriteString(
        int processId,
        long address,
        string newText,
        TextEncodingKind encoding,
        int maxByteLength);

    MemoryEditResult UndoEdit(int processId, Guid editId);
}
