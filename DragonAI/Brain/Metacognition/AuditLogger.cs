// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Brain.Metacognition;
/// <summary>
/// AuditLogger v5 — Log immutabile di tutte le operazioni critiche del sistema.
/// Registra: chiamate AI, esecuzioni shell, modifiche file, operazioni autonome,
/// violazioni ethics, hallucination detections, stato sistema.
/// </summary>
public class AuditLogger
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly string _auditFile;
    private readonly object _lock = new();
    private readonly Queue<AuditEntry> _buffer = new();
    private Timer? _flushTimer;
    private int _totalEntries;

    public AuditLogger(DragonConfig cfg, LoggingService log)
    {
        _cfg = cfg; _log = log;
        _auditFile = System.IO.Path.Combine(PathHelper.GetLogDir(),
            $"audit_{DateTime.Now:yyyyMMdd}.jsonl");
        if (_cfg.EnableAuditLog) StartFlushTimer();
    }

    public void Log(AuditEventType eventType, string component, string description,
        string? userId = null, bool isSuccess = true, string? details = null,
        Dictionary<string, string>? metadata = null)
    {
        if (!_cfg.EnableAuditLog) return;

        Interlocked.Increment(ref _totalEntries);
        var entry = new AuditEntry
        {
            Id = Guid.NewGuid().ToString("N")[..12],
            EventType = eventType.ToString(),
            Component = component,
            Description = description,
            UserId = userId,
            IsSuccess = isSuccess,
            Details = details,
            Metadata = metadata,
            Timestamp = DateTime.Now,
            AppVersion = App.AppVersion,
            MachineName = Environment.MachineName
        };

        lock (_lock) { _buffer.Enqueue(entry); }
    }

    public void LogAICall(string model, string prompt, bool success, double latencyMs,
        double confidence = 0, int tokens = 0)
        => Log(AuditEventType.AICall, "OllamaClient",
            $"Model={model} Success={success} Latency={latencyMs:F0}ms Tokens={tokens}",
            details: prompt[..Math.Min(200, prompt.Length)],
            isSuccess: success,
            metadata: new() { ["confidence"] = confidence.ToString("F3"), ["tokens"] = tokens.ToString() });

    public void LogShellExecution(string command, bool success, int exitCode)
        => Log(AuditEventType.ShellExecution, "AdvancedShell",
            $"Exit={exitCode} Success={success}",
            details: command[..Math.Min(300, command.Length)],
            isSuccess: success);

    public void LogFileOperation(string operation, string path, bool success)
        => Log(AuditEventType.FileOperation, "FileEditor",
            $"{operation}: {System.IO.Path.GetFileName(path)}",
            isSuccess: success,
            metadata: new() { ["path"] = path, ["operation"] = operation });

    public void LogAutonomousAction(string goal, string sessionId, bool success)
        => Log(AuditEventType.AutonomousAction, "FullAutonomousAgent",
            $"Goal: {goal[..Math.Min(100, goal.Length)]}",
            isSuccess: success,
            metadata: new() { ["session_id"] = sessionId });

    public void LogEthicsBlock(string request, string reason)
        => Log(AuditEventType.EthicsBlock, "EthicsGuard",
            $"Blocked: {reason}",
            details: request[..Math.Min(200, request.Length)],
            isSuccess: false,
            metadata: new() { ["risk"] = "high" });

    public void LogHallucination(string response, double riskScore, string[] failures)
        => Log(AuditEventType.HallucinationDetected, "HallucinationDetector",
            $"Risk={riskScore:F3} Failures={failures.Length}",
            details: response[..Math.Min(200, response.Length)],
            isSuccess: false,
            metadata: new() { ["risk_score"] = riskScore.ToString("F3") });

    public void LogSessionEvent(string sessionId, string eventDescription, bool success)
        => Log(AuditEventType.SessionEvent, "SessionManager",
            eventDescription,
            isSuccess: success,
            metadata: new() { ["session_id"] = sessionId });

    public void LogConfigChange(string field, string oldValue, string newValue)
        => Log(AuditEventType.ConfigChange, "ConfigWatcher",
            $"Changed {field}: {oldValue} → {newValue}",
            metadata: new() { ["field"] = field, ["old"] = oldValue, ["new"] = newValue });

    private void StartFlushTimer()
    {
        _flushTimer = new Timer(async _ => await FlushAsync(),
            null, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(10));
    }

    public async Task FlushAsync()
    {
        List<AuditEntry> toFlush;
        lock (_lock)
        {
            if (!_buffer.Any()) return;
            toFlush = _buffer.ToList();
            _buffer.Clear();
        }

        try
        {
            var lines = toFlush.Select(e => JsonSerializer.Serialize(e) + "\n");
            await System.IO.File.AppendAllTextAsync(_auditFile, string.Join("", lines));
        }
        catch (Exception ex) { _log.Warn($"[AuditLogger] Flush fallito: {ex.Message}"); }
    }

    public async Task<List<AuditEntry>> ReadRecentAsync(int count = 100, AuditEventType? filter = null)
    {
        var entries = new List<AuditEntry>();
        try
        {
            if (!System.IO.File.Exists(_auditFile)) return entries;
            var lines = await System.IO.File.ReadAllLinesAsync(_auditFile);
            foreach (var line in lines.Reverse().Take(count * 2))
            {
                try
                {
                    var entry = JsonSerializer.Deserialize<AuditEntry>(line);
                    if (entry == null) continue;
                    if (filter.HasValue && entry.EventType != filter.Value.ToString()) continue;
                    entries.Add(entry);
                    if (entries.Count >= count) break;
                }
                catch { }
            }
        }
        catch (Exception ex) { _log.Warn($"[AuditLogger] Read fallito: {ex.Message}"); }
        return entries;
    }

    public int TotalEntries => _totalEntries;

    public async Task RotateAsync()
    {
        await FlushAsync();
        var archive = System.IO.Path.Combine(PathHelper.GetLogDir(),
            $"audit_{DateTime.Now:yyyyMMdd_HHmmss}_archive.jsonl");
        if (System.IO.File.Exists(_auditFile))
            System.IO.File.Move(_auditFile, archive);
        _log.Info($"[AuditLogger] Ruotato: {archive}");
    }
}

public class AuditEntry
{
    public string Id { get; set; } = "";
    public string EventType { get; set; } = "";
    public string Component { get; set; } = "";
    public string Description { get; set; } = "";
    public string? UserId { get; set; }
    public bool IsSuccess { get; set; }
    public string? Details { get; set; }
    public Dictionary<string, string>? Metadata { get; set; }
    public DateTime Timestamp { get; set; }
    public string AppVersion { get; set; } = "";
    public string MachineName { get; set; } = "";
}

public enum AuditEventType
{
    AICall, ShellExecution, FileOperation, AutonomousAction,
    EthicsBlock, HallucinationDetected, SessionEvent,
    ConfigChange, PluginLoaded, SystemError, UserLogin,
    ModelSwitched, BackupCreated, MemoryConsolidated
}
