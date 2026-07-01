namespace DragonAI.Brain.Perception;
public class IntentClassifier
{
    private readonly DragonConfig _cfg;
    private readonly HttpClient _ollama;
    private readonly JsonRepairService _jsonRepair;
    private readonly LoggingService _log;
    private readonly MultiModelRouter _router;
    private readonly ConfidenceEngine _confidence;
    public IntentClassifier(DragonConfig cfg, JsonRepairService jsonRepair, LoggingService log, MultiModelRouter router, ConfidenceEngine confidence)
    {
        _cfg = cfg; _jsonRepair = jsonRepair; _log = log; _router = router; _confidence = confidence;
        _ollama = new HttpClient { BaseAddress = new Uri(cfg.OllamaUrl), Timeout = TimeSpan.FromSeconds(15) };
    }
    public async Task<IntentResult> ClassifyAsync(string userMessage)
    {
        var prompt = $@"Sei il CLASSIFICATORE D'INTENTO di DRAGON, un agente che opera il PC come un vero utente (mouse, tastiera, vista in tempo reale) e coordina 5 IA. Capisci ESATTAMENTE cosa vuole l'utente e COME va eseguito.

MESSAGGIO UTENTE: {userMessage}

Categorie 'intent': chat (conversazione/domanda), info (ricerca/spiegazione), code (scrivere/correggere codice), file (creare/modificare file o documenti come PDF/Word/Excel), web (navigare/cercare/comprare online), desktop (operare app/finestre con mouse e tastiera), vision (capire cosa c'e' a schermo), game (giocare/agire in tempo reale), auto_task (compito complesso multi-step in autonomia), unclear (ambiguo).

Regole di decisione:
- needs_vision = true se serve GUARDARE lo schermo per agire (giocare, cliccare elementi, leggere la UI, comprare online, operare un'app).
- autonomy_level: 'none' per semplice chat/info; 'partial' se servono pochi passi guidati; 'full' se e' un compito da portare a termine DA SOLO operando il PC (es. 'gioca al posto mio', 'crea un PDF e salvalo', 'comprami le scarpe su Amazon').
- estimated_steps: stima realistica dei passi operativi (1 per chat, 5-15+ per compiti reali).
- suggested_skills: nomi brevi di abilita' utili (browser, search, pdf, screenshot, click) oppure ['auto_task'] se va gestito in autonomia.
- goal_summary: l'obiettivo concreto e AZIONABILE in una frase.

Rispondi SOLO in JSON:
{{
  ""intent"": ""categoria"",
  ""confidence"": 0.0,
  ""reasoning"": ""spiegazione breve"",
  ""goal_summary"": ""obiettivo azionabile"",
  ""suggested_skills"": [""skill1""],
  ""needs_vision"": false,
  ""estimated_steps"": 1,
  ""autonomy_level"": ""none|partial|full"",
  ""extracted_params"": {{}}
}}";
        try
        {
            var model = _router.SelectModel(ModelPurpose.Intent);
            var payload = new { model = model.ModelName, prompt, stream = false, format = "json" };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            res.EnsureSuccessStatusCode();
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("response").GetString() ?? "";
            var result = _jsonRepair.DeserializeWithRepair<IntentResult>(txt);
            if (result == null)
            {
                _log.Warn("[IntentClassifier] Deserializzazione nulla, uso fallback");
                result = new IntentResult { Intent = "auto_task", Confidence = 0.5, GoalSummary = userMessage };
            }
            var conf = _confidence.Evaluate(result.Confidence, "Intent classification");
            if (conf.Action == ConfidenceAction.Reject)
            {
                result.Intent = "unclear";
                result.Reasoning += " [Confidenza troppo bassa - richiesta chiarimento]";
            }
            else if (conf.Action == ConfidenceAction.Ask)
            {
                result.AutonomyLevel = "none";
            }
            return result;
        }
        catch (Exception ex)
        {
            _log.Error("[IntentClassifier] Classify fallito", ex);
            return new IntentResult { Intent = "auto_task", Confidence = 0.3, GoalSummary = userMessage, Reasoning = $"Fallback per errore: {ex.Message}" };
        }
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    private async Task<IntentResult> AIClassifyAsync(string message)
    {
        var prompt = $"""
            Sei DRAGON IntentClassifier. Classifica questa richiesta utente.
            RICHIESTA: {message}
            
            Rispondi SOLO con JSON:
            {{
              "intent": "chat|code|file_op|shell_op|browser|auto_task|multi_step|query|analysis|creative|casual",
              "confidence": 0.85,
              "reasoning": "breve motivazione",
              "goal_summary": "obiettivo in una riga",
              "autonomy_level": "none|partial|full",
              "estimated_steps": 1,
              "risk_level": "Low|Medium|High",
              "required_capabilities": [],
              "suggested_skills": [],
              "domain": "general|coding|file|system|web|analysis|creative",
              "sentiment": "neutral|positive|negative|urgent|confused",
              "urgency": 0.5,
              "is_ambiguous": false,
              "clarifying_questions": [],
              "language": "it|en|fr|de",
              "extracted_entities": {{}}
            }}
            """;

        try
        {
            var model = _router.SelectModel(ModelPurpose.Intent);
            var payload = new
            {
                model = model.ModelName,
                prompt,
                stream = false,
                format = "json",
                options = new { temperature = 0.1, num_predict = 512 }
            };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            res.EnsureSuccessStatusCode();

            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
                .RootElement.GetProperty("response").GetString() ?? "";

            var intent = _jsonRepair.DeserializeWithRepair<IntentResult>(txt);
            if (intent == null || string.IsNullOrEmpty(intent.Intent))
                return GetDefaultIntent(message);

            intent.GoalSummary = string.IsNullOrEmpty(intent.GoalSummary) ? message : intent.GoalSummary;
            return intent;
        }
        catch (Exception ex)
        {
            _log.Warn($"[IntentClassifier] AI classify fallito: {ex.Message}");
            return GetDefaultIntent(message);
        }
    }

    private void CacheResult(string key, IntentResult result)
    {
        lock (_cacheLock)
        {
            if (_cache.Count > 500) _cache.Clear();
            _cache[key] = (result, DateTime.Now);
        }
    }

    private static string DetectDomain(string lower)
    {
        foreach (var kv in _domainPatterns)
            if (kv.Value.Any(w => lower.Contains(w)))
                return kv.Key;
        return "general";
    }

    private static string DetectLanguage(string text)
    {
        var italianMarkers = new[] { " il ", " la ", " lo ", " le ", " un ", " una ", " che ", " del " };
        var englishMarkers = new[] { " the ", " is ", " are ", " was ", " has ", " have " };
        var itCount = italianMarkers.Count(m => text.Contains(m));
        var enCount = englishMarkers.Count(m => text.Contains(m));
        return itCount >= enCount ? "it" : "en";
    }

    private IntentResult FastClassify(string message)
    {
        var lower = message.ToLower();
        var result = new IntentResult { Language = DetectLanguage(lower) };

        // Casual shortcut
        if (lower.Length < 20 && _domainPatterns["casual"].Any(w => lower.Contains(w)))
            return new IntentResult
            {
                Intent = "casual", AutonomyLevel = "none", Confidence = 0.92,
                EstimatedSteps = 1, Domain = "general",
                Sentiment = "positive", Language = result.Language,
                GoalSummary = message
            };

        // Auto-task detection
        var autoPattern = new Regex(_intentKeywords["auto_task"], RegexOptions.IgnoreCase);
        if (autoPattern.IsMatch(message))
            return new IntentResult
            {
                Intent = "auto_task", AutonomyLevel = "full", Confidence = 0.88,
                EstimatedSteps = 5, Domain = DetectDomain(lower),
                GoalSummary = message.Trim(), Language = result.Language
            };

        // Multi-step detection
        var multiPattern = new Regex(_intentKeywords["multi_step"], RegexOptions.IgnoreCase);
        if (multiPattern.IsMatch(message) && message.Length > 30)
            return new IntentResult
            {
                Intent = "multi_step", AutonomyLevel = "partial", Confidence = 0.80,
                EstimatedSteps = message.Split(',').Length + 1,
                Domain = DetectDomain(lower), GoalSummary = message,
                Language = result.Language
            };

        // Domain-specific shortcuts
        if (_domainPatterns["coding"].Any(w => lower.Contains(w)))
        {
            var skills = new List<string> { "code_gen" };
            if (lower.Contains("auto") || lower.Contains("script")) skills.Add("shell_op");
            return new IntentResult
            {
                Intent = "code", AutonomyLevel = "partial", Confidence = 0.78,
                Domain = "coding", SuggestedSkills = skills,
                EstimatedSteps = 2, GoalSummary = message, Language = result.Language
            };
        }

        result.Confidence = 0.4;
        return result; // Confidence bassa → richiede AI
    }

    private static IntentResult GetDefaultIntent(string message) => new()
    {
        Intent = "chat", AutonomyLevel = "none", Confidence = 0.5,
        Domain = "general", EstimatedSteps = 1, GoalSummary = message,
        Sentiment = "neutral"
    }
}
