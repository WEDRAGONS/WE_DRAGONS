// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Brain.Metacognition;
/// <summary>
/// MetaLearningEngine v5 — Impara dai pattern di successo e fallimento.
/// Adatta automaticamente le strategie in base alla performance storica.
/// </summary>
public class MetaLearningEngine
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly TelemetryService? _tel;
    private readonly ContextualBandit? _bandit;
    private readonly List<MetaLearningEpisode> _episodes = new();
    private readonly object _lock = new();
    private int _totalEpochs;

    public MetaLearningEngine(DragonConfig cfg, LoggingService log,
        TelemetryService? tel = null, ContextualBandit? bandit = null)
    {
        _cfg = cfg; _log = log; _tel = tel; _bandit = bandit;
    }

    public void RecordEpisode(string task, string strategy, bool success,
        double quality, double latencyMs, string? context = null)
    {
        if (!_cfg.EnableMetaLearning) return;

        var episode = new MetaLearningEpisode
        {
            Task = task,
            Strategy = strategy,
            Success = success,
            Quality = quality,
            LatencyMs = latencyMs,
            Context = context,
            Timestamp = DateTime.Now
        };

        lock (_lock)
        {
            _episodes.Add(episode);
            if (_episodes.Count > 1000) _episodes.RemoveAt(0);
        }

        // Propaga reward al bandit
        var reward = ComputeReward(success, quality, latencyMs);
        _bandit?.UpdateReward(context ?? "default", strategy, reward);
    }

    public async Task<MetaLearningReport> RunEpochAsync()
    {
        if (!_cfg.EnableMetaLearning)
            return new MetaLearningReport { IsSkipped = true };

        Interlocked.Increment(ref _totalEpochs);
        _log.Info($"[MetaLearning] Epoch {_totalEpochs} avviata");

        List<MetaLearningEpisode> episodes;
        lock (_lock) episodes = _episodes.ToList();

        if (episodes.Count < 10) return new MetaLearningReport { IsSkipped = true, Reason = "Dati insufficienti" };

        // Analizza performance per strategia
        var strategyStats = episodes
            .GroupBy(e => e.Strategy)
            .Select(g => new StrategyStats
            {
                Strategy = g.Key,
                SuccessRate = g.Average(e => e.Success ? 1.0 : 0.0),
                AvgQuality = g.Average(e => e.Quality),
                AvgLatencyMs = g.Average(e => e.LatencyMs),
                Count = g.Count()
            })
            .OrderByDescending(s => s.SuccessRate * 0.5 + s.AvgQuality * 0.3 - s.AvgLatencyMs * 0.0001)
            .ToList();

        // Trova best strategy per contesto
        var contextualInsights = episodes
            .Where(e => !string.IsNullOrEmpty(e.Context))
            .GroupBy(e => e.Context!)
            .Select(g => new ContextualInsight
            {
                Context = g.Key,
                BestStrategy = g.GroupBy(e => e.Strategy)
                    .OrderByDescending(s => s.Average(e => e.Success ? 1.0 : 0.0))
                    .FirstOrDefault()?.Key ?? "unknown",
                SuccessRate = g.Max(e => e.Success ? 1.0 : 0.0)
            })
            .Take(10)
            .ToList();

        var report = new MetaLearningReport
        {
            Epoch = _totalEpochs,
            TotalEpisodes = episodes.Count,
            StrategyStats = strategyStats,
            ContextualInsights = contextualInsights,
            BestOverallStrategy = strategyStats.FirstOrDefault()?.Strategy ?? "unknown",
            WorstStrategy = strategyStats.LastOrDefault()?.Strategy ?? "unknown",
            AvgSuccessRate = strategyStats.Average(s => s.SuccessRate),
            GeneratedAt = DateTime.Now
        };

        _log.Info($"[MetaLearning] Epoch {_totalEpochs} completata. Best: {report.BestOverallStrategy} ({report.AvgSuccessRate:P1} avg success)");
        return report;
    }

    private static double ComputeReward(bool success, double quality, double latencyMs)
    {
        var successReward = success ? 0.6 : 0.0;
        var qualityReward = quality * 0.3;
        var latencyPenalty = Math.Min(0.1, latencyMs / 100000.0);
        return Math.Clamp(successReward + qualityReward - latencyPenalty, 0.0, 1.0);
    }

    public List<MetaLearningEpisode> GetRecentEpisodes(int count = 50)
    {
        lock (_lock) return _episodes.TakeLast(count).ToList();
    }

    public int TotalEpochs => _totalEpochs;
    public int TotalEpisodes { get { lock (_lock) return _episodes.Count; } }
}

public class MetaLearningEpisode
{
    public string Task { get; set; } = "";
    public string Strategy { get; set; } = "";
    public bool Success { get; set; }
    public double Quality { get; set; }
    public double LatencyMs { get; set; }
    public string? Context { get; set; }
    public DateTime Timestamp { get; set; }
}

public class MetaLearningReport
{
    public int Epoch { get; set; }
    public bool IsSkipped { get; set; }
    public string? Reason { get; set; }
    public int TotalEpisodes { get; set; }
    public List<StrategyStats> StrategyStats { get; set; } = new();
    public List<ContextualInsight> ContextualInsights { get; set; } = new();
    public string BestOverallStrategy { get; set; } = "";
    public string WorstStrategy { get; set; } = "";
    public double AvgSuccessRate { get; set; }
    public DateTime GeneratedAt { get; set; }
}

public class StrategyStats
{
    public string Strategy { get; set; } = "";
    public double SuccessRate { get; set; }
    public double AvgQuality { get; set; }
    public double AvgLatencyMs { get; set; }
    public int Count { get; set; }
    public double CompositeScore => SuccessRate * 0.5 + AvgQuality * 0.3 - AvgLatencyMs * 0.0001;
}

public class ContextualInsight
{
    public string Context { get; set; } = "";
    public string BestStrategy { get; set; } = "";
    public double SuccessRate { get; set; }
}
