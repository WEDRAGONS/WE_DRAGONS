// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Core;

public class MetricsCollector
{
    private readonly Dictionary<string, List<double>> _timeSeries = new();
    private readonly object _lock = new();
    private const int MaxSeriesLength = 1000;

    public void Record(string metric, double value)
    {
        lock (_lock)
        {
            if (!_timeSeries.TryGetValue(metric, out var series))
                _timeSeries[metric] = series = new List<double>();
            series.Add(value);
            if (series.Count > MaxSeriesLength) series.RemoveAt(0);
        }
    }

    public MetricSummary GetSummary(string metric)
    {
        lock (_lock)
        {
            if (!_timeSeries.TryGetValue(metric, out var series) || !series.Any())
                return new MetricSummary { Metric = metric };

            var sorted = series.OrderBy(v => v).ToList();
            return new MetricSummary
            {
                Metric = metric,
                Count = series.Count,
                Min = sorted.First(),
                Max = sorted.Last(),
                Avg = sorted.Average(),
                P50 = sorted[sorted.Count / 2],
                P95 = sorted[(int)(sorted.Count * 0.95)],
                P99 = sorted[Math.Min((int)(sorted.Count * 0.99), sorted.Count - 1)],
                LastValue = series.Last(),
                Trend = ComputeTrend(series)
            };
        }
    }

    private static string ComputeTrend(List<double> series)
    {
        if (series.Count < 10) return "n/a";
        var recent = series.TakeLast(10).Average();
        var older = series.Take(10).Average();
        return recent > older * 1.1 ? "↑ crescente"
            : recent < older * 0.9 ? "↓ calante" : "→ stabile";
    }

    public Dictionary<string, MetricSummary> GetAll()
    {
        lock (_lock)
            return _timeSeries.Keys.ToDictionary(k => k, k => GetSummary(k));
    }

    public void Clear(string? metric = null)
    {
        lock (_lock)
        {
            if (metric != null) _timeSeries.Remove(metric);
            else _timeSeries.Clear();
        }
    }
}

public class MetricSummary
{
    public string Metric { get; set; } = "";
    public int Count { get; set; }
    public double Min { get; set; }
    public double Max { get; set; }
    public double Avg { get; set; }
    public double P50 { get; set; }
    public double P95 { get; set; }
    public double P99 { get; set; }
    public double LastValue { get; set; }
    public string Trend { get; set; } = "";
}
