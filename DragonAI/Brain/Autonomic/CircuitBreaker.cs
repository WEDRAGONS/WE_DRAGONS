// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Brain.Autonomic;
public class CircuitBreaker
{
    private readonly LoggingService _log;
    private readonly Dictionary<string, CircuitState> _circuits = new();
    private readonly object _lock = new();
    private readonly int _failureThreshold;
    private readonly TimeSpan _openDuration;

    public CircuitBreaker(LoggingService log, int failureThreshold = 5,
        int openDurationSeconds = 30)
    {
        _log = log;
        _failureThreshold = failureThreshold;
        _openDuration = TimeSpan.FromSeconds(openDurationSeconds);
    }

    public bool IsOpen(string circuitName)
    {
        lock (_lock)
        {
            if (!_circuits.TryGetValue(circuitName, out var state)) return false;
            if (state.Status == CircuitStatus.Open)
            {
                if (DateTime.Now - state.OpenedAt > _openDuration)
                {
                    state.Status = CircuitStatus.HalfOpen;
                    _log.Debug($"[CircuitBreaker] '{circuitName}' → HalfOpen");
                    return false;
                }
                return true;
            }
            return false;
        }
    }

    public void RecordSuccess(string circuitName)
    {
        lock (_lock)
        {
            if (!_circuits.TryGetValue(circuitName, out var state)) return;
            state.Failures = 0;
            state.Status = CircuitStatus.Closed;
        }
    }

    public void RecordFailure(string circuitName)
    {
        lock (_lock)
        {
            if (!_circuits.TryGetValue(circuitName, out var state))
                _circuits[circuitName] = state = new CircuitState { Name = circuitName };

            state.Failures++;
            state.LastFailure = DateTime.Now;

            if (state.Failures >= _failureThreshold)
            {
                state.Status = CircuitStatus.Open;
                state.OpenedAt = DateTime.Now;
                _log.Warn($"[CircuitBreaker] '{circuitName}' APERTO dopo {state.Failures} fallimenti");
            }
        }
    }

    public async Task<T> ExecuteAsync<T>(string name, Func<Task<T>> action, Func<T>? fallback = null)
    {
        if (IsOpen(name))
        {
            _log.Warn($"[CircuitBreaker] '{name}' è aperto — usando fallback");
            if (fallback != null) return fallback();
            throw new CircuitOpenException(name);
        }

        try
        {
            var result = await action();
            RecordSuccess(name);
            return result;
        }
        catch (Exception ex)
        {
            RecordFailure(name);
            _log.Warn($"[CircuitBreaker] '{name}' failure: {ex.Message}");
            throw;
        }
    }

    public Dictionary<string, CircuitState> GetStates()
    {
        lock (_lock) return new Dictionary<string, CircuitState>(_circuits);
    }
}

public class CircuitState
{
    public string Name { get; set; } = "";
    public CircuitStatus Status { get; set; } = CircuitStatus.Closed;
    public int Failures { get; set; }
    public DateTime LastFailure { get; set; }
    public DateTime OpenedAt { get; set; }
}

public enum CircuitStatus { Closed, Open, HalfOpen }

public class CircuitOpenException : Exception
{
    public CircuitOpenException(string name) : base($"Circuit '{name}' is open") { }
}
