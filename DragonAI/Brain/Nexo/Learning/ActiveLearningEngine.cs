namespace DragonAI.Brain.Nexo.Learning;
// ════════════════════════════════════════════════════════════════════════════
//  SELETTORE DI STRATEGIA (bandit UCB1): sceglie COME affrontare un compito
//  bilanciando sfruttamento (ciò che ha funzionato) ed esplorazione (provare
//  strade poco testate). Più dati accumula, più diventa bravo a scegliere.
// ════════════════════════════════════════════════════════════════════════════
public static class StrategySelector
{
    private static readonly Random _rng = new();

    // UCB1: per ogni strategia, valore = ricompensa media + termine di esplorazione.
    public static string SelectUcb1(string taskType, IReadOnlyList<string> strategies, IReadOnlyList<StrategyStat> stats, double explore = 1.4)
    {
        if (strategies.Count == 0) return "direct";
        int total = stats.Where(s => s.TaskType == taskType).Sum(s => s.Count);

        // strategia mai provata -> provala (esplorazione pura)
        foreach (var s in strategies)
            if (!stats.Any(x => x.TaskType == taskType && x.Strategy == s && x.Count > 0))
                return s;

        string best = strategies[0];
        double bestVal = double.MinValue;
        foreach (var s in strategies)
        {
            var st = stats.FirstOrDefault(x => x.TaskType == taskType && x.Strategy == s);
            int n = st?.Count ?? 1;
            double avg = st?.AvgReward ?? 0;
            double bonus = explore * Math.Sqrt(Math.Log(Math.Max(2, total)) / n);
            double val = avg + bonus;
            if (val > bestVal) { bestVal = val; best = s; }
        }
        return best;
    }

    // Thompson sampling (alternativa): campiona da una Beta per ogni strategia.
    public static string SelectThompson(string taskType, IReadOnlyList<string> strategies, IReadOnlyList<StrategyStat> stats)
    {
        if (strategies.Count == 0) return "direct";
        string best = strategies[0]; double bestSample = double.MinValue;
        foreach (var s in strategies)
        {
            var st = stats.FirstOrDefault(x => x.TaskType == taskType && x.Strategy == s);
            double succ = st?.Successes ?? 0;
            double fail = (st?.Count ?? 0) - succ;
            double sample = SampleBeta(succ + 1, fail + 1);
            if (sample > bestSample) { bestSample = sample; best = s; }
        }
        return best;
    }

    private static double SampleBeta(double a, double b)
    {
        double x = SampleGamma(a), y = SampleGamma(b);
        return x / (x + y + 1e-9);
    }

    private static double SampleGamma(double k)
    {
        // Marsaglia-Tsang per k>=1; per k<1 si usa il boosting
        if (k < 1) return SampleGamma(k + 1) * Math.Pow(_rng.NextDouble(), 1.0 / k);
        double d = k - 1.0 / 3.0, c = 1.0 / Math.Sqrt(9 * d);
        while (true)
        {
            double x = Normal(), v = Math.Pow(1 + c * x, 3);
            if (v <= 0) continue;
            double u = _rng.NextDouble();
            if (u < 1 - 0.0331 * x * x * x * x) return d * v;
            if (Math.Log(u) < 0.5 * x * x + d * (1 - v + Math.Log(v))) return d * v;
        }
    }

    private static double Normal()
    {
        double u1 = 1 - _rng.NextDouble(), u2 = _rng.NextDouble();
        return Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
    }
}

// ════════════════════════════════════════════════════════════════════════════
//  COORDINATORE DI APPRENDIMENTO ATTIVO: prima di un compito sceglie la strategia
//  migliore; dopo registra l'esito e la ricompensa; nel tempo il cervello impara
//  quale approccio rende meglio per ogni tipo di compito. Persistente.
// ════════════════════════════════════════════════════════════════════════════
public sealed class ActiveLearningEngine
{
    private readonly EpisodeStore _store;
    private readonly LoggingService _log;
    public bool UseThompson { get; set; } = false;

    // Strategie che il cervello può scegliere per un compito.
    public static readonly string[] DefaultStrategies =
        { "direct", "reasoning", "multi_ai", "tools", "autonomy" };

    public ActiveLearningEngine(string dataDir, LoggingService log)
    {
        _store = new EpisodeStore(dataDir);
        _log = log;
    }

    public int TotalEpisodes => _store.TotalEpisodes;

    public string SelectStrategy(string taskType, IReadOnlyList<string>? strategies = null)
    {
        strategies ??= DefaultStrategies;
        var stats = _store.Stats.ToList();
        var choice = UseThompson
            ? StrategySelector.SelectThompson(taskType, strategies, stats)
            : StrategySelector.SelectUcb1(taskType, strategies, stats);
        return choice;
    }

    // Calcola la ricompensa: successo pesa molto, qualità conta, la lentezza penalizza.
    public static double ComputeReward(bool success, double quality, double latencyMs)
    {
        double r = (success ? 1.0 : 0.0) * 0.6 + Math.Clamp(quality, 0, 1) * 0.4;
        double latencyPenalty = Math.Clamp(latencyMs / 60000.0, 0, 0.3); // fino a -0.3 se lentissimo
        return Math.Clamp(r - latencyPenalty, 0, 1);
    }

    public LearningEpisode RecordOutcome(string taskType, string strategy, string contextKey,
        bool success, double quality, double latencyMs, string notes = "")
    {
        var reward = ComputeReward(success, quality, latencyMs);
        var ep = new LearningEpisode
        {
            TaskType = taskType, Strategy = strategy, ContextKey = contextKey,
            Success = success, Quality = quality, LatencyMs = latencyMs, Reward = reward, Notes = notes
        };
        _store.Add(ep);
        _log.Info($"[Learning] {taskType}/{strategy} reward={reward:F2} (successi totali su questo tipo: {_store.TotalCountFor(taskType)})");
        return ep;
    }

    public string? BestStrategy(string taskType)
        => _store.StatsFor(taskType).OrderByDescending(s => s.AvgReward).FirstOrDefault()?.Strategy;

    // Riepilogo leggibile di cosa funziona meglio (per dashboard / contesto del cervello).
    public string GetInsights(int topTasks = 8)
    {
        var byTask = _store.Stats.GroupBy(s => s.TaskType)
            .OrderByDescending(g => g.Sum(x => x.Count)).Take(topTasks);
        var sb = new System.Text.StringBuilder();
        foreach (var g in byTask)
        {
            var best = g.OrderByDescending(s => s.AvgReward).First();
            sb.AppendLine($"- {g.Key}: migliore '{best.Strategy}' (reward {best.AvgReward:F2}, successi {best.SuccessRate:P0}, n={best.Count})");
        }
        return sb.Length == 0 ? "(nessun apprendimento ancora)" : sb.ToString();
    }
}
