using System.Diagnostics;
using MemScope.Core.Models.Desktop;

namespace MemScope.Desktop.Services;

internal sealed class ProcessEditHistoryStore
{
    private readonly Dictionary<(int ProcessId, DateTime StartTimeUtc), List<MemoryEditRecord>> _history = [];
    private readonly Lock _lock = new();

    public IReadOnlyList<MemoryEditRecord> GetHistory(int processId)
    {
        (int ProcessId, DateTime StartTimeUtc) key = GetProcessKey(processId);
        lock (_lock)
        {
            return _history.TryGetValue(key, out List<MemoryEditRecord>? records)
                ? records.OrderByDescending(r => r.TimestampUtc).ToArray()
                : [];
        }
    }

    public void Add(MemoryEditRecord record)
    {
        (int ProcessId, DateTime StartTimeUtc) key = GetProcessKey(record.ProcessId);
        lock (_lock)
        {
            if (!_history.TryGetValue(key, out List<MemoryEditRecord>? records))
            {
                records = [];
                _history[key] = records;
            }
            records.Add(record);
        }
    }

    public MemoryEditRecord? GetUndoableRecord(int processId, Guid editId)
    {
        (int ProcessId, DateTime StartTimeUtc) key = GetProcessKey(processId);
        lock (_lock)
        {
            if (!_history.TryGetValue(key, out List<MemoryEditRecord>? records))
            {
                return null;
            }

            MemoryEditRecord? target = records.FirstOrDefault(r => r.EditId == editId);
            return target is not null && target.CanUndo ? target : null;
        }
    }

    public void MarkUndone(int processId, Guid editId)
    {
        (int ProcessId, DateTime StartTimeUtc) key = GetProcessKey(processId);
        lock (_lock)
        {
            if (!_history.TryGetValue(key, out List<MemoryEditRecord>? records))
            {
                return;
            }

            int index = records.FindIndex(r => r.EditId == editId);
            if (index >= 0)
            {
                records[index] = records[index] with { CanUndo = false };
            }
        }
    }

    private static (int ProcessId, DateTime StartTimeUtc) GetProcessKey(int processId)
    {
        try
        {
            using Process process = Process.GetProcessById(processId);
            return (processId, process.StartTime.ToUniversalTime());
        }
        catch
        {
            return (processId, DateTime.MinValue);
        }
    }
}
