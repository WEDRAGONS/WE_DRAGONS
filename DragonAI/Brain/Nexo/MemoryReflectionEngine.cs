namespace DragonAI.Brain.Nexo;
public class MemoryReflectionEngine
{
    private readonly DragonConfig _cfg;
    private readonly CognitiveMemory _memory;
    private readonly SemanticMemoryEngine? _semantic;
    private readonly HttpClient _ollama;
    private readonly LoggingService _log;
    private readonly MultiModelRouter _router;
    private readonly List<ReflectionInsight> _insights = new();
    private readonly object _lock = new();
    private Timer? _timer;


    public MemoryReflectionEngine(DragonConfig cfg, CognitiveMemory memory, SemanticMemoryEngine? semantic, LoggingService log, MultiModelRouter router)
    {
        _cfg = cfg; _memory = memory; _semantic = semantic; _log = log; _router = router;
        _ollama = new HttpClient { BaseAddress = new Uri(cfg.OllamaUrl), Timeout = cfg.BrainTimeout };
        LoadInsights();
    }


    public void Start()
    {
        if (!_cfg.EnableMemoryReflection) return;
        var interval = TimeSpan.FromMinutes(_cfg.ReflectionIntervalMinutes);
        _timer = new Timer(async _ => await ReflectAsync(), null, interval, interval);
        _log.Info("[MemoryReflection] Avviato timer riflessione");
    }


    public void Stop() => _timer?.Dispose();


    public async Task<List<ReflectionInsight>> ReflectAsync()
    {
        if (!_cfg.EnableMemoryReflection) return new();
        try
        {
            var recent = _semantic != null && _cfg.EnableSemanticMemory
                ? await _semantic.GetRecentAsync(_cfg.ReflectionBatchSize)
                : await _memory.GetRecentAsync(_cfg.ReflectionBatchSize);


            if (recent.Count < 5) return new(); // Troppo pochi ricordi per riflettere


            var insights = new List<ReflectionInsight>();


            // 1. Pattern Recognition
            var pattern = await AnalyzePatternsAsync(recent);
            if (pattern != null) insights.Add(pattern);


            // 2. Connection Discovery
            var connections = await FindConnectionsAsync(recent);
            insights.AddRange(connections);


            // 3. Anomaly Detection
            var anomaly = await DetectAnomaliesAsync(recent);
            if (anomaly != null) insights.Add(anomaly);


            // 4. Proactive Suggestions
            var suggestions = await GenerateSuggestionsAsync(recent, insights);
            insights.AddRange(suggestions);


            lock (_lock)
            {
                _insights.InsertRange(0, insights);
                while (_insights.Count > 100) _insights.RemoveAt(_insights.Count - 1);
            }


            // Salva insights come memorie di sistema
            foreach (var insight in insights)
            {
                await _memory.StoreMemoryAsync(
                    $"[RIFLESSIONE {insight.Type}] {insight.Description} (conf: {insight.Confidence:F2})",
                    "system",
                    Math.Min(1.0, insight.Confidence + 0.2));
            }


            SaveInsights();
            _log.Info($"[MemoryReflection] Generate {insights.Count} insights da {recent.Count} ricordi");
            return insights;
        }
        catch (Exception ex)
        {
            _log.Error("[MemoryReflection] ReflectAsync fallito", ex);
            return new();
        }
    }


    private async Task<ReflectionInsight?> AnalyzePatternsAsync(List<CognitiveMemoryEntry> memories)
    {
        var contents = string.Join("\n", memories.Select(m => $"- {m.Content}"));
        var prompt = $@"Analizza questi ricordi recenti e identifica pattern ricorrenti, temi dominanti o comportamenti dell'utente.
Rispondi in italiano, massimo 3 frasi. Non usare JSON.


RICORDI:
{contents}


PATTERN RILEVATO:";
        try
        {
            var model = _router.SelectModel(ModelPurpose.Reasoning);
            var payload = new { model = model.ModelName, prompt, stream = false };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("response").GetString() ?? "";
            if (string.IsNullOrWhiteSpace(txt)) return null;


            return new ReflectionInsight
            {
                Type = "pattern",
                Description = txt.Trim(),
                Confidence = 0.75,
                RelatedMemoryIds = memories.Take(5).Select(m => m.Id).ToList(),
                Tags = new() { "pattern", "analysis" }
            };
        }
        catch (Exception ex)
        {
            _log.Error("[MemoryReflection] AnalyzePatterns fallito", ex);
            return null;
        }
    }


    private async Task<List<ReflectionInsight>> FindConnectionsAsync(List<CognitiveMemoryEntry> memories)
    {
        var insights = new List<ReflectionInsight>();
        if (memories.Count < 10) return insights;


        // Euristiche interne: trova ricordi simili tra loro
        for (int i = 0; i < Math.Min(memories.Count, 15); i++)
        {
            for (int j = i + 1; j < Math.Min(memories.Count, 15); j++)
            {
                var a = memories[i];
                var b = memories[j];
                if (a.Embedding.Count > 0 && b.Embedding.Count > 0)
                {
                    var sim = CosineSimilarity.Compute(a.Embedding, b.Embedding);
                    if (sim > 0.85 && sim < 0.99) // Simili ma non identici
                    {
                        insights.Add(new ReflectionInsight
                        {
                            Type = "connection",
                            Description = $"Connessione tra '{a.Content[..Math.Min(40, a.Content.Length)]}...' e '{b.Content[..Math.Min(40, b.Content.Length)]}...'",
                            Confidence = sim,
                            RelatedMemoryIds = new() { a.Id, b.Id },
                            Tags = new() { "connection", "similarity" }
                        });
                        if (insights.Count >= 3) return insights;
                    }
                }
            }
        }
        return insights;
    }


    private async Task<ReflectionInsight?> DetectAnomaliesAsync(List<CognitiveMemoryEntry> memories)
    {
        // Euristica: trova ricordi con importanza molto alta o molto bassa rispetto alla media
        var avgImportance = memories.Average(m => m.Importance);
        var anomalies = memories.Where(m => Math.Abs(m.Importance - avgImportance) > 0.5).ToList();
        if (!anomalies.Any()) return null;


        var prompt = $@"Questi ricordi si discostano significativamente dal comportamento medio dell'utente. Cosa potrebbe indicare?
Rispondi in italiano, 1-2 frasi.


RICORDI ANOMALI:
{string.Join("
", anomalies.Select(a => $"- {a.Content}"))}\n\n\nINTERPRETAZIONE:";
        try
        {
            var model = _router.SelectModel(ModelPurpose.Reasoning);
            var payload = new { model = model.ModelName, prompt, stream = false };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("response").GetString() ?? "";
            if (string.IsNullOrWhiteSpace(txt)) return null;


            return new ReflectionInsight
            {
                Type = "anomaly",
                Description = txt.Trim(),
                Confidence = 0.7,
                RelatedMemoryIds = anomalies.Take(3).Select(m => m.Id).ToList(),
                Tags = new() { "anomaly", "deviation" }
            };
        }
        catch (Exception ex)
        {
            _log.Error("[MemoryReflection] DetectAnomalies fallito", ex);
            return null;
        }
    }


    private async Task<List<ReflectionInsight>> GenerateSuggestionsAsync(List<CognitiveMemoryEntry> memories, List<ReflectionInsight> currentInsights)
    {
        var insights = new List<ReflectionInsight>();
        var prompt = $@"Basandoti su questi pattern e ricordi, suggerisci 1-2 azioni proattive che DRAGON potrebbe intraprendere per essere più utile.
Rispondi in italiano, massimo 2 frasi.


PATTERN:
{string.Join("
", currentInsights.Select(i => $"- {i.Type}: {i.Description}"))}\n\n\nSUGGERIMENTO:";
        try
        {
            var model = _router.SelectModel(ModelPurpose.Reasoning);
            var payload = new { model = model.ModelName, prompt, stream = false };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("response").GetString() ?? "";
            if (!string.IsNullOrWhiteSpace(txt))
            {
                insights.Add(new ReflectionInsight
                {
                    Type = "suggestion",
                    Description = txt.Trim(),
                    Confidence = 0.65,
                    RelatedMemoryIds = memories.Take(3).Select(m => m.Id).ToList(),
                    Tags = new() { "suggestion", "proactive" }
                });
            }
        }
        catch (Exception ex)
        {
            _log.Error("[MemoryReflection] GenerateSuggestions fallito", ex);
        }
        return insights;
    }


    public List<ReflectionInsight> GetAllInsights()
    {
        lock (_lock) return _insights.ToList();
    }


    public List<ReflectionInsight> GetRecentInsights(int count = 10)
    {
        lock (_lock) return _insights.Take(count).ToList();
    }


    private void SaveInsights()
    {
        try
        {
            var path = PathHelper.GetReflectionPath();
            lock (_lock)
            {
                File.WriteAllText(path, JsonSerializer.Serialize(_insights, new JsonSerializerOptions { WriteIndented = true }));
            }
        }
        catch (Exception ex) { _log.Error("[MemoryReflection] SaveInsights fallito", ex); }
    }


    private void LoadInsights()
    {
        try
        {
            var path = PathHelper.GetReflectionPath();
            if (!File.Exists(path)) return;
            var loaded = JsonSerializer.Deserialize<List<ReflectionInsight>>(File.ReadAllText(path));
            if (loaded != null)
            {
                lock (_lock) _insights.AddRange(loaded);
            }
        }
        catch (Exception ex) { _log.Error("[MemoryReflection] LoadInsights fallito", ex); }
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    private async Task<ReflectionInsight?> AnalyzeSentimentTrendsAsync(
        List<CognitiveMemoryEntry> memories)
    {
        var emotionGroups = memories
            .GroupBy(m => m.Emotion)
            .OrderByDescending(g => g.Count())
            .ToList();

        if (!emotionGroups.Any()) return null;

        var dominantEmotion = emotionGroups.First().Key;
        var emotionDist = string.Join(", ", emotionGroups
            .Take(4).Select(g => $"{g.Key}:{g.Count()}"));

        var recentEmotions = memories.Take(10).Select(m => m.Emotion).ToList();
        var isGettingNegative = recentEmotions.Count(e =>
            e is "frustrated" or "urgent" or "confused") > recentEmotions.Count / 2;

        if (dominantEmotion == "neutral" && !isGettingNegative) return null;

        string description;
        InsightPriority priority;

        if (isGettingNegative)
        {
            description = $"Tendenza emotiva negativa rilevata recentemente: {emotionDist}. L'utente sembra in difficoltà.";
            priority = InsightPriority.High;
        }
        else
        {
            description = $"Emozione dominante: '{dominantEmotion}'. Distribuzione: {emotionDist}.";
            priority = InsightPriority.Low;
        }

        return new ReflectionInsight
        {
            Type = "sentiment",
            Description = description,
            Confidence = 0.65,
            Impact = isGettingNegative ? 0.8 : 0.4,
            IsActionable = isGettingNegative,
            ActionSuggestion = isGettingNegative
                ? "Adottare tono più supportivo e offrire aiuto proattivo" : null,
            Priority = priority,
            Tags = new() { "sentiment", "emotion", dominantEmotion }
        };
    }

    private async Task<string> CallOllamaAsync(string prompt, ModelPurpose purpose, double temp = 0.4)
    {
        try
        {
            var model = _router.SelectModel(purpose);
            var payload = new
            {
                model = model.ModelName,
                prompt,
                stream = false,
                options = new { temperature = temp, num_predict = 512, top_p = 0.9 }
            };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            res.EnsureSuccessStatusCode();
            return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
                .RootElement.GetProperty("response").GetString() ?? "";
        }
        catch (Exception ex)
        {
            _log.Warn($"[MemoryReflection] CallOllama fallito: {ex.Message}");
            return "";
        }
    }

    private static List<ReflectionInsight> DeduplicateInsights(List<ReflectionInsight> insights)
    {
        var seen = new HashSet<string>();
        var result = new List<ReflectionInsight>();
        foreach (var i in insights)
        {
            var key = $"{i.Type}:{i.Description[..Math.Min(50, i.Description.Length)]}";
            if (seen.Add(key)) result.Add(i);
        }
        return result;
    }

    private async Task<List<ReflectionInsight>> ExtractLearnedFactsAsync(
        List<CognitiveMemoryEntry> memories)
    {
        var insights = new List<ReflectionInsight>();
        var contents = FormatMemoriesForPrompt(memories.Take(25).ToList());

        var prompt = $"""
            Sei DRAGON. Estrai fatti concreti appresi da questi ricordi.
            RICORDI:
            {contents}
            
            Quali informazioni OGGETTIVE sull'utente o sul suo lavoro puoi dedurre?
            Solo fatti certi, non speculazioni.
            Formato: "soggetto | predicato | oggetto" (uno per riga, max 5)
            FATTI:
            """;

        var txt = await CallOllamaAsync(prompt, ModelPurpose.Reflection, temp: 0.1);
        if (string.IsNullOrWhiteSpace(txt)) return insights;

        var lines = txt.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Where(l => l.Contains("|"))
            .Take(5)
            .ToList();

        foreach (var line in lines)
        {
            var parts = line.Split('|').Select(p => p.Trim()).ToArray();
            if (parts.Length < 3) continue;

            await _memory.StoreFactAsync(parts[0], parts[1], parts[2], 0.7, "reflection");

            insights.Add(new ReflectionInsight
            {
                Type = "fact",
                Description = $"{parts[0]} {parts[1]} {parts[2]}",
                Confidence = 0.70,
                Impact = 0.75,
                IsActionable = false,
                Priority = InsightPriority.Medium,
                Tags = new() { "fact", "knowledge" }
            });
        }

        return insights;
    }

    private async Task<List<ReflectionInsight>> FindSemanticConnectionsAsync(
        List<CognitiveMemoryEntry> memories)
    {
        var insights = new List<ReflectionInsight>();

        // Raggruppa per topic
        var byTopic = memories
            .Where(m => m.Topics.Any())
            .GroupBy(m => m.Topics.First())
            .Where(g => g.Count() >= 2)
            .ToList();

        foreach (var group in byTopic.Take(3))
        {
            var items = group.Take(5).ToList();
            var contents = FormatMemoriesForPrompt(items);

            var prompt = $"""
                Sei DRAGON. Questi ricordi condividono il tema '{group.Key}'.
                RICORDI:
                {contents}
                
                Trova UNA connessione non ovvia tra questi ricordi.
                Cosa lega questi elementi in modo interessante?
                Rispondi in italiano, 1-2 frasi, sii specifico.
                CONNESSIONE:
                """;

            var txt = await CallOllamaAsync(prompt, ModelPurpose.Reflection, temp: 0.5);
            if (string.IsNullOrWhiteSpace(txt)) continue;

            insights.Add(new ReflectionInsight
            {
                Type = "connection",
                Description = $"[{group.Key}] {txt.Trim()}",
                Confidence = 0.65,
                Impact = 0.6,
                IsActionable = false,
                Priority = InsightPriority.Low,
                RelatedMemoryIds = items.Select(m => m.Id).ToList(),
                Tags = new() { "connection", group.Key }
            });
        }

        return insights;
    }

    private static string FormatMemoriesForPrompt(List<CognitiveMemoryEntry> memories)
    {
        return string.Join("\n", memories.Select(m =>
            $"[{m.Timestamp:MM-dd HH:mm}][{m.Role}][{m.Emotion}] {m.Content[..Math.Min(120, m.Content.Length)]}"));
    }

    private async Task<ReflectionInsight?> GenerateMetaCognitiveInsightsAsync(
        List<CognitiveMemoryEntry> memories)
    {
        // Analizza il modo in cui DRAGON sta rispondendo
        var dragonResponses = memories
            .Where(m => m.Role == "assistant")
            .Take(15)
            .ToList();

        if (dragonResponses.Count < 5) return null;

        var responseContents = FormatMemoriesForPrompt(dragonResponses);

        var prompt = $"""
            Sei DRAGON in modalità auto-riflessione.
            Queste sono le TUE risposte recenti agli utenti:
            {responseContents}
            
            Analizza criticamente come stai rispondendo:
            - Sei abbastanza preciso?
            - Stai rispettando le preferenze dell'utente?
            - C'è qualcosa che potresti fare meglio?
            
            Rispondi in italiano, 2 frasi concrete di auto-critica costruttiva.
            META-ANALISI:
            """;

        var txt = await CallOllamaAsync(prompt, ModelPurpose.Reflection, temp: 0.3);
        if (string.IsNullOrWhiteSpace(txt)) return null;

        return new ReflectionInsight
        {
            Type = "meta_cognitive",
            Description = txt.Trim(),
            Confidence = 0.60,
            Impact = 0.7,
            IsActionable = true,
            ActionSuggestion = "Applicare auto-correzione al comportamento",
            Priority = InsightPriority.Medium,
            Tags = new() { "meta", "self_improvement", "quality" }
        };
    }

    private async Task<List<ReflectionInsight>> GenerateProactiveSuggestionsAsync(
        List<CognitiveMemoryEntry> memories)
    {
        var insights = new List<ReflectionInsight>();
        var recentContents = FormatMemoriesForPrompt(memories.Take(15).ToList());

        var prompt = $"""
            Sei DRAGON. Basandoti su questi ricordi, genera 2-3 suggerimenti proattivi.
            RICORDI RECENTI:
            {recentContents}
            
            Cosa potrebbe essere utile fare SUBITO che l'utente non ha ancora chiesto?
            Suggerimenti concreti e actionable, non generici.
            Rispondi in italiano come lista numerata (1. ... 2. ... 3. ...):
            SUGGERIMENTI:
            """;

        var txt = await CallOllamaAsync(prompt, ModelPurpose.Reflection, temp: 0.6);
        if (string.IsNullOrWhiteSpace(txt)) return insights;

        var lines = txt.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Where(l => l.TrimStart().StartsWith("1.") || l.TrimStart().StartsWith("2.") || l.TrimStart().StartsWith("3."))
            .Select(l => System.Text.RegularExpressions.Regex.Replace(l.Trim(), @"^\d+\.\s*", ""))
            .Where(l => l.Length > 10)
            .Take(3)
            .ToList();

        foreach (var suggestion in lines)
        {
            insights.Add(new ReflectionInsight
            {
                Type = "suggestion",
                Description = suggestion,
                Confidence = 0.60,
                Impact = 0.65,
                IsActionable = true,
                ActionSuggestion = suggestion,
                Priority = InsightPriority.Medium,
                Tags = new() { "suggestion", "proactive" }
            });
        }

        return insights;
    }

    public async Task<List<ReflectionInsight>> GetActionableInsightsAsync()
    {
        lock (_insightLock)
            return _insights.Where(i => i.IsActionable).Take(10).ToList();
    }

    public async Task<List<ReflectionInsight>> GetInsightsByTypeAsync(string type, int count = 10)
    {
        lock (_insightLock)
            return _insights.Where(i => i.Type == type).Take(count).ToList();
    }

    private Dictionary<string, int> GetInsightsByTypeStats()
    {
        lock (_insightLock)
            return _insights.GroupBy(i => i.Type)
                .ToDictionary(g => g.Key, g => g.Count());
    }

    public async Task<List<ReflectionInsight>> GetRecentInsightsAsync(int count = 10)
    {
        lock (_insightLock) return _insights.Take(count).ToList();
    }

    public ReflectionStats GetStats() => new()
    {
        TotalReflections = _totalReflections,
        TotalInsights = _totalInsights,
        LastReflection = _lastReflection,
        InsightsByType = GetInsightsByTypeStats(),
        IsCurrentlyReflecting = _isReflecting
    }

    private void LoadPersistedInsights()
    {
        var path = PathHelper.GetInsightsPath();
        if (!File.Exists(path)) return;
        try
        {
            var json = File.ReadAllText(path);
            var loaded = JsonSerializer.Deserialize<List<ReflectionInsight>>(json);
            if (loaded != null)
            {
                lock (_insightLock) { _insights.AddRange(loaded); }
                _log.Debug($"[MemoryReflection] Caricati {loaded.Count} insights persistiti");
            }
        }
        catch (Exception ex) { _log.Warn($"[MemoryReflection] Load insights fallito: {ex.Message}"); }
    }

    private void PersistInsights()
    {
        var path = PathHelper.GetInsightsPath();
        try
        {
            List<ReflectionInsight> toSave;
            lock (_insightLock) toSave = _insights.Take(100).ToList();
            File.WriteAllText(path, JsonSerializer.Serialize(toSave,
                new JsonSerializerOptions { WriteIndented = false }));
        }
        catch (Exception ex) { _log.Warn($"[MemoryReflection] Persist fallito: {ex.Message}"); }
    }

    private static List<ReflectionInsight> PrioritizeInsights(
        List<ReflectionInsight> insights, List<CognitiveMemoryEntry> memories)
    {
        var topicFreq = memories.SelectMany(m => m.Topics)
            .GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());

        return insights
            .Select(i =>
            {
                var topicBonus = i.Tags.Any(t => topicFreq.ContainsKey(t))
                    ? 0.1 : 0;
                return (Insight: i, Score: i.Confidence * 0.5 + i.Impact * 0.3 + topicBonus);
            })
            .OrderByDescending(x => x.Score)
            .Select(x => x.Insight)
            .ToList();
    }

    private async Task<IEnumerable<ReflectionInsight>> WrapInsight(Task<ReflectionInsight?> task)
    {
        var r = await task;
        return r != null ? new[] { r } : Array.Empty<ReflectionInsight>();
    }
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class ReflectionStats
{
    public int TotalReflections { get; init; }
    public int TotalInsights { get; init; }
    public DateTime LastReflection { get; init; }
    public Dictionary<string, int> InsightsByType { get; init; } = new();
    public bool IsCurrentlyReflecting { get; init; }
    public string TimeSinceLastReflection =>
        LastReflection == DateTime.MinValue ? "Mai" :
        (DateTime.Now - LastReflection).TotalMinutes < 60
            ? $"{(int)(DateTime.Now - LastReflection).TotalMinutes}min fa"
            : $"{(int)(DateTime.Now - LastReflection).TotalHours}h fa";
}
