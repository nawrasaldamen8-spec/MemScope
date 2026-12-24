using MemScope.Core.Models.Desktop;

namespace MemScope.Core.Contracts;

public interface IProcessLifecycleService
{
    IReadOnlyList<TopMemoryProcess> GetTopMemoryConsumers(int count = 10);

    ProcessActionResult SuspendAndTrim(int processId);

    ProcessActionResult ResumeProcess(int processId);

    ProcessActionResult TerminateProcess(int processId);
}
