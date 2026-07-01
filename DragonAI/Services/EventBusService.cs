// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Services;

public class EventBusService
{
    private readonly Dictionary<AppEventType, List<Action<object?>>> _subscribers = new();
    private readonly object _lock = new();

    public void Subscribe(AppEventType type, Action<object?> handler)
    {
        lock (_lock)
        {
            if (!_subscribers.TryGetValue(type, out var list))
                _subscribers[type] = list = new();
            list.Add(handler);
        }
    }

    public void Unsubscribe(AppEventType type, Action<object?> handler)
    {
        lock (_lock)
        {
            if (_subscribers.TryGetValue(type, out var list))
                list.Remove(handler);
        }
    }

    public void Publish(AppEventType type, object? data = null)
    {
        List<Action<object?>>? handlers;
        lock (_lock) { _subscribers.TryGetValue(type, out handlers); }
        if (handlers == null) return;
        foreach (var h in handlers.ToList())
        {
            try { h(data); }
            catch { /* Non propagare eccezioni negli handler */ }
        }
    }
}

public enum AppEventType
{
    Initialized, Shutdown, SessionCreated, SessionCompleted, SessionFailed,
    MemoryUpdated, ReflectionComplete, ToolRegistered, AgentStepComplete,
    HallucinationDetected, ConfidenceLow, UserInteraction, ConfigChanged,
    HealthCheckComplete, ErrorOccurred, PluginLoaded, ModelSwitched
}
