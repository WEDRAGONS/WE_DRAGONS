namespace DragonAI.Brain.Antigravity;

// ═══════════════════════════════════════════════════════════════════════════
//  SCHEDULED TASK ENGINE — ispirato agli "Scheduled Tasks" di Google
//  Antigravity 2.0: il cervello può programmarsi mandati ricorrenti o
//  one-shot ("ogni mattina alle 8 riassumi la posta", "tra un'ora ricontrolla
//  il deploy") che vengono eseguiti in autonomia, senza che l'utente debba
//  richiederli ogni volta. Persistito su disco: sopravvive al riavvio.
// ═══════════════════════════════════════════════════════════════════════════
public class ScheduledTaskEngine : IDisposable
{
    private readonly AgentLoop _agentLoop;
    private readonly LoggingService _log;
    private readonly NotificationService _notify;
    private readonly string _storePath;
    private readonly List<CronTask> _tasks = new();
    private readonly object _lock = new();
    private Timer? _ticker;
    private volatile bool _running;

    public ScheduledTaskEngine(AgentLoop agentLoop, LoggingService log, NotificationService notify)
    {
        _agentLoop = agentLoop; _log = log; _notify = notify;
        _storePath = Path.Combine(PathHelper.GetAntigravityDataDir(), "scheduled_tasks.json");
        Load();
    }

    public IReadOnlyList<CronTask> Tasks { get { lock (_lock) return _tasks.ToList(); } }

    public CronTask Schedule(string goal, TimeSpan interval, bool repeat = true, DateTime? startAt = null)
    {
        var task = new CronTask
        {
            Id = Guid.NewGuid().ToString("N")[..10],
            Goal = goal,
            Interval = interval,
            Repeat = repeat,
            NextRun = startAt ?? DateTime.Now.Add(interval),
            Enabled = true,
            CreatedAt = DateTime.Now
        };
        lock (_lock) _tasks.Add(task);
        Save();
        _log.Info($"[Antigravity] Task schedulato '{task.Id}': {goal[..Math.Min(60, goal.Length)]} (ogni {interval})");
        return task;
    }

    public bool Cancel(string id)
    {
        lock (_lock)
        {
            var t = _tasks.FirstOrDefault(x => x.Id == id);
            if (t == null) return false;
            t.Enabled = false;
            Save();
            return true;
        }
    }

    // Avvia il battito del sistema nervoso autonomo: controlla ogni `pollInterval` se qualche
    // task è scaduto e, in tal caso, lo esegue tramite l'AgentLoop come farebbe il cervello stesso.
    public void Start(TimeSpan? pollInterval = null)
    {
        if (_running) return;
        _running = true;
        _ticker = new Timer(async _ => await TickAsync(), null, TimeSpan.Zero, pollInterval ?? TimeSpan.FromSeconds(30));
    }

    public void Stop()
    {
        _running = false;
        _ticker?.Dispose();
        _ticker = null;
    }

    private async Task TickAsync()
    {
        List<CronTask> due;
        lock (_lock)
            due = _tasks.Where(t => t.Enabled && t.NextRun <= DateTime.Now).ToList();

        foreach (var task in due)
        {
            try
            {
                task.LastRunAt = DateTime.Now;
                task.RunCount++;
                _notify.Notify("Antigravity — Task schedulato", task.Goal, NotificationType.Info);
                string esito = "";
                await foreach (var step in _agentLoop.ExecuteAsync(task.Goal, $"[TASK SCHEDULATO #{task.RunCount}]"))
                    if (step.Status is "success" or "complete") esito = step.Output;
                task.LastResult = string.IsNullOrWhiteSpace(esito) ? "completato" : esito;
                _log.Info($"[Antigravity] Task '{task.Id}' eseguito (run #{task.RunCount})");
            }
            catch (Exception ex)
            {
                task.LastResult = $"errore: {ex.Message}";
                _log.Warn($"[Antigravity] Task '{task.Id}' fallito: {ex.Message}");
            }
            finally
            {
                lock (_lock)
                {
                    if (task.Repeat) task.NextRun = DateTime.Now.Add(task.Interval);
                    else task.Enabled = false;
                }
                Save();
            }
        }
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_storePath)) return;
            var json = File.ReadAllText(_storePath);
            var loaded = JsonSerializer.Deserialize<List<CronTask>>(json);
            if (loaded != null) lock (_lock) { _tasks.Clear(); _tasks.AddRange(loaded); }
        }
        catch (Exception ex) { _log.Warn($"[Antigravity] Caricamento task schedulati fallito: {ex.Message}"); }
    }

    private void Save()
    {
        try
        {
            List<CronTask> snapshot;
            lock (_lock) snapshot = _tasks.ToList();
            File.WriteAllText(_storePath, JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { _log.Warn($"[Antigravity] Salvataggio task schedulati fallito: {ex.Message}"); }
    }

    public void Dispose() => Stop();
}

public class CronTask
{
    public string Id { get; set; } = "";
    public string Goal { get; set; } = "";
    public TimeSpan Interval { get; set; }
    public bool Repeat { get; set; }
    public bool Enabled { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime NextRun { get; set; }
    public DateTime? LastRunAt { get; set; }
    public int RunCount { get; set; }
    public string LastResult { get; set; } = "";
}
