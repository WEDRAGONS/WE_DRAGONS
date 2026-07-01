namespace DragonAI.Brain;
public class MultiModelRouter
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly object _lock = new();
    private readonly Dictionary<string, ModelPerformanceStats> _stats = new();
    public MultiModelRouter(DragonConfig cfg, LoggingService log) { _cfg = cfg; _log = log; }


    public ModelRoutingConfig SelectModel(ModelPurpose purpose)
    {
        var cfg = _cfg;
        return purpose switch
        {
            ModelPurpose.Intent => new(ModelPurpose.Intent, cfg.IntentModel, 0.1f, 512, TimeSpan.FromSeconds(10), 0.00001),
            ModelPurpose.Reasoning => new(ModelPurpose.Reasoning, cfg.BrainModel, cfg.BrainTemperature, cfg.BrainMaxTokens, cfg.BrainTimeout, 0.00001),
            ModelPurpose.Vision => new(ModelPurpose.Vision, cfg.VisionModel, 0.2f, 2048, TimeSpan.FromSeconds(45), 0.00001),
            ModelPurpose.Coding => new(ModelPurpose.Coding, cfg.CodingModel, 0.1f, 4096, TimeSpan.FromSeconds(60), 0.00001),
            ModelPurpose.Embedding => new(ModelPurpose.Embedding, cfg.EmbeddingModel, 0f, 512, TimeSpan.FromSeconds(15), 0.00001),
            ModelPurpose.Summary => new(ModelPurpose.Summary, cfg.BrainModel, 0.3f, 1024, TimeSpan.FromSeconds(20), 0.00001),
            _ => new(ModelPurpose.Default, cfg.BrainModel, cfg.BrainTemperature, cfg.BrainMaxTokens, cfg.BrainTimeout, 0.00001)
        };
    }


    public string GetModelName(ModelPurpose p)
    {
        return SelectModel(p).ModelName;
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    public string GetBestModelFor(ModelPurpose purpose)
    {
        // Euristiche per selezionare modello migliore basate su stats
        lock (_lock)
        {
            if (!_stats.Any()) return SelectModel(purpose).ModelName;
            var best = _stats.Values
                .Where(s => s.SuccessRate > 0.8 && s.TotalCalls > 5)
                .OrderByDescending(s => s.SuccessRate * 0.6 - s.AvgLatencyMs * 0.0001)
                .FirstOrDefault();
            return best?.ModelName ?? SelectModel(purpose).ModelName;
        }
    }

    public Dictionary<string, ModelPerformanceStats> GetStats()
    {
        lock (_lock) return new Dictionary<string, ModelPerformanceStats>(_stats);
    }

    public void RecordModelPerformance(string model, bool success, double latencyMs, double confidence)
    {
        lock (_lock)
        {
            if (!_stats.TryGetValue(model, out var stats))
                _stats[model] = stats = new ModelPerformanceStats { ModelName = model };
            stats.TotalCalls++;
            if (success) stats.SuccessCount++;
            stats.AvgLatencyMs = (stats.AvgLatencyMs * (stats.TotalCalls - 1) + latencyMs) / stats.TotalCalls;
            stats.AvgConfidence = (stats.AvgConfidence * (stats.TotalCalls - 1) + confidence) / stats.TotalCalls;
            stats.LastUsed = DateTime.Now;
        }
    }
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class ModelPerformanceStats
{
    public string ModelName { get; set; } = "";
    public int TotalCalls { get; set; }
    public int SuccessCount { get; set; }
    public double AvgLatencyMs { get; set; }
    public double AvgConfidence { get; set; }
    public DateTime LastUsed { get; set; }
    public double SuccessRate => TotalCalls > 0 ? (double)SuccessCount / TotalCalls : 0;
}
