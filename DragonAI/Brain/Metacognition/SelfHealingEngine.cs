namespace DragonAI.Brain.Metacognition;
public class SelfHealingEngine
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly RetryService _retry;
    private int _totalHealing;
    private int _successfulHealing;
    private readonly List<HealingRecord> _history = new();
    private readonly object _hLock = new();
    public SelfHealingEngine(DragonConfig cfg, LoggingService log, RetryService retry)
    {
        _cfg = cfg; _log = log; _retry = retry;
    }
    public async Task<string> HealAsync(Func<Task<string>> action, string context, int? maxAttempts = null)
    {
        int attempts = maxAttempts ?? _cfg.SelfHealingMaxAttempts;
        var sw = Stopwatch.StartNew();
        Interlocked.Increment(ref _totalHealing);
        for (int i = 1; i <= attempts; i++)
        {
            try
            {
                var result = await action();
                if (!result.StartsWith("Errore") && !result.Contains("fallito"))
                {
                    Interlocked.Increment(ref _successfulHealing);
                    RecordHealing(context, true, i, sw.Elapsed);
                    return result;
                }
                _log.Warn($"[SelfHealing] Tentativo {i} fallito per {context}: {result}");
            }
            catch (Exception ex)
            {
                _log.Error($"[SelfHealing] Eccezione tentativo {i} per {context}", ex);
                if (i == attempts)
                {
                    RecordHealing(context, false, i, sw.Elapsed);
                    return $"Errore healing: {ex.Message}";
                }
            }
            await Task.Delay(500 * i);
        }
        RecordHealing(context, false, attempts, sw.Elapsed);
        return $"[SelfHealing] {context} non risolto dopo {attempts} tentativi";
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    public SelfHealingStats GetStats()
    {
        lock (_hLock)
            return new()
            {
                TotalHealing = _totalHealing,
                SuccessfulHealing = _successfulHealing,
                SuccessRate = _totalHealing > 0 ? (double)_successfulHealing / _totalHealing : 0,
                RecentHistory = _history.TakeLast(20).ToList()
            };
    }

    private void RecordHealing(string op, bool success, int attempts, TimeSpan duration)
    {
        lock (_hLock)
        {
            _history.Add(new HealingRecord
            {
                Operation = op,
                Success = success,
                Attempts = attempts,
                Duration = duration,
                Timestamp = DateTime.Now
            });
            if (_history.Count > 200) _history.RemoveAt(0);
        }
    }
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class HealingRecord
{
    public string Operation { get; set; } = "";
    public bool Success { get; set; }
    public int Attempts { get; set; }
    public TimeSpan Duration { get; set; }
    public DateTime Timestamp { get; set; }
}

public class SelfHealingStats
{
    public int TotalHealing { get; init; }
    public int SuccessfulHealing { get; init; }
    public double SuccessRate { get; init; }
    public List<HealingRecord> RecentHistory { get; init; } = new();
}
