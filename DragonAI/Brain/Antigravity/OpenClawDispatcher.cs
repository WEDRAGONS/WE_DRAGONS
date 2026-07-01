namespace DragonAI.Brain.Antigravity;
public class OpenClawDispatcher
{
    private readonly DragonConfig _cfg;
    private readonly ToolRegistry _toolRegistry;
    private readonly TelemetryService _tel;
    private readonly NotificationService _notify;
    private readonly LoggingService _log;
    private readonly RetryService _retry;
    private readonly TimeoutManager _timeouts;
    private readonly Channel<ClawTask> _queue;
    private readonly List<ClawResult> _history = new();
    private readonly object _lock = new();
    public int QueueCount => _queue.Reader.Count;
    public IReadOnlyList<ClawResult> History => _history.AsReadOnly();
    public bool IsConnected { get; private set; }
    public string ConnectionMode { get; private set; } = "none";
    public IReadOnlyCollection<string> KnownSkills => _toolRegistry.Tools.Select(t => t.Name).ToHashSet();


    public OpenClawDispatcher(DragonConfig cfg, ToolRegistry toolRegistry, TelemetryService tel,
        NotificationService notify, LoggingService log, RetryService retry, TimeoutManager timeouts)
    {
        _cfg = cfg; _toolRegistry = toolRegistry; _tel = tel; _notify = notify; _log = log; _retry = retry; _timeouts = timeouts;
        _queue = Channel.CreateUnbounded<ClawTask>();
    }


    public async Task<ClawResult> DispatchAsync(string toolName, string input)
    {
        if (!_cfg.EnableOpenClaw) return new ClawResult(toolName, "unsupported", "", "OpenClaw disabilitato", TimeSpan.Zero, DateTime.Now);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var timeout = _timeouts.GetTimeout("openclaw");
            var result = await _retry.RetryAsync(async () =>
            {
                var r = await CliHelper.RunAsync(_cfg.OpenClawCliPath, $"run {toolName} --input \"{input.Replace("\"", "\\\"")}\"", (int)timeout.TotalMilliseconds);
                if (!r.Success) throw new InvalidOperationException(r.Error);
                return r.Output;
            }, operationName: $"OpenClaw {toolName}");
            sw.Stop();
            var cr = new ClawResult(toolName, "success", result, "", sw.Elapsed, DateTime.Now);
            lock (_lock) { _history.Insert(0, cr); while (_history.Count > 200) _history.RemoveAt(_history.Count - 1); }
            return cr;
        }
        catch (Exception ex)
        {
            sw.Stop();
            _log.Error($"[OpenClaw] Dispatch fallito: {toolName}", ex);
            return new ClawResult(toolName, "error", "", ex.Message, sw.Elapsed, DateTime.Now);
        }
    }


    private record ClawTask(string ToolName, string Input, TaskCompletionSource<ClawResult> Tcs);


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    private void AddToHistory(ClawResult cr)
    {
        lock (_lock)
        {
            _history.Insert(0, cr);
            while (_history.Count > 200) _history.RemoveAt(_history.Count - 1);
        }
    }

    public async Task<ClawResult> EnqueueAsync(string toolName, string input,
        CancellationToken ct = default)
    {
        var tcs = new TaskCompletionSource<ClawResult>();
        await _queue.Writer.WriteAsync(new ClawTask(toolName, input, tcs), ct);
        _ = Task.Run(() => ProcessQueueAsync(ct), ct);
        return await tcs.Task;
    }

    public DispatchStats GetStats() => new()
    {
        TotalDispatches   = _history.Count,
        SuccessDispatches = _history.Count(r => r.IsSuccess),
        SuccessRate       = _history.Any()
            ? (double)_history.Count(r => r.IsSuccess) / _history.Count : 0
    };

    public async Task<bool> PingAsync()
    {
        try
        {
            var r = await CliHelper.RunAsync(_cfg.OpenClawCliPath, "--version", 5000);
            IsConnected = r.Success;
            ConnectionMode = r.Success ? "cli" : "none";
            return r.Success;
        }
        catch
        {
            IsConnected = false;
            ConnectionMode = "none";
            return false;
        }
    }

    private async Task ProcessQueueAsync(CancellationToken ct)
    {
        while (await _queue.Reader.WaitToReadAsync(ct))
        {
            if (!_queue.Reader.TryRead(out var task)) continue;
            var result = await DispatchAsync(task.ToolName, task.Input);
            task.Tcs.TrySetResult(result);
        }
    }
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class DispatchStats
{
    public int TotalDispatches { get; init; }
    public int SuccessDispatches { get; init; }
    public double SuccessRate { get; init; }
}

public class SkillNotFoundException : Exception
{
    public SkillNotFoundException(string skill)
        : base($"Skill OpenClaw non trovata: {skill}") { }
}
