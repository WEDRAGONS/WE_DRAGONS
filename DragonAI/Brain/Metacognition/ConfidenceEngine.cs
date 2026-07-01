namespace DragonAI.Brain.Metacognition;
public class ConfidenceEngine
{
    private readonly DragonConfig _cfg;
    public ConfidenceEngine(DragonConfig cfg) { _cfg = cfg; }


    public ConfidenceResult Evaluate(double confidenceScore, string context = "")
    {
        if (confidenceScore >= _cfg.ConfidenceExecuteThreshold)
            return new ConfidenceResult(confidenceScore, ConfidenceAction.Execute, $"Confidenza alta ({confidenceScore:F2}): esegui. {context}");
        if (confidenceScore >= _cfg.ConfidenceAskThreshold)
            return new ConfidenceResult(confidenceScore, ConfidenceAction.Ask, $"Confidenza media ({confidenceScore:F2}): richiedi conferma. {context}");
        return new ConfidenceResult(confidenceScore, ConfidenceAction.Reject, $"Confidenza bassa ({confidenceScore:F2}): rifiutato. {context}");
    }


    public double Combine(params double[] scores)
    {
        if (scores.Length == 0) return 0;
        // Media pesata con penalità per valori bassi
        var min = scores.Min();
        var avg = scores.Average();
        return avg * 0.7 + min * 0.3;
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    private double ApplyContextualAdjustments(double score, string context)
    {
        var lower = context.ToLower();
        var adj = score;

        // Operazioni ad alto rischio → abbassa confidenza
        if (lower.Contains("delete") || lower.Contains("format") || lower.Contains("drop"))
            adj *= 0.85;

        // Operazioni di sola lettura → alza confidenza
        if (lower.Contains("read") || lower.Contains("search") || lower.Contains("list"))
            adj = Math.Min(1.0, adj * 1.05);

        // Chat → boost leggero
        if (lower.Contains("chat") || lower.Contains("explain"))
            adj = Math.Min(1.0, adj * 1.03);

        // Operazioni di sistema → penalizza
        if (lower.Contains("shell") || lower.Contains("cmd") || lower.Contains("powershell"))
            adj *= 0.92;

        return Math.Clamp(adj, 0.0, 1.0);
    }

    public double ComputeFromMultiple(IEnumerable<double> scores)
    {
        var list = scores.ToList();
        if (!list.Any()) return 0.5;

        // Media ponderata: i valori estremi pesano di più
        var weights = list.Select(s => Math.Abs(s - 0.5) + 0.5).ToList();
        var weighted = list.Zip(weights, (s, w) => s * w).Sum() / weights.Sum();
        return Math.Clamp(weighted, 0.0, 1.0);
    }

    public void Feedback(double predictedScore, bool wasCorrect)
    {
        Interlocked.Increment(ref _calibrationCount);
        // Se prevediamo alta confidenza ma siamo sbagliati → bias positivo da correggere
        if (!wasCorrect && predictedScore > 0.7)
            _bias = _bias * 0.95 + 0.02;
        // Se prevediamo bassa ma siamo corretti → bias negativo da correggere
        else if (wasCorrect && predictedScore < 0.4)
            _bias = _bias * 0.95 - 0.01;
        else
            _bias *= 0.99; // decadimento naturale

        _bias = Math.Clamp(_bias, -0.2, 0.2);
    }

    public ConfidenceStats GetStats()
    {
        lock (_lock)
        {
            if (!_history.Any()) return new ConfidenceStats();
            return new ConfidenceStats
            {
                TotalEvaluations = _history.Count,
                AvgScore = _history.Average(r => r.CalibratedScore),
                ExecuteCount = _history.Count(r => r.Action == ConfidenceAction.Execute),
                AskCount = _history.Count(r => r.Action == ConfidenceAction.Ask),
                RejectCount = _history.Count(r => r.Action == ConfidenceAction.Reject),
                CalibrationBias = _bias
            };
        }
    }
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class ConfidenceRecord
{
    public double RawScore { get; set; }
    public double CalibratedScore { get; set; }
    public ConfidenceAction Action { get; set; }
    public string Context { get; set; } = "";
    public DateTime Timestamp { get; set; }
}

public class ConfidenceStats
{
    public int TotalEvaluations { get; init; }
    public double AvgScore { get; init; }
    public int ExecuteCount { get; init; }
    public int AskCount { get; init; }
    public int RejectCount { get; init; }
    public double CalibrationBias { get; init; }
    public double ExecuteRate => TotalEvaluations > 0 ? (double)ExecuteCount / TotalEvaluations : 0;
}
