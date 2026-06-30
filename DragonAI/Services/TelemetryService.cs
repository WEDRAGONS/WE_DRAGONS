namespace DragonAI.Services;
public class TelemetryService
{
    private readonly ConcurrentDictionary<string, AIMetrics> _metrics = new();
    public void RecordApiCall(string provider, bool ok, double ms, long tk, double cost)
    {
        var m = _metrics.GetOrAdd(provider, _ => new AIMetrics { Provider = provider });
        var updated = new AIMetrics
        {
            Provider = provider,
            TotalCalls = m.TotalCalls + 1,
            SuccessCount = m.SuccessCount + (ok ? 1 : 0),
            FailureCount = m.FailureCount + (ok ? 0 : 1),
            AvgLatencyMs = (m.AvgLatencyMs * m.TotalCalls + ms) / (m.TotalCalls + 1),
            TotalCostUsd = m.TotalCostUsd + cost,
            TotalTokens = m.TotalTokens + tk,
            LastCall = DateTime.Now,
            IsHealthy = ok || m.FailureCount < 3
        };
        _metrics[provider] = updated;
    }
    public IReadOnlyDictionary<string, AIMetrics> GetAll() => _metrics;
    public void Reset() => _metrics.Clear();
    public AIMetrics? Get(string provider) => _metrics.GetValueOrDefault(provider);
}
