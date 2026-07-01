namespace DragonAI.Brain.Nexo;
public class CognitiveMemory
{
    private readonly string _db;
    private readonly HttpClient _ollama;
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly MultiModelRouter _router;
    private readonly SemanticMemoryEngine? _semantic;
    public CognitiveMemory(DragonConfig cfg, LoggingService log, MultiModelRouter router, SemanticMemoryEngine? semantic = null)
    {
        _cfg = cfg; _log = log; _router = router; _semantic = semantic;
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
            CREATE TABLE IF NOT EXISTS memories(id TEXT PRIMARY KEY, content TEXT, role TEXT, timestamp TEXT, importance REAL, emotion TEXT, topics TEXT, embedding TEXT);
            CREATE TABLE IF NOT EXISTS facts(id TEXT PRIMARY KEY, subject TEXT, predicate TEXT, object TEXT, confidence REAL, timestamp TEXT);
            CREATE INDEX IF NOT EXISTS idx_mem_time ON memories(timestamp);
        ";
        cmd.ExecuteNonQuery();
    }


    public async Task StoreMemoryAsync(string content, string role = "system", double importance = 0.5)
    {
        if (_semantic != null && _cfg.EnableSemanticMemory)
        {
            await _semantic.StoreMemoryAsync(content, role, importance);
            return;
        }
        // Fallback legacy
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
        cmd.Parameters.AddWithValue("@emb", "[]");
        await cmd.ExecuteNonQueryAsync();
    }


    public async Task<List<CognitiveMemoryEntry>> SearchAsync(string query, int limit = 20)
    {
        if (_semantic != null && _cfg.EnableSemanticMemory)
            return await _semantic.SearchAsync(query, limit);
        // Fallback legacy LIKE
        var list = new List<CognitiveMemoryEntry>();
        using var c = new SqliteConnection($"Data Source={_db}");
        await c.OpenAsync();
        var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id,content,role,timestamp,importance,emotion,topics FROM memories WHERE content LIKE @q ORDER BY timestamp DESC LIMIT @l";
        cmd.Parameters.AddWithValue("@q", $"%{query}%");
        cmd.Parameters.AddWithValue("@l", limit);
        using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new CognitiveMemoryEntry
            {
                Id = r.GetString(0), Content = r.GetString(1), Role = r.GetString(2),
                Timestamp = DateTime.Parse(r.GetString(3)), Importance = r.GetDouble(4),
                Emotion = r.GetString(5), Topics = JsonSerializer.Deserialize<List<string>>(r.GetString(6)) ?? new()
            });
        }
        return list;
    }


    public async Task<List<CognitiveMemoryEntry>> GetRecentAsync(int limit = 50)
    {
        if (_semantic != null && _cfg.EnableSemanticMemory)
            return await _semantic.GetRecentAsync(limit);
        var list = new List<CognitiveMemoryEntry>();
        using var c = new SqliteConnection($"Data Source={_db}");
        await c.OpenAsync();
        var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id,content,role,timestamp,importance,emotion,topics,type,is_consolidated,access_count FROM memories ORDER BY timestamp DESC LIMIT @l";
        cmd.Parameters.AddWithValue("@l", limit);
        using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new CognitiveMemoryEntry
            {
                Id = r.GetString(0), Content = r.GetString(1), Role = r.GetString(2),
                Timestamp = DateTime.Parse(r.GetString(3)), Importance = r.GetDouble(4),
                Emotion = r.GetString(5), Topics = JsonSerializer.Deserialize<List<string>>(r.GetString(6)) ?? new()
            });
        }
        return list;
    }


    public async Task<int> CountAsync()
    {
        if (_semantic != null && _cfg.EnableSemanticMemory) return await _semantic.CountAsync();
        using var c = new SqliteConnection($"Data Source={_db}");
        await c.OpenAsync();
        var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM memories";
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }


    public async Task ExtractFactsAsync(string content)
    {
        if (!_cfg.EnableFactExtraction) return;
        var prompt = $@"Estrai fatti (soggetto-predicato-oggetto) da: {content}
JSON: {{""facts"":[{{""subject"":"""",""predicate"":"""",""object"":"""",""confidence"":0.9}}]}}";
        try
        {
            var model = _router.SelectModel(ModelPurpose.Reasoning);
            var payload = new { model = model.ModelName, prompt, stream = false, format = "json" };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("response").GetString() ?? "";
            var jsonStr = JsonHelper.ExtractJsonBlock(txt);
            if (string.IsNullOrWhiteSpace(jsonStr)) return;
            var doc = JsonDocument.Parse(jsonStr);
            if (!doc.RootElement.TryGetProperty("facts", out var facts)) return;
            using var c = new SqliteConnection($"Data Source={_db}");
            await c.OpenAsync();
            foreach (var fact in facts.EnumerateArray())
            {
                var cmd = c.CreateCommand();
                cmd.CommandText = "INSERT INTO facts(id,subject,predicate,object,confidence,timestamp) VALUES(@i,@s,@p,@o,@c,@t)";
                cmd.Parameters.AddWithValue("@i", Guid.NewGuid().ToString("N"));
                cmd.Parameters.AddWithValue("@s", fact.GetProperty("subject").GetString() ?? "");
                cmd.Parameters.AddWithValue("@p", fact.GetProperty("predicate").GetString() ?? "");
                cmd.Parameters.AddWithValue("@o", fact.GetProperty("object").GetString() ?? "");
                cmd.Parameters.AddWithValue("@c", fact.GetProperty("confidence").GetDouble());
                cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("O"));
                await cmd.ExecuteNonQueryAsync();
            }
        }
        catch (Exception ex) { _log.Error("ExtractFacts fallito", ex); }
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    public async Task ApplyCognitiveDecayAsync()
    {
        using var c = OpenConnection();
        await c.OpenAsync();
        using var cmd = c.CreateCommand();

        // Ebbinghaus forgetting curve: decay = e^(-t/τ) dove τ dipende dall'importanza
        cmd.CommandText = """
            UPDATE memories SET
                decay_factor = CASE
                    WHEN importance >= 0.8 THEN MAX(0.3, decay_factor * 0.995)
                    WHEN importance >= 0.6 THEN MAX(0.2, decay_factor * 0.990)
                    WHEN importance >= 0.4 THEN MAX(0.1, decay_factor * 0.985)
                    ELSE MAX(0.05, decay_factor * 0.975)
                END
            WHERE is_consolidated = 0
              AND timestamp < datetime('now', '-1 hour')
              AND role != 'system'
            """;
        var affected = await cmd.ExecuteNonQueryAsync();
        if (affected > 0)
            _log.Debug($"[Memory] Decay applicato a {affected} ricordi");
    }

    public void ClearSearchCache() { lock (_scLock) _searchCache.Clear(); }

    private async Task<double> ComputeAdaptiveImportanceAsync(
        string content, double baseImportance, string role)
    {
        var score = baseImportance;

        // Fattori che aumentano importanza
        if (role == "system") score = Math.Max(score, 0.9);
        if (content.Length > 200) score += 0.05;
        if (content.Contains("importante", StringComparison.OrdinalIgnoreCase)) score += 0.1;
        if (content.Contains("ricorda", StringComparison.OrdinalIgnoreCase)) score += 0.15;
        if (content.Contains("errore", StringComparison.OrdinalIgnoreCase)) score += 0.1;
        if (content.Contains("completato", StringComparison.OrdinalIgnoreCase)) score += 0.08;

        // Penalizza risposte molto corte
        if (content.Length < 20) score *= 0.5;

        return Math.Min(1.0, Math.Max(0.0, score));
    }

    public async Task<int> ConsolidateMemoriesAsync()
    {
        using var c = OpenConnection();
        await c.OpenAsync();

        // Trova candidati alla consolidazione
        using var sel = c.CreateCommand();
        sel.CommandText = """
            SELECT id FROM memories
            WHERE is_consolidated = 0
              AND importance >= 0.7
              AND access_count >= 3
              AND timestamp < datetime('now', '-24 hours')
            ORDER BY importance DESC
            LIMIT 50
            """;

        var ids = new List<string>();
        using (var r = await sel.ExecuteReaderAsync())
            while (r.Read()) ids.Add(r.GetString(0));

        if (!ids.Any()) return 0;

        // Segna come consolidate
        using var upd = c.CreateCommand();
        var placeholders = string.Join(",", ids.Select((_, i) => $"@id{i}"));
        upd.CommandText = $"""
            UPDATE memories SET
                is_consolidated = 1,
                decay_factor = MIN(1.0, decay_factor * 1.2),
                importance = MIN(1.0, importance * 1.1)
            WHERE id IN ({placeholders})
            """;
        for (int i = 0; i < ids.Count; i++)
            upd.Parameters.AddWithValue($"@id{i}", ids[i]);

        await upd.ExecuteNonQueryAsync();
        _log.Info($"[Memory] Consolidati {ids.Count} ricordi importanti");
        return ids.Count;
    }

    private static string DetectEmotionFast(string text)
    {
        var lower = text.ToLower();
        if (lower.Contains("errore") || lower.Contains("fallito") || lower.Contains("problema")) return "frustrated";
        if (lower.Contains("ottimo") || lower.Contains("perfetto") || lower.Contains("completato")) return "satisfied";
        if (lower.Contains("interessante") || lower.Contains("curioso")) return "curious";
        if (lower.Contains("urgente") || lower.Contains("subito") || lower.Contains("importante")) return "urgent";
        if (lower.Contains("grazie") || lower.Contains("bravo")) return "grateful";
        return "neutral";
    }

    private static List<string> ExtractTopicsFast(string text)
    {
        var topics = new List<string>();
        var lower = text.ToLower();

        var domainKeywords = new Dictionary<string, string[]>
        {
            ["coding"] = new[] { "codice", "funzione", "classe", "bug", "errore", "programma", "script" },
            ["ai"] = new[] { "ai", "modello", "ollama", "llm", "agente", "autonomia" },
            ["file"] = new[] { "file", "cartella", "directory", "percorso", "path" },
            ["web"] = new[] { "browser", "sito", "url", "web", "pagina", "navigare" },
            ["system"] = new[] { "sistema", "windows", "processo", "memoria", "cpu", "disco" },
            ["memory"] = new[] { "ricorda", "memoria", "dimentica", "ricordo", "storia" },
            ["task"] = new[] { "obiettivo", "task", "compito", "goal", "completare", "fare" }
        };

        foreach (var kv in domainKeywords)
            if (kv.Value.Any(k => lower.Contains(k)))
                topics.Add(kv.Key);

        return topics;
    }

    private async Task<List<CognitiveMemoryEntry>> FullTextSearchAsync(string query, int limit)
    {
        using var c = OpenConnection();
        await c.OpenAsync();
        using var cmd = c.CreateCommand();

        var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(5).Select(w => $"%{w}%").ToList();

        if (!words.Any()) return await GetRecentAsync(limit);

        var conditions = string.Join(" OR ", words.Select((_, i) => $"content LIKE @w{i}"));
        cmd.CommandText = $"""
            SELECT * FROM memories
            WHERE ({conditions})
              AND decay_factor > 0.05
            ORDER BY importance DESC, timestamp DESC
            LIMIT {limit}
            """;

        for (int i = 0; i < words.Count; i++)
            cmd.Parameters.AddWithValue($"@w{i}", words[i]);

        return await ReadEntriesAsync(cmd);
    }

    private async Task<List<CognitiveMemoryEntry>> GetByIdsAsync(IEnumerable<string> ids)
    {
        var idList = ids.ToList();
        if (!idList.Any()) return new();

        using var c = OpenConnection();
        await c.OpenAsync();
        using var cmd = c.CreateCommand();
        var placeholders = string.Join(",", idList.Select((_, i) => $"@id{i}"));
        cmd.CommandText = $"SELECT * FROM memories WHERE id IN ({placeholders})";
        for (int i = 0; i < idList.Count; i++)
            cmd.Parameters.AddWithValue($"@id{i}", idList[i]);
        return await ReadEntriesAsync(cmd);
    }

    private async Task<int> GetCountAsync()
    {
        using var c = OpenConnection();
        await c.OpenAsync();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM memories";
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    public async Task<MemoryStats> GetStatsAsync()
    {
        using var c = OpenConnection();
        await c.OpenAsync();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            SELECT
                COUNT(*) as total,
                AVG(importance) as avg_imp,
                SUM(CASE WHEN is_consolidated=1 THEN 1 ELSE 0 END) as consolidated,
                SUM(CASE WHEN type='episodic' THEN 1 ELSE 0 END) as episodic,
                SUM(CASE WHEN type='semantic' THEN 1 ELSE 0 END) as semantic,
                SUM(CASE WHEN type='system' THEN 1 ELSE 0 END) as system_count,
                MAX(timestamp) as latest
            FROM memories
            """;

        using var r = await cmd.ExecuteReaderAsync();
        if (r.Read())
        {
            return new MemoryStats
            {
                TotalEntries = r.GetInt32(0),
                AvgImportance = r.IsDBNull(1) ? 0 : r.GetDouble(1),
                ConsolidatedCount = r.GetInt32(2),
                EpisodicCount = r.GetInt32(3),
                SemanticCount = r.GetInt32(4),
                SystemCount = r.GetInt32(5),
                LatestTimestamp = r.IsDBNull(6) ? DateTime.MinValue : DateTime.Parse(r.GetString(6)),
                WorkingMemorySize = _workingMemory.Count
            };
        }
        return new MemoryStats();
    }

    public IReadOnlyList<CognitiveMemoryEntry> GetWorkingMemory()
    { lock (_wmLock) return _workingMemory.ToList(); }

    private async Task IncrementAccessAsync(string id)
    {
        using var c = OpenConnection();
        await c.OpenAsync();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            UPDATE memories SET access_count = access_count + 1,
            last_accessed = @la WHERE id = @id
            """;
        cmd.Parameters.AddWithValue("@la", DateTime.Now.ToString("O"));
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync();
    }

    private SqliteConnection OpenConnection() =>
        new($"Data Source={_db}");

    private async Task PersistAsync(CognitiveMemoryEntry entry)
    {
        using var c = OpenConnection();
        await c.OpenAsync();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            INSERT OR REPLACE INTO memories
            (id, content, role, timestamp, importance, emotion, topics, embedding, type,
             access_count, last_accessed, decay_factor, is_consolidated, source, tags)
            VALUES(@id, @ct, @ro, @ts, @im, @em, @tp, @eb, @ty,
                   @ac, @la, @df, @ic, @sr, @tg)
            """;
        cmd.Parameters.AddWithValue("@id", entry.Id);
        cmd.Parameters.AddWithValue("@ct", entry.Content);
        cmd.Parameters.AddWithValue("@ro", entry.Role);
        cmd.Parameters.AddWithValue("@ts", entry.Timestamp.ToString("O"));
        cmd.Parameters.AddWithValue("@im", entry.Importance);
        cmd.Parameters.AddWithValue("@em", entry.Emotion);
        cmd.Parameters.AddWithValue("@tp", JsonSerializer.Serialize(entry.Topics));
        cmd.Parameters.AddWithValue("@eb", entry.Embedding != null
            ? JsonSerializer.Serialize(entry.Embedding) : DBNull.Value);
        cmd.Parameters.AddWithValue("@ty", entry.Type.ToString().ToLower());
        cmd.Parameters.AddWithValue("@ac", entry.AccessCount);
        cmd.Parameters.AddWithValue("@la", entry.LastAccessed.ToString("O"));
        cmd.Parameters.AddWithValue("@df", entry.DecayFactor);
        cmd.Parameters.AddWithValue("@ic", entry.IsConsolidated ? 1 : 0);
        cmd.Parameters.AddWithValue("@sr", entry.Source ?? "");
        cmd.Parameters.AddWithValue("@tg", JsonSerializer.Serialize(entry.Tags));
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task PruneOldestAsync(int count)
    {
        using var c = OpenConnection();
        await c.OpenAsync();
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"""
            DELETE FROM memories WHERE id IN (
                SELECT id FROM memories
                WHERE is_consolidated = 0 AND role != 'system'
                ORDER BY importance ASC, timestamp ASC, decay_factor ASC
                LIMIT {count}
            )
            """;
        var deleted = await cmd.ExecuteNonQueryAsync();
        _log.Debug($"[Memory] Pruning: eliminati {deleted} ricordi vecchi");
    }

    private List<CognitiveMemoryEntry> RankResults(
        List<CognitiveMemoryEntry> results, string query, int limit)
    {
        var queryWords = query.ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();

        return results
            .Select(r =>
            {
                var textSim = CosineSimilarity.TextSimilarity(query, r.Content);
                var importanceBonus = r.Importance * 0.3;
                var recencyBonus = Math.Exp(-(DateTime.Now - r.Timestamp).TotalHours * 0.01) * 0.2;
                var accessBonus = Math.Log(1 + r.AccessCount) * 0.05;
                var decayPenalty = r.DecayFactor * 0.15;
                var score = textSim * 0.3 + importanceBonus + recencyBonus + accessBonus + decayPenalty;
                return (Entry: r, Score: score);
            })
            .OrderByDescending(x => x.Score)
            .Take(limit)
            .Select(x => x.Entry)
            .ToList();
    }

    private async Task<List<CognitiveMemoryEntry>> ReadEntriesAsync(SqliteCommand cmd)
    {
        var entries = new List<CognitiveMemoryEntry>();
        using var reader = await cmd.ExecuteReaderAsync();
        while (reader.Read())
        {
            try
            {
                var entry = new CognitiveMemoryEntry
                {
                    Id = reader.GetString(reader.GetOrdinal("id")),
                    Content = reader.GetString(reader.GetOrdinal("content")),
                    Role = reader.GetString(reader.GetOrdinal("role")),
                    Timestamp = DateTime.Parse(reader.GetString(reader.GetOrdinal("timestamp"))),
                    Importance = reader.GetDouble(reader.GetOrdinal("importance")),
                    Emotion = reader.GetString(reader.GetOrdinal("emotion")),
                    DecayFactor = reader.GetDouble(reader.GetOrdinal("decay_factor")),
                    IsConsolidated = reader.GetInt32(reader.GetOrdinal("is_consolidated")) == 1,
                    AccessCount = reader.GetInt32(reader.GetOrdinal("access_count"))
                };

                var topicsOrd = reader.GetOrdinal("topics");
                if (!reader.IsDBNull(topicsOrd))
                    entry.Topics = JsonSerializer.Deserialize<List<string>>(
                        reader.GetString(topicsOrd)) ?? new();

                var typeStr = reader.GetString(reader.GetOrdinal("type"));
                if (Enum.TryParse<MemoryType>(typeStr, true, out var mt)) entry.Type = mt;

                entries.Add(entry);
            }
            catch (Exception ex) { _log.Warn($"[Memory] ReadEntry errore: {ex.Message}"); }
        }
        return entries;
    }

    public async Task StoreFactAsync(string subject, string predicate, string obj,
        double confidence = 0.8, string? source = null)
    {
        // Verifica se fatto già esiste
        using var c = OpenConnection();
        await c.OpenAsync();

        using var check = c.CreateCommand();
        check.CommandText = """
            SELECT id, reinforcement_count FROM facts
            WHERE subject = @s AND predicate = @p AND object = @o
            """;
        check.Parameters.AddWithValue("@s", subject.ToLower());
        check.Parameters.AddWithValue("@p", predicate.ToLower());
        check.Parameters.AddWithValue("@o", obj.ToLower());

        using var reader = await check.ExecuteReaderAsync();
        if (reader.Read())
        {
            // Rinforza il fatto esistente
            var id = reader.GetString(0);
            var count = reader.GetInt32(1) + 1;
            reader.Close();

            using var upd = c.CreateCommand();
            upd.CommandText = """
                UPDATE facts SET reinforcement_count = @c,
                confidence = MIN(0.99, confidence + 0.05)
                WHERE id = @id
                """;
            upd.Parameters.AddWithValue("@c", count);
            upd.Parameters.AddWithValue("@id", id);
            await upd.ExecuteNonQueryAsync();
            return;
        }
        reader.Close();

        using var ins = c.CreateCommand();
        ins.CommandText = """
            INSERT INTO facts(id, subject, predicate, object, confidence, timestamp, source)
            VALUES(@i, @s, @p, @o, @c, @t, @src)
            """;
        ins.Parameters.AddWithValue("@i", Guid.NewGuid().ToString("N"));
        ins.Parameters.AddWithValue("@s", subject.ToLower());
        ins.Parameters.AddWithValue("@p", predicate.ToLower());
        ins.Parameters.AddWithValue("@o", obj.ToLower());
        ins.Parameters.AddWithValue("@c", confidence);
        ins.Parameters.AddWithValue("@t", DateTime.Now.ToString("O"));
        ins.Parameters.AddWithValue("@src", source ?? "");
        await ins.ExecuteNonQueryAsync();
    }

    private void UpdateWorkingMemory(CognitiveMemoryEntry entry)
    {
        lock (_wmLock)
        {
            _workingMemory.AddFirst(entry);
            while (_workingMemory.Count > _cfg.WorkingMemoryCapacity)
                _workingMemory.RemoveLast();
        }
    }
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class MemoryStats
{
    public int TotalEntries { get; set; }
    public double AvgImportance { get; set; }
    public int ConsolidatedCount { get; set; }
    public int EpisodicCount { get; set; }
    public int SemanticCount { get; set; }
    public int SystemCount { get; set; }
    public DateTime LatestTimestamp { get; set; }
    public int WorkingMemorySize { get; set; }
}
