namespace MemScope.Core.Models.Desktop;

public enum TextEncodingKind
{
    Utf8,
    Utf16
}

public enum PageProtectionState
{
    ReadWriteSafe,
    ReadOnlyLocked,
    ExecuteLocked,
    Inaccessible
}

public sealed record InspectableProcess(
    int ProcessId,
    string ProcessName,
    string WindowTitle,
    long WorkingSetBytes);

public sealed record PageProtectionInfo(
    long Address,
    long PageNumber,
    PageProtectionState State,
    bool IsWritable,
    string ProtectionFlags,
    string AllocationState,
    string MemoryType);

public sealed record MemoryMatch(
    long Address,
    long PageNumber,
    long Offset,
    string CurrentDisplayValue,
    string ContextPreview,
    PageProtectionInfo Protection);

public sealed record ArchitectureEditSummary(
    long VirtualAddress,
    long PageNumber,
    string ProtectionFlags,
    string OriginalBytesHex,
    string NewBytesHex);

public sealed record MemoryEditResult(
    bool Success,
    Guid? EditId,
    string? ErrorMessage,
    ArchitectureEditSummary? ArchitectureSummary);

public sealed record MemoryEditRecord(
    Guid EditId,
    int ProcessId,
    long Address,
    long PageNumber,
    byte[] OriginalBytes,
    byte[] NewBytes,
    DateTime TimestampUtc,
    bool CanUndo);
