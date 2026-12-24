using MemScope.Core.Models.Desktop;
using MemScope.Desktop.Native;

namespace MemScope.Desktop.Services;

internal static class PageProtectionClassifier
{
    public static PageProtectionInfo BuildProtectionInfo(
        long address,
        in MEMORY_BASIC_INFORMATION mbi,
        int pageSize)
    {
        long pageNumber = address / pageSize;
        PageProtectionState state = ClassifyProtection(in mbi);
        bool isWritable = state == PageProtectionState.ReadWriteSafe;

        return new PageProtectionInfo(
            address,
            pageNumber,
            state,
            isWritable,
            mbi.Protect.ToString(),
            mbi.State.ToString(),
            mbi.Type.ToString());
    }

    public static bool IsReadableRegion(in MEMORY_BASIC_INFORMATION mbi)
    {
        if (mbi.State != MemoryState.Commit)
        {
            return false;
        }

        if ((mbi.Protect & AllocationProtect.PageGuard) != 0 || mbi.Protect == AllocationProtect.PageNoAccess)
        {
            return false;
        }

        return (mbi.Protect & (
            AllocationProtect.PageReadOnly |
            AllocationProtect.PageReadWrite |
            AllocationProtect.PageWriteCopy |
            AllocationProtect.PageExecuteRead |
            AllocationProtect.PageExecuteReadWrite)) != 0;
    }

    public static PageProtectionState ClassifyProtection(in MEMORY_BASIC_INFORMATION mbi)
    {
        if (mbi.State != MemoryState.Commit ||
            (mbi.Protect & AllocationProtect.PageGuard) != 0 ||
            mbi.Protect == AllocationProtect.PageNoAccess)
        {
            return PageProtectionState.Inaccessible;
        }

        if ((mbi.Protect & (AllocationProtect.PageExecute | AllocationProtect.PageExecuteRead |
            AllocationProtect.PageExecuteReadWrite | AllocationProtect.PageExecuteWriteCopy)) != 0)
        {
            return PageProtectionState.ExecuteLocked;
        }

        if (mbi.Protect == AllocationProtect.PageReadWrite && mbi.Type == MemoryType.Private)
        {
            return PageProtectionState.ReadWriteSafe;
        }

        return PageProtectionState.ReadOnlyLocked;
    }
}
