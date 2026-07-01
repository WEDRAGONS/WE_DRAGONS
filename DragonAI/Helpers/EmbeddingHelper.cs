namespace DragonAI.Helpers;

public class EmbeddingHelper
{
    public static List<double> Normalize(List<double> vec)
    {
        var mag = Math.Sqrt(vec.Sum(v => v * v));
        if (mag == 0) return vec;
        return vec.Select(v => v / mag).ToList();
    }

    private readonly HttpClient _http;
    private readonly string _model;
    private readonly Dictionary<string, float[]> _cache = new();
    private readonly SemaphoreSlim _lock = new(1, 1);
    private const int MaxCacheSize = 1000;

    public EmbeddingHelper(string ollamaUrl, string model = "nomic-embed-text")
    {
        _http = new HttpClient { BaseAddress = new Uri(ollamaUrl), Timeout = TimeSpan.FromSeconds(30) };
        _model = model;
    }

    public async Task<float[]> GetEmbeddingAsync(string text, bool useCache = true)
    {
        var key = $"{_model}:{text}";
        if (useCache && _cache.TryGetValue(key, out var cached)) return cached;

        await _lock.WaitAsync();
        try
        {
            if (useCache && _cache.TryGetValue(key, out cached)) return cached;

            var payload = new { model = _model, prompt = text };
            var resp = await _http.PostAsJsonAsync("/api/embeddings", payload);
            resp.EnsureSuccessStatusCode();

            var json = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var emb = json.RootElement.GetProperty("embedding").EnumerateArray()
                .Select(e => (float)e.GetDouble()).ToArray();

            if (useCache)
            {
                if (_cache.Count >= MaxCacheSize)
                {
                    var oldest = _cache.Keys.First();
                    _cache.Remove(oldest);
                }
                _cache[key] = emb;
            }
            return emb;
        }
        finally { _lock.Release(); }
    }

    public async Task<List<float[]>> GetBatchEmbeddingsAsync(List<string> texts)
    {
        var tasks = texts.Select(t => GetEmbeddingAsync(t)).ToArray();
        return (await Task.WhenAll(tasks)).ToList();
    }

    public void ClearCache() => _cache.Clear();
    public int CacheSize => _cache.Count;
}
