namespace DragonAI.Services;

public class NotificationService
{
    private readonly ConcurrentQueue<NotificationEntry> _queue = new();
    private readonly List<NotificationEntry> _history = new();
    private readonly object _lock = new();
    private int _unreadCount;

    public event Action<NotificationEntry>? OnNotify;

    public IReadOnlyCollection<NotificationEntry> History
    {
        get { lock (_lock) return _history.ToList().AsReadOnly(); }
    }

    public int UnreadCount => _unreadCount;

    public void Notify(string title, string message, NotificationType type = NotificationType.Info)
    {
        var n = new NotificationEntry { Title = title, Message = message, Type = type };
        _queue.Enqueue(n);
        lock (_lock)
        {
            _history.Insert(0, n);
            while (_history.Count > 500) _history.RemoveAt(_history.Count - 1);
        }
        Interlocked.Increment(ref _unreadCount);
        OnNotify?.Invoke(n);
    }

    public void NotifySuccess(string title, string message)
        => Notify(title, message, NotificationType.Success);

    public void NotifyError(string title, string message)
        => Notify(title, message, NotificationType.Error);

    public void NotifyProgress(string title, int percent, string? detail = null)
        => Notify(title, detail ?? $"{percent}%", NotificationType.Progress);

    public IReadOnlyList<NotificationEntry> GetHistory()
    {
        lock (_lock) return _history.ToList();
    }

    public void MarkAllRead() => Interlocked.Exchange(ref _unreadCount, 0);

    public void Clear()
    {
        lock (_lock) _history.Clear();
        Interlocked.Exchange(ref _unreadCount, 0);
    }

    public void ClearHistory() => Clear();
}


// ── Classi di supporto ────────────────────────────────────────────
public class NotificationEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public NotificationType Type { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public bool IsRead { get; set; }
    public string? ActionLabel { get; set; }
    public Action? OnAction { get; set; }
    public TimeSpan Duration { get; set; } = TimeSpan.FromSeconds(3);
    public string Icon => Type switch
    {
        NotificationType.Success  => "✅",
        NotificationType.Warning  => "⚠️",
        NotificationType.Error    => "❌",
        NotificationType.Progress => "⏳",
        NotificationType.OpenClaw => "🦾",
        NotificationType.Fallback => "🔄",
        NotificationType.Info     => "ℹ️",
        _                         => "•"
    };
}

public enum NotificationType { Info, Success, Warning, Error, Progress, OpenClaw, Fallback }
