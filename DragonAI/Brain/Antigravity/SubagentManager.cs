namespace DragonAI.Brain.Antigravity;

// ═══════════════════════════════════════════════════════════════════════════
//  SUBAGENT MANAGER — ispirato ai "dynamic subagents" di Google Antigravity.
//  Il cervello può generare, al volo, agenti specializzati ed effimeri (un
//  ruolo, un obiettivo, un budget di passi) che lavorano in background sullo
//  stesso AgentLoop ma con una propria identità, log e risultato isolati.
//  È il modo in cui Antigravity scompone un task grosso in più "mandati"
//  paralleli senza il rigido schema fisso del MultiAgentOrchestrator.
// ═══════════════════════════════════════════════════════════════════════════
public class SubagentManager
{
    private readonly AgentLoop _agentLoop;
    private readonly LoggingService _log;
    private readonly NotificationService _notify;
    private readonly ConcurrentDictionary<string, SubagentHandle> _active = new();
    private readonly List<SubagentRecord> _history = new();
    private readonly object _historyLock = new();
    private readonly SemaphoreSlim _concurrency;

    public SubagentManager(AgentLoop agentLoop, LoggingService log, NotificationService notify, DragonConfig cfg)
    {
        _agentLoop = agentLoop; _log = log; _notify = notify;
        _concurrency = new SemaphoreSlim(Math.Max(1, cfg.MaxParallelAgents), Math.Max(1, cfg.MaxParallelAgents));
    }

    public IReadOnlyCollection<SubagentHandle> Active => _active.Values.ToList().AsReadOnly();
    public IReadOnlyList<SubagentRecord> History { get { lock (_historyLock) return _history.ToList(); } }

    // Genera un subagente con un ruolo dichiarato ("ricercatore", "scrittore di codice", "verificatore"...)
    // e lo lancia in background sull'obiettivo assegnato. Ritorna subito l'handle: il chiamante
    // (tipicamente AntigravityCore o DragonBrainOS) può seguirne lo stato o attenderne il risultato.
    public SubagentHandle Spawn(string role, string goal, string context = "", int? maxSteps = null)
    {
        var id = Guid.NewGuid().ToString("N")[..10];
        var handle = new SubagentHandle
        {
            Id = id,
            Role = role,
            Goal = goal,
            Status = SubagentStatus.Queued,
            SpawnedAt = DateTime.Now
        };
        _active[id] = handle;

        handle.RunTask = Task.Run(async () =>
        {
            await _concurrency.WaitAsync();
            handle.Status = SubagentStatus.Running;
            _notify.Notify("Antigravity", $"Subagent '{role}' avviato: {goal[..Math.Min(60, goal.Length)]}", NotificationType.Info);
            var transcript = new List<string>();
            string finalOutput = "";
            try
            {
                var roleContext = $"[RUOLO SUBAGENT: {role}]\n{context}";
                await foreach (var step in _agentLoop.ExecuteAsync(goal, roleContext))
                {
                    transcript.Add($"[{step.Type}/{step.Status}] {step.Output}");
                    handle.LastStepType = step.Type;
                    if (maxSteps.HasValue && transcript.Count >= maxSteps.Value) break;
                    if (step.Status is "success" or "complete" && step.Type is "completato" or "complete")
                    {
                        finalOutput = step.Output;
                        break;
                    }
                }
                if (string.IsNullOrWhiteSpace(finalOutput) && transcript.Count > 0)
                    finalOutput = transcript[^1];
                handle.Status = SubagentStatus.Completed;
                handle.Result = finalOutput;
            }
            catch (Exception ex)
            {
                _log.Warn($"[Subagent:{id}] '{role}' fallito: {ex.Message}");
                handle.Status = SubagentStatus.Failed;
                handle.Result = $"Subagent fallito: {ex.Message}";
            }
            finally
            {
                handle.FinishedAt = DateTime.Now;
                handle.Transcript = transcript;
                _concurrency.Release();
                _active.TryRemove(id, out _);
                lock (_historyLock)
                {
                    _history.Insert(0, new SubagentRecord(id, role, goal, handle.Status, handle.Result, handle.SpawnedAt, handle.FinishedAt.Value));
                    while (_history.Count > 200) _history.RemoveAt(_history.Count - 1);
                }
                _notify.Notify("Antigravity", $"Subagent '{role}' {(handle.Status == SubagentStatus.Completed ? "completato" : "terminato con errore")}", NotificationType.Success);
            }
        });

        return handle;
    }

    // Dirama N subagenti in parallelo su sotto-obiettivi diversi e ne attende il completamento:
    // è la modalità "swarm" di Antigravity, più leggera ed elastica del team fisso multi-agente.
    public async Task<List<SubagentRecord>> SpawnSwarmAsync(IEnumerable<(string Role, string Goal)> mandates, string sharedContext = "")
    {
        var handles = mandates.Select(m => Spawn(m.Role, m.Goal, sharedContext)).ToList();
        await Task.WhenAll(handles.Select(h => h.RunTask!));
        return handles.Select(h => new SubagentRecord(h.Id, h.Role, h.Goal, h.Status, h.Result, h.SpawnedAt, h.FinishedAt ?? DateTime.Now)).ToList();
    }

    public SubagentHandle? Get(string id) => _active.TryGetValue(id, out var h) ? h : null;

    public bool Cancel(string id)
    {
        if (!_active.TryGetValue(id, out var handle)) return false;
        handle.Status = SubagentStatus.Cancelled;
        return true;
    }
}

public enum SubagentStatus { Queued, Running, Completed, Failed, Cancelled }

public class SubagentHandle
{
    public string Id { get; set; } = "";
    public string Role { get; set; } = "";
    public string Goal { get; set; } = "";
    public SubagentStatus Status { get; set; }
    public string Result { get; set; } = "";
    public string? LastStepType { get; set; }
    public List<string> Transcript { get; set; } = new();
    public DateTime SpawnedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    internal Task? RunTask { get; set; }
}

public record SubagentRecord(string Id, string Role, string Goal, SubagentStatus Status, string Result, DateTime SpawnedAt, DateTime FinishedAt);
