// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Brain.Executive;
/// <summary>
/// ContextualBandit v5 — Ottimizzazione contestuale delle strategie AI.
/// Usa epsilon-greedy con decay per selezionare l'approccio migliore
/// basato sul feedback storico per ogni tipo di contesto.
/// </summary>
public class ContextualBandit
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly Dictionary<string, ArmStats[]> _contextArms = new();
    private readonly object _lock = new();
    private double _epsilon = 0.2;
    private const double EpsilonDecay = 0.999;
    private const double MinEpsilon = 0.05;

    // Armi: strategie disponibili
    private static readonly string[] DefaultArms =
    {
        "chain_of_thought", "direct_answer", "multi_model", "agent_loop",
        "parallel_synthesis", "analogy_based", "step_by_step"
    };

    public ContextualBandit(DragonConfig cfg, LoggingService log)
    {
        _cfg = cfg; _log = log;
    }

    public string SelectStrategy(string contextKey, string[]? availableArms = null)
    {
        if (!_cfg.EnableContextualBandit) return DefaultArms[0];

        var arms = availableArms ?? DefaultArms;
        lock (_lock)
        {
            if (!_contextArms.TryGetValue(contextKey, out var armStats))
            {
                _contextArms[contextKey] = arms.Select(a => new ArmStats(a)).ToArray();
                armStats = _contextArms[contextKey];
            }

            // Epsilon-greedy
            if (Random.Shared.NextDouble() < _epsilon)
            {
                // Esplora: scegli random
                var randomArm = armStats[Random.Shared.Next(armStats.Length)];
                _log.Debug($"[Bandit] Esplorazione: {randomArm.Name} (context: {contextKey})");
                return randomArm.Name;
            }

            // Sfrutta: scegli migliore
            var bestArm = armStats.MaxBy(a => a.QValue);
            _log.Debug($"[Bandit] Sfruttamento: {bestArm?.Name} Q={bestArm?.QValue:F3} (context: {contextKey})");
            return bestArm?.Name ?? DefaultArms[0];
        }
    }

    public void UpdateReward(string contextKey, string strategy, double reward)
    {
        lock (_lock)
        {
            if (!_contextArms.TryGetValue(contextKey, out var armStats)) return;
            var arm = armStats.FirstOrDefault(a => a.Name == strategy);
            if (arm == null) return;

            // Q-learning update: Q = Q + alpha * (reward - Q)
            const double alpha = 0.1;
            arm.QValue = arm.QValue + alpha * (reward - arm.QValue);
            arm.TotalReward += reward;
            arm.PullCount++;
        }

        // Decay epsilon
        _epsilon = Math.Max(MinEpsilon, _epsilon * EpsilonDecay);
    }

    public Dictionary<string, ArmStats[]> GetStats()
    {
        lock (_lock) return new Dictionary<string, ArmStats[]>(_contextArms);
    }
}

public class ArmStats
{
    public string Name { get; set; }
    public double QValue { get; set; } = 0.5;
    public double TotalReward { get; set; }
    public int PullCount { get; set; }
    public double AvgReward => PullCount > 0 ? TotalReward / PullCount : 0;
    public ArmStats(string name) { Name = name; }
}
