namespace DragonAI.Brain.Obsidian;
public class SemanticMemoryEngine
{
    public int IndexSize { get; private set; }
    private readonly string _db;
    private readonly HttpClient _ollama;
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly MultiModelRouter _router;
    public SemanticMemoryEngine(DragonConfig cfg, LoggingService log, MultiModelRouter router)
    {
        _cfg = cfg; _log = log; _router = router;
        _db = string.IsNullOrWhiteSpace(cfg.MemoryDbPath) ? PathHelper.GetMemoryDbPath() : cfg.MemoryDbPath;
        _ollama = new HttpClient { BaseAddress = new Uri(cfg.OllamaUrl), Timeout = cfg.BrainTimeout };
        InitDb();
    }


    private void InitDb()
    {
        using var c = new SqliteConnection($"Data Source={_db}");
        c.Open();
        var cmd = c.CreateCommand();
        cmd.CommandText = @"
            CREATE TABLE IF NOT EXISTS memories (
                id TEXT PRIMARY KEY,
                content TEXT,
                role TEXT,
                timestamp TEXT,
                importance REAL,
                emotion TEXT,
                topics TEXT,
                embedding TEXT
            );
            CREATE TABLE IF NOT EXISTS facts (
                id TEXT PRIMARY KEY,
                subject TEXT,
                predicate TEXT,
                object TEXT,
                confidence REAL,
                timestamp TEXT
            );
            CREATE INDEX IF NOT EXISTS idx_mem_time ON memories(timestamp);
        ";
        cmd.ExecuteNonQuery();
    }


    public async Task StoreMemoryAsync(string content, string role = "system", double importance = 0.5)
    {
        var emb = await GenerateEmbeddingAsync(content);
        using var c = new SqliteConnection($"Data Source={_db}");
        await c.OpenAsync();
        var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO memories(id,content,role,timestamp,importance,emotion,topics,embedding) VALUES(@i,@c,@r,@t,@imp,@e,@top,@emb)";
        cmd.Parameters.AddWithValue("@i", Guid.NewGuid().ToString("N"));
        cmd.Parameters.AddWithValue("@c", content);
        cmd.Parameters.AddWithValue("@r", role);
        cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("O"));
        cmd.Parameters.AddWithValue("@imp", importance);
        cmd.Parameters.AddWithValue("@e", "neutro");
        cmd.Parameters.AddWithValue("@top", "[]");
        cmd.Parameters.AddWithValue("@emb", JsonSerializer.Serialize(emb));
        await cmd.ExecuteNonQueryAsync();
        _log.Info($"[SemanticMemory] Ricordo salvato ({emb.Count} dims)");
    }


    public async Task<List<CognitiveMemoryEntry>> SearchAsync(string query, int limit = 20)
    {
        var qEmb = await GenerateEmbeddingAsync(query);
        var results = new List<(CognitiveMemoryEntry entry, double sim)>();
        using var c = new SqliteConnection($"Data Source={_db}");
        await c.OpenAsync();
        var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id,content,role,timestamp,importance,emotion,topics,embedding FROM memories ORDER BY timestamp DESC LIMIT 5000";
        using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var embStr = r.GetString(7);
            var emb = JsonSerializer.Deserialize<List<double>>(embStr) ?? new();
            var sim = CosineSimilarity.Compute(qEmb, emb);
            if (sim > 0.6)
            {
                results.Add((new CognitiveMemoryEntry
                {
                    Id = r.GetString(0),
                    Content = r.GetString(1),
                    Role = r.GetString(2),
                    Timestamp = DateTime.Parse(r.GetString(3)),
                    Importance = r.GetDouble(4),
                    Emotion = r.GetString(5),
                    Topics = JsonSerializer.Deserialize<List<string>>(r.GetString(6)) ?? new(),
                    Embedding = emb
                }, sim));
            }
        }
        return results.OrderByDescending(x => x.sim).Take(limit).Select(x => x.entry).ToList();
    }


    public async Task<List<CognitiveMemoryEntry>> GetRecentAsync(int limit = 50)
    {
        var list = new List<CognitiveMemoryEntry>();
        using var c = new SqliteConnection($"Data Source={_db}");
        await c.OpenAsync();
        var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id,content,role,timestamp,importance,emotion,topics,embedding FROM memories ORDER BY timestamp DESC LIMIT @l";
        cmd.Parameters.AddWithValue("@l", limit);
        using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var embStr = r.GetString(7);
            var emb = JsonSerializer.Deserialize<List<double>>(embStr) ?? new();
            list.Add(new CognitiveMemoryEntry
            {
                Id = r.GetString(0),
                Content = r.GetString(1),
                Role = r.GetString(2),
                Timestamp = DateTime.Parse(r.GetString(3)),
                Importance = r.GetDouble(4),
                Emotion = r.GetString(5),
                Topics = JsonSerializer.Deserialize<List<string>>(r.GetString(6)) ?? new(),
                Embedding = emb
            });
        }
        return list;
    }


    public async Task<int> CountAsync()
    {
        using var c = new SqliteConnection($"Data Source={_db}");
        await c.OpenAsync();
        var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM memories";
        var count = await cmd.ExecuteScalarAsync();
        return Convert.ToInt32(count);
    }


    private async Task<List<double>> GenerateEmbeddingAsync(string text)
    {
        try
        {
            var model = _router.SelectModel(ModelPurpose.Embedding);
            var payload = new { model = model.ModelName, prompt = text };
            var res = await _ollama.PostAsJsonAsync("/api/embeddings", payload);
            var json = await res.Content.ReadAsStringAsync();
            var emb = JsonDocument.Parse(json).RootElement.GetProperty("embedding");
            return emb.EnumerateArray().Select(e => e.GetDouble()).ToList();
        }
        catch (Exception ex)
        {
            _log.Error("[SemanticMemory] Embedding fallito", ex);
            return new();
        }
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    public void ClearIndex() { lock (_indexLock) _index.Clear(); }

    public async Task<List<string>> FindRelatedConceptsAsync(string concept, int limit = 5)
    {
        if (!_index.Any()) return new();
        try
        {
            var emb = await _embeddings.GetEmbeddingAsync(concept);
            var norm = CosineSimilarity.Normalize(emb);
            List<(string Content, double Score)> results;
            lock (_indexLock)
            {
                results = _index.Values
                    .Select(v => (v.Content, Score: CosineSimilarity.Compute(norm, v.Embedding)))
                    .OrderByDescending(x => x.Score)
                    .Skip(1) // skip the concept itself
                    .Take(limit)
                    .ToList();
            }
            return results.Select(r => r.Content[..Math.Min(100, r.Content.Length)]).ToList();
        }
        catch { return new(); }
    }

    public async Task<float[]> GetEmbeddingAsync(string text)
    {
        if (!_cfg.EnableSemanticMemory) return Array.Empty<float>();
        return await _embeddings.GetEmbeddingAsync(text);
    }

    public void IndexMemory(string id, float[] embedding, string content)
    {
        lock (_indexLock) { _index[id] = (CosineSimilarity.Normalize(embedding), content); }
    }

    public async Task<List<string>> SearchSimilarAsync(string query, int limit = 20, double minSimilarity = 0.3)
    {
        if (!_cfg.EnableSemanticMemory || !_index.Any()) return new();

        try
        {
            var queryEmb = await _embeddings.GetEmbeddingAsync(query);
            if (queryEmb.Length == 0) return new();
            var queryNorm = CosineSimilarity.Normalize(queryEmb);

            List<(string Id, double Score)> scored;
            lock (_indexLock)
            {
                scored = _index
                    .Select(kv => (kv.Key, Score: CosineSimilarity.Compute(queryNorm, kv.Value.Embedding)))
                    .Where(x => x.Score >= minSimilarity)
                    .OrderByDescending(x => x.Score)
                    .Take(limit)
                    .ToList();
            }

            return scored.Select(x => x.Id).ToList();
        }
        catch (Exception ex)
        {
            _log.Warn($"[SemanticMemory] SearchSimilar fallita: {ex.Message}");
            return new();
        }
    }
}
