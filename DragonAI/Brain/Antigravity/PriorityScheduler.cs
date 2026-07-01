// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Brain.Antigravity;
public class PriorityScheduler
{
    private readonly SortedDictionary<int, Queue<ScheduledTask>> _queues = new(
        Comparer<int>.Create((a, b) => b.CompareTo(a))); // Ordine decrescente
    private readonly SemaphoreSlim _semaphore;
    private readonly object _lock = new();
    private int _processedCount;
    private int _droppedCount;

    public PriorityScheduler(int maxConcurrent = 3)
    {
        _semaphore = new SemaphoreSlim(maxConcurrent, maxConcurrent);
    }

    public Task<T> EnqueueAsync<T>(Func<Task<T>> work, int priority = 5,
        string? name = null, CancellationToken ct = default)
    {
        var tcs = new TaskCompletionSource<T>();
        var task = new ScheduledTask
        {
            Name = name ?? "task",
            Priority = priority,
            Executor = async () =>
            {
                try
                {
                    var result = await work();
                    tcs.SetResult((T)result!);
                }
                catch (Exception ex) { tcs.SetException(ex); }
            }
        };

        lock (_lock)
        {
            if (!_queues.TryGetValue(priority, out var q))
                _queues[priority] = q = new Queue<ScheduledTask>();
            q.Enqueue(task);
        }

        _ = ProcessNextAsync(ct);
        return tcs.Task;
    }

    private async Task ProcessNextAsync(CancellationToken ct)
    {
        await _semaphore.WaitAsync(ct);
        try
        {
            ScheduledTask? task = null;
            lock (_lock)
            {
                foreach (var q in _queues.Values)
                {
                    if (q.TryDequeue(out task)) break;
                }
            }
            if (task != null)
            {
                Interlocked.Increment(ref _processedCount);
                await task.Executor();
            }
        }
        finally { _semaphore.Release(); }
    }

    public int QueueDepth
    {
        get { lock (_lock) return _queues.Values.Sum(q => q.Count); }
    }
    public int ProcessedCount => _processedCount;
    public int DroppedCount => _droppedCount;
}

public class ScheduledTask
{
    public string Name { get; set; } = "";
    public int Priority { get; set; }
    public Func<Task> Executor { get; set; } = () => Task.CompletedTask;
    public DateTime QueuedAt { get; set; } = DateTime.Now;
}
