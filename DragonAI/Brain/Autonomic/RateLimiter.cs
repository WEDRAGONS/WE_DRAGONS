// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Brain.Autonomic;
public class RateLimiter
{
    private readonly Dictionary<string, TokenBucket> _buckets = new();
    private readonly object _lock = new();

    public RateLimiter() { }

    public bool TryConsume(string key, int tokens = 1)
    {
        lock (_lock)
        {
            if (!_buckets.TryGetValue(key, out var bucket))
                _buckets[key] = bucket = new TokenBucket(10, 2.0);
            return bucket.TryConsume(tokens);
        }
    }

    public async Task WaitAsync(string key, int tokens = 1, CancellationToken ct = default)
    {
        while (!TryConsume(key, tokens))
        {
            await Task.Delay(100, ct);
        }
    }

    public void SetLimit(string key, int maxTokens, double refillRatePerSecond)
    {
        lock (_lock) { _buckets[key] = new TokenBucket(maxTokens, refillRatePerSecond); }
    }

    public Dictionary<string, (int Current, int Max)> GetStatus()
    {
        lock (_lock)
            return _buckets.ToDictionary(kv => kv.Key,
                kv => (kv.Value.CurrentTokens, kv.Value.MaxTokens));
    }
}

public class TokenBucket
{
    public int MaxTokens { get; }
    private double _currentTokens;
    private double _refillRate;
    private DateTime _lastRefill;
    private readonly object _lock = new();

    public TokenBucket(int maxTokens, double refillRatePerSecond)
    {
        MaxTokens = maxTokens;
        _currentTokens = maxTokens;
        _refillRate = refillRatePerSecond;
        _lastRefill = DateTime.Now;
    }

    public bool TryConsume(int tokens)
    {
        lock (_lock)
        {
            Refill();
            if (_currentTokens < tokens) return false;
            _currentTokens -= tokens;
            return true;
        }
    }

    private void Refill()
    {
        var now = DateTime.Now;
        var elapsed = (now - _lastRefill).TotalSeconds;
        _currentTokens = Math.Min(MaxTokens, _currentTokens + elapsed * _refillRate);
        _lastRefill = now;
    }

    public int CurrentTokens => (int)_currentTokens;
}
