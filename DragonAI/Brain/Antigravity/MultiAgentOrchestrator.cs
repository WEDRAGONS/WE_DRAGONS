// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Brain.Antigravity;
public class MultiAgentOrchestrator
{
    private readonly DragonConfig _cfg;
    private readonly AgentLoop _agentLoop;
    private readonly GoalDecomposer _decomposer;
    private readonly LoggingService _log;
    private readonly TelemetryService _tel;
    private readonly NotificationService _notify;
    private readonly Dictionary<string, AgentWorker> _workers = new();
    private readonly SemaphoreSlim _parallelSem;

    public MultiAgentOrchestrator(DragonConfig cfg, AgentLoop agentLoop,
        GoalDecomposer decomposer, LoggingService log, TelemetryService tel,
        NotificationService notify)
    {
        _cfg = cfg; _agentLoop = agentLoop; _decomposer = decomposer;
        _log = log; _tel = tel; _notify = notify;
        _parallelSem = new SemaphoreSlim(cfg.MaxParallelAgents, cfg.MaxParallelAgents);
    }

    public async Task<string> OrchestrateSuperTaskAsync(
        string goal, string context, CancellationToken ct = default)
    {
        _log.Info($"[MultiAgent] 🤖🤖 Orchestrazione super-task: {goal[..Math.Min(80, goal.Length)]}");

        // 1. Decomponi in sub-goal paralleli
        var decomposed = await _decomposer.DecomposeAsync(goal);
        if (!decomposed.Steps.Any()) return await FallbackSingleAgentAsync(goal, context, ct);

        _notify.Notify("MultiAgent", $"Avvio {decomposed.Steps.Count} agenti paralleli", NotificationType.Info);

        // 2. Esecuzione parallela con max concurrent
        var tasks = decomposed.Steps
            .Where(s => !s.Dependencies.Any()) // Prima i senza dipendenze
            .Select(step => RunWorkerAsync(step, goal, context, ct))
            .ToList();

        var initialResults = await Task.WhenAll(tasks);

        // 3. Steps con dipendenze (sequenziali dopo i precedenti)
        var dependentSteps = decomposed.Steps.Where(s => s.Dependencies.Any()).ToList();
        var dependentResults = new List<string>();
        foreach (var step in dependentSteps)
        {
            if (ct.IsCancellationRequested) break;
            var r = await RunWorkerAsync(step, goal, context, ct);
            dependentResults.Add(r);
        }

        // 4. Sintesi risultati
        var allResults = initialResults.Concat(dependentResults).ToList();
        return await SynthesizeResultsAsync(goal, allResults);
    }

    private async Task<string> RunWorkerAsync(
        GoalStep step, string mainGoal, string context, CancellationToken ct)
    {
        await _parallelSem.WaitAsync(ct);
        var workerId = $"worker_{step.Order}_{Guid.NewGuid().ToString("N")[..4]}";

        try
        {
            _log.Debug($"[MultiAgent] Worker {workerId} avviato: {step.Description}");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var results = new List<string>();

            await foreach (var agentStep in _agentLoop.ExecuteAsync(step.Description, context, ct))
            {
                if (agentStep.Status == "complete")
                {
                    results.Add(agentStep.Output);
                    break;
                }
                if (agentStep.Status == "success")
                    results.Add(agentStep.Output);
            }

            sw.Stop();
            _tel.Record($"multiagent.worker", sw.Elapsed, results.Any(), 0);
            _log.Debug($"[MultiAgent] Worker {workerId} completato in {sw.ElapsedMilliseconds}ms");

            return results.Any()
                ? $"[Sub-task {step.Order}: {step.Description}]\n{string.Join("\n", results)}"
                : $"[Sub-task {step.Order}: non completato]";
        }
        catch (Exception ex)
        {
            _log.Error($"[MultiAgent] Worker {workerId} fallito", ex);
            return $"[Sub-task {step.Order}: errore — {ex.Message}]";
        }
        finally { _parallelSem.Release(); }
    }

    private async Task<string> SynthesizeResultsAsync(string goal, List<string> results)
    {
        var combined = string.Join("\n\n", results);
        return $"""
            🤖 Multi-Agent completato per: {goal}
            
            RISULTATI ({results.Count} agenti):
            {combined}
            
            ✅ Orchestrazione completata con {results.Count} sub-agenti
            """;
    }

    private async Task<string> FallbackSingleAgentAsync(
        string goal, string context, CancellationToken ct)
    {
        var results = new List<string>();
        await foreach (var step in _agentLoop.ExecuteAsync(goal, context, ct))
        {
            if (step.Status == "complete") return step.Output;
            if (step.Status == "success") results.Add(step.Output);
        }
        return string.Join("\n", results);
    }
}

public class AgentWorker
{
    public string Id { get; set; } = "";
    public string Status { get; set; } = "idle";
    public GoalStep? CurrentStep { get; set; }
    public DateTime StartedAt { get; set; }
    public List<string> Results { get; set; } = new();
}
