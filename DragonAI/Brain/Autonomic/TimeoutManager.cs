namespace DragonAI.Brain.Autonomic;
public class TimeoutManager
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly Dictionary<string, TimeSpan> _baseTimeouts;
    private readonly Dictionary<string, List<double>> _history = new();
    private readonly Dictionary<string, TimeoutStats> _stats = new();
    private readonly object _lock = new();

    public TimeoutManager(DragonConfig cfg, LoggingService log)
    {
        _cfg = cfg; _log = log;
        _baseTimeouts = new()
        {
            ["ollama"] = cfg.BrainTimeout,
            ["browser"] = TimeSpan.FromMilliseconds(cfg.BrowserTimeoutMs),
            ["code"] = TimeSpan.FromMilliseconds(cfg.CodeTimeoutMs),
            ["vision"] = TimeSpan.FromMilliseconds(cfg.VisionTimeoutMs),
            ["shell"] = TimeSpan.FromMilliseconds(cfg.CmdTimeoutMs),
            ["openclaw"] = cfg.OpenClawTimeout,
            ["parallel"] = TimeSpan.FromMilliseconds(cfg.ParallelTimeoutMs)
        };
    }

    public TimeSpan GetTimeout(string taskType)
    {
        if (!_baseTimeouts.ContainsKey(taskType)) return TimeSpan.FromSeconds(30);
        if (!_cfg.AdaptiveTimeouts) return _baseTimeouts[taskType];
        var baseVal = _baseTimeouts[taskType];
        if (_history.TryGetValue(taskType, out var hist) && hist.Count >= 3)
        {
            var avg = hist.Average();
            var adaptive = TimeSpan.FromMilliseconds(Math.Max(baseVal.TotalMilliseconds * 0.5,
                Math.Min(baseVal.TotalMilliseconds * 2.0, avg * 1.5)));
            return adaptive;
        }
        return baseVal;
    }

    public void RecordDuration(string taskType, TimeSpan actual, bool success)
    {
        if (!_history.ContainsKey(taskType)) _history[taskType] = new();
        _history[taskType].Add(actual.TotalMilliseconds);
        if (_history[taskType].Count > 20) _history[taskType].RemoveAt(0);
        if (!success)
            _log.Warn($"[TimeoutManager] {taskType} fallito dopo {actual.TotalSeconds:F1}s. Prossimo timeout adattato.");

        lock (_lock)
        {
            if (!_stats.TryGetValue(taskType, out var s))
                _stats[taskType] = s = new TimeoutStats { Operation = taskType };
            s.TotalCalls++;
            if (success) s.SuccessCount++; else s.FailureCount++;
            s.LastDuration = actual;
            s.AvgDurationMs = ((s.AvgDurationMs * (s.TotalCalls - 1)) + actual.TotalMilliseconds) / s.TotalCalls;
        }
    }

    public CancellationTokenSource CreateCts(string operation)
        => new CancellationTokenSource(GetTimeout(operation));

    public Dictionary<string, TimeoutStats> GetStats()
    {
        lock (_lock) return new Dictionary<string, TimeoutStats>(_stats);
    }
}

public class TimeoutStats
{
    public string Operation { get; set; } = "";
    public int TotalCalls { get; set; }
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public double AvgDurationMs { get; set; }
    public TimeSpan LastDuration { get; set; }
    public double SuccessRate => TotalCalls > 0 ? (double)SuccessCount / TotalCalls : 0;
}
