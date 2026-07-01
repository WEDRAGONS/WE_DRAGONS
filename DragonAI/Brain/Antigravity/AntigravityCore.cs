namespace DragonAI.Brain.Antigravity;

// ═══════════════════════════════════════════════════════════════════════════
//  ANTIGRAVITY CORE — il sistema esecutivo-motorio del cervello di Dragon.
//
//  Ispirato a Google Antigravity (piattaforma di sviluppo agentic): superficie
//  a tre livelli — EDITOR (FileEditor/CodeExecutor: legge e scrive file/codice
//  in autonomia), AGENT MANAGER (AgentLoop/FullAutonomousAgent/MultiAgent
//  Orchestrator/SubagentManager: pianifica e fa girare agenti, anche in
//  background e in parallelo) e TERMINAL (AdvancedShell/ToolRegistry: accesso
//  diretto a shell, strumenti e skill OpenClaw) — più i task schedulati
//  (ScheduledTaskEngine) e l'arbitraggio per priorità (PriorityScheduler).
//
//  Nel cervello umano è l'analogo di corteccia motoria + cervelletto +
//  corteccia prefrontale esecutiva: non decide COSA fare (quello è
//  Brain/Executive), ma traduce una decisione in azione reale sul mondo
//  (mouse, tastiera, file, shell, sotto-agenti) e riferisce l'esito.
// ═══════════════════════════════════════════════════════════════════════════
public class AntigravityCore
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly NotificationService _notify;
    private readonly AgentLoop _agentLoop;
    private readonly FullAutonomousAgent _fullAgent;
    private readonly MultiAgentOrchestrator _multiAgent;
    private readonly ToolRegistry _tools;
    private readonly PriorityScheduler _scheduler;
    private readonly SubagentManager _subagents;
    private readonly ScheduledTaskEngine _scheduledTasks;

    public AntigravityCore(DragonConfig cfg, LoggingService log, NotificationService notify,
        AgentLoop agentLoop, FullAutonomousAgent fullAgent, MultiAgentOrchestrator multiAgent,
        ToolRegistry tools, PriorityScheduler scheduler, SubagentManager subagents,
        ScheduledTaskEngine scheduledTasks)
    {
        _cfg = cfg; _log = log; _notify = notify;
        _agentLoop = agentLoop; _fullAgent = fullAgent; _multiAgent = multiAgent;
        _tools = tools; _scheduler = scheduler; _subagents = subagents; _scheduledTasks = scheduledTasks;
    }

    public ToolRegistry Tools => _tools;
    public SubagentManager Subagents => _subagents;
    public ScheduledTaskEngine ScheduledTasks => _scheduledTasks;
    public IReadOnlyCollection<SubagentHandle> ActiveSubagents => _subagents.Active;

    public void StartBackgroundSystems() => _scheduledTasks.Start();
    public void StopBackgroundSystems() => _scheduledTasks.Stop();

    // Sceglie la superficie di esecuzione più adatta alla complessità del mandato e agisce.
    // Usato dal nucleo (DragonBrainOS) come livello esecutivo unico dopo che Executive ha deciso.
    public async Task<string> ExecuteAsync(string goal, string context, int estimatedSteps, string autonomyLevel,
        CancellationToken ct = default)
    {
        return await _scheduler.EnqueueAsync(async () =>
        {
            // Autonomia piena (operatore reale: mouse/tastiera) — task lunghi/aperti.
            if (autonomyLevel == "full" && _cfg.EnableFullAutonomy360)
            {
                var sid = await _fullAgent.StartAutonomousWorkAsync(goal);
                return $"[Antigravity · autonomia 360] sessione {sid} avviata per: {goal}";
            }

            // Task molto grandi: dirama uno swarm di subagenti specializzati invece del singolo loop.
            if (_cfg.EnableMultiAgent && estimatedSteps > 8)
            {
                var mandates = SuggestMandates(goal);
                var swarm = await _subagents.SpawnSwarmAsync(mandates, context);
                return "[Antigravity · swarm subagenti]\n" + string.Join("\n",
                    swarm.Select(r => $"- {r.Role}: {(r.Status == SubagentStatus.Completed ? r.Result : $"non riuscito ({r.Status})")}"));
            }

            // Task complesso ma strutturabile in sotto-obiettivi: squadra fissa multi-agente.
            if (_cfg.EnableMultiAgent && estimatedSteps > 5)
            {
                var esito = await _multiAgent.OrchestrateSuperTaskAsync(goal, context, ct);
                return $"[Antigravity · multi-agente] {esito}";
            }

            // Caso comune: singolo agent loop (editor + terminal + tool).
            string output = "";
            await foreach (var step in _agentLoop.ExecuteAsync(goal, context, ct))
                if (step.Status is "success" or "complete") output = step.Output;
            return string.IsNullOrWhiteSpace(output) ? "" : $"[Antigravity] {output}";
        }, priority: autonomyLevel == "full" ? 9 : 5, name: "antigravity-execute", ct: ct);
    }

    // Genera mandati per uno swarm di subagenti a partire da un obiettivo grande, suddividendo
    // per ruolo tipico (ricerca, esecuzione, verifica) — euristica leggera, nessuna IA richiesta.
    private static List<(string Role, string Goal)> SuggestMandates(string goal) => new()
    {
        ("ricognizione", $"Raccogli tutto il contesto necessario per: {goal}"),
        ("esecutore", $"Esegui concretamente: {goal}"),
        ("verificatore", $"Verifica che il risultato di '{goal}' sia corretto e completo"),
    };

    public SubagentHandle SpawnSubagent(string role, string goal, string context = "")
        => _subagents.Spawn(role, goal, context);

    public CronTask ScheduleRecurring(string goal, TimeSpan interval) => _scheduledTasks.Schedule(goal, interval, repeat: true);
    public CronTask ScheduleOnce(string goal, TimeSpan delay) => _scheduledTasks.Schedule(goal, delay, repeat: false);

    public AntigravityStatus GetStatus() => new()
    {
        ActiveSubagents = _subagents.Active.Count,
        ScheduledTasks = _scheduledTasks.Tasks.Count(t => t.Enabled),
        KnownTools = _tools.Tools.Count,
        RecentSubagentRuns = _subagents.History.Take(10).ToList()
    };
}

public class AntigravityStatus
{
    public int ActiveSubagents { get; set; }
    public int ScheduledTasks { get; set; }
    public int KnownTools { get; set; }
    public List<SubagentRecord> RecentSubagentRuns { get; set; } = new();
}
