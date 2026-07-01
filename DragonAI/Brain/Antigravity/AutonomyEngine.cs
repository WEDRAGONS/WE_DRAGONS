namespace DragonAI.Brain.Antigravity;
public class AutonomyEngine
{
    private readonly DragonConfig _cfg;
    private readonly FullAutonomousAgent _fullAgent;
    private readonly DragonOrchestrator _orchestrator;
    private readonly DragonAI.UI.ChatTitler _titler;
    private readonly RealtimeVisionService _realtimeVision;
    private readonly List<Attachment> _pendingAttachments = new();
    private readonly List<DragonSession> _chatHistory = new();
    private bool _titled;
    private readonly NotificationService _notify;
    private readonly StateMachineEngine _stateMachine;
    private readonly LoggingService _log;
    public AutonomyEngine(DragonConfig cfg, FullAutonomousAgent fullAgent, NotificationService notify, StateMachineEngine stateMachine, LoggingService log)
    {
        _cfg = cfg; _fullAgent = fullAgent; _notify = notify; _stateMachine = stateMachine; _log = log;
    }
    public Task StartAsync() => Task.CompletedTask;
    public async Task StartTaskAsync(string goal, string initial)
    {
        if (!_cfg.EnableFullAutonomy360)
        {
            _notify.Notify("Autonomia", "Autonomia 360° disabilitata", NotificationType.Warning);
            return;
        }
        _log.Info($"[AutonomyEngine] Avvio task: {goal}");
        await _fullAgent.StartAutonomousWorkAsync(goal);
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    public void CancelTask(string taskId)
    {
        lock (_taskLock)
        {
            var t = _activeTasks.FirstOrDefault(x => x.Id == taskId);
            if (t != null) { t.Status = "cancelled"; _log.Info($"[AutonomyEngine] Task {taskId} cancellato"); }
        }
    }

    public IReadOnlyList<ActiveTask> GetActiveTasks()
    {
        lock (_taskLock) return _activeTasks.Where(t => t.Status is "running" or "starting").ToList();
    }

    public IReadOnlyList<ActiveTask> GetAllTasks()
    {
        lock (_taskLock) return _activeTasks.ToList();
    }

    public void PauseTask(string taskId)
    {
        lock (_taskLock)
        {
            var t = _activeTasks.FirstOrDefault(x => x.Id == taskId);
            if (t != null) { t.Status = "paused"; _log.Info($"[AutonomyEngine] Task {taskId} in pausa"); }
        }
    }
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class ActiveTask
{
    public string Id { get; set; } = "";
    public string Goal { get; set; } = "";
    public string Status { get; set; } = "idle";
    public int Priority { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? SessionId { get; set; }
    public string? Error { get; set; }
    public double Progress { get; set; }
}
