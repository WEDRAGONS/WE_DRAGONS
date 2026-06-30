namespace DragonAI.Brain.Autonomic;
public class RetryService
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    public RetryService(DragonConfig cfg, LoggingService log) { _cfg = cfg; _log = log; }


    public async Task<T> RetryAsync<T>(Func<Task<T>> action, int? maxAttempts = null, TimeSpan? delay = null,
        Func<Exception, bool>? isRetryable = null, string operationName = "operation")
    {
        int attempts = maxAttempts ?? _cfg.DefaultRetryAttempts;
        TimeSpan baseDelay = delay ?? TimeSpan.FromMilliseconds(_cfg.RetryBaseDelayMs);
        isRetryable ??= _ => true;
        Exception? lastEx = null;
        for (int i = 1; i <= attempts; i++)
        {
            try
            {
                _log.Debug($"[Retry] {operationName} tentativo {i}/{attempts}");
                var result = await action();
                if (i > 1) _log.Info($"[Retry] {operationName} successo al tentativo {i}");
                return result;
            }
            catch (Exception ex)
            {
                lastEx = ex;
                if (!isRetryable(ex) || i == attempts)
                {
                    _log.Error($"[Retry] {operationName} fallito dopo {i} tentativi", ex);
                    throw;
                }
                var wait = TimeSpan.FromMilliseconds(baseDelay.TotalMilliseconds * Math.Pow(2, i - 1));
                _log.Warn($"[Retry] {operationName} errore (tentativo {i}): {ex.Message}. Retry in {wait.TotalMilliseconds}ms");
                await Task.Delay(wait);
            }
        }
        throw new InvalidOperationException($"[Retry] {operationName} esaurito tentativi", lastEx);
    }


    public async Task RetryAsync(Func<Task> action, int? maxAttempts = null, TimeSpan? delay = null,
        Func<Exception, bool>? isRetryable = null, string operationName = "operation")
    {
        await RetryAsync(async () => { await action(); return true; }, maxAttempts, delay, isRetryable, operationName);
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    public RetryStats GetStats() => new()
    {
        TotalRetries = _totalRetries,
        SuccessAfterRetry = _totalSuccessAfterRetry,
        TotalFailures = _totalFailures
    }

    public async Task<bool> TryAsync(Func<Task> action, int maxAttempts = 3, string name = "")
    {
        try { await RetryAsync(async () => { await action(); return true; }, maxAttempts, name); return true; }
        catch { return false; }
    }
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class RetryStats
{
    public int TotalRetries { get; init; }
    public int SuccessAfterRetry { get; init; }
    public int TotalFailures { get; init; }
    public double RecoveryRate => TotalRetries > 0 ? (double)SuccessAfterRetry / TotalRetries : 0;
}
