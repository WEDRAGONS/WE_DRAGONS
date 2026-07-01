namespace DragonAI.Brain.Metacognition;
public class HallucinationDetector
{
    private readonly FileEditor _file;
    private readonly AdvancedShell _shell;
    private readonly LoggingService _log;
    public HallucinationDetector(FileEditor file, AdvancedShell shell, LoggingService log)
    {
        _file = file; _shell = shell; _log = log;
    }


    public async Task<bool> VerifyFileWriteAsync(string path, string? expectedContent = null)
    {
        if (!File.Exists(path))
        {
            _log.Error($"[Hallucination] File non esiste dopo write: {path}");
            return false;
        }
        if (expectedContent != null)
        {
            var actual = await _file.ReadAsync(path);
            if (!actual.Contains(expectedContent) && expectedContent.Length > 20)
            {
                _log.Warn($"[Hallucination] Contenuto file non corrisponde all'atteso (parziale) per {path}");
                return false;
            }
        }
        _log.Info($"[Hallucination] File write verificato: {path}");
        return true;
    }


    public async Task<bool> VerifyFileDeleteAsync(string path)
    {
        if (File.Exists(path) || Directory.Exists(path))
        {
            _log.Error($"[Hallucination] File/cartella ancora presente dopo delete: {path}");
            return false;
        }
        return true;
    }


    public async Task<bool> VerifyProcessRunningAsync(string processName)
    {
        var r = await _shell.ExecutePowerShellAsync($"Get-Process -Name '{processName}' -ErrorAction SilentlyContinue");
        if (!r.Success || string.IsNullOrWhiteSpace(r.Output))
        {
            _log.Warn($"[Hallucination] Processo {processName} non trovato in esecuzione");
            return false;
        }
        return true;
    }


    public bool VerifyOutputCoherence(string expected, string actual, double threshold = 0.3)
    {
        if (string.IsNullOrWhiteSpace(expected)) return true;
        // Semplice verifica: l'output contiene almeno parte dell'atteso?
        var expWords = expected.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w.ToLower()).ToHashSet();
        var actWords = actual.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w.ToLower()).ToHashSet();
        if (!expWords.Any()) return true;
        var overlap = expWords.Intersect(actWords).Count() / (double)expWords.Count;
        if (overlap < threshold)
        {
            _log.Warn($"[Hallucination] Output coerenza bassa: {overlap:P} (atteso vs ottenuto)");
            return false;
        }
        return true;
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    private void AddToAuditLog(string query, string response, VerificationResult result)
    {
        lock (_auditLock)
        {
            _auditLog.Add(new HallucinationRecord
            {
                Query = query[..Math.Min(100, query.Length)],
                ResponseSnippet = response[..Math.Min(100, response.Length)],
                IsHallucination = !result.IsVerified,
                RiskScore = result.HallucinationRisk,
                Timestamp = DateTime.Now
            });
            if (_auditLog.Count > 500) _auditLog.RemoveAt(0);
        }
    }

    private void AddToCache(string key, VerificationResult result)
    {
        lock (_cacheLock)
        {
            if (_verifyCache.Count >= CacheMaxEntries)
            {
                var oldest = _verifyCache.MinBy(kv => kv.Value.At).Key;
                _verifyCache.Remove(oldest);
            }
            _verifyCache[key] = (result, DateTime.Now);
        }
    }

    private static double CalculateFinalScore(VerificationResult result)
    {
        var passedChecks = result.Checks.Values.Count(v => v);
        var totalChecks = Math.Max(1, result.Checks.Count);
        var checkRatio = (double)passedChecks / totalChecks;

        var failurePenalty = result.Failures.Count * 0.15;
        var warningPenalty = result.Warnings.Count * 0.04;
        var riskPenalty = result.HallucinationRisk * 0.3;

        var score = checkRatio - failurePenalty - warningPenalty - riskPenalty;
        return Math.Clamp(score, 0.0, 1.0);
    }

    private static bool ContainsFactualClaims(string text)
    {
        return Regex.IsMatch(text, @"\d{4}|\d+%|€\d|\$\d|km\b|kg\b", RegexOptions.IgnoreCase)
            || Regex.IsMatch(text, @"\b(è stato|fu fondato|nacque|morì|inventò)\b", RegexOptions.IgnoreCase);
    }

    private static int CountItalianMarkers(string text)
    {
        var italianWords = new[] { "che", "con", "del", "della", "è", "sono", "per",
            "non", "una", "questo", "quello", "come", "anche", "più", "così" };
        var lower = text.ToLower();
        return italianWords.Count(w => lower.Contains($" {w} ") || lower.StartsWith(w + " "));
    }

    private static List<string> ExtractFactualClaims(string text)
    {
        var sentences = text.Split(new[] { ". ", ".\n" }, StringSplitOptions.RemoveEmptyEntries);
        return sentences
            .Where(s => ContainsFactualClaims(s) && s.Length > 20)
            .Take(5)
            .Select(s => s.Trim())
            .ToList();
    }

    private static HashSet<string> ExtractKeyTopics(string text)
    {
        var domainWords = new Dictionary<string, string[]>
        {
            ["tech"] = new[] { "software", "codice", "funzione", "sistema", "computer" },
            ["math"] = new[] { "calcolo", "numero", "formula", "equazione" },
            ["bio"] = new[] { "cellula", "organismo", "gene", "proteina" },
            ["history"] = new[] { "storia", "storico", "secolo", "guerra", "periodo" }
        };

        var lower = text.ToLower();
        return domainWords
            .Where(d => d.Value.Any(w => lower.Contains(w)))
            .Select(d => d.Key)
            .ToHashSet();
    }

    private static string GenerateSuggestion(VerificationResult result)
    {
        if (result.Failures.Any(f => f.Contains("L1")))
            return "Risposta con pattern linguistici sospetti — riformulare in modo più preciso";
        if (result.Failures.Any(f => f.Contains("L2")))
            return "Inconsistenza logica interna — verificare ragionamento";
        if (result.Failures.Any(f => f.Contains("L3")))
            return "Risposta non pertinente alla query — riformulare il prompt";
        if (result.Failures.Any(f => f.Contains("L4")))
            return "Claim fattuale non verificato — usare fonti esterne";
        if (result.Failures.Any(f => f.Contains("L5")))
            return "Contraddizione con memoria storica — verificare coerenza";
        return "Verifica manuale consigliata";
    }

    private VerificationResult? GetFromCache(string key)
    {
        lock (_cacheLock)
        {
            if (_verifyCache.TryGetValue(key, out var entry) &&
                (DateTime.Now - entry.At).TotalSeconds < CacheTtlSeconds)
                return entry.Result;
        }
        return null;
    }

    public HallucinationStats GetStats() => new()
    {
        TotalChecks = _totalChecks,
        HallucinationsFound = _hallucinationsFound,
        FalsePositives = _falsePositives,
        DetectionRate = _totalChecks > 0 ? (double)_hallucinationsFound / _totalChecks : 0,
        RecentRecords = _auditLog.TakeLast(20).ToList()
    }

    public void MarkFalsePositive(string responseSnippet)
    {
        Interlocked.Increment(ref _falsePositives);
        lock (_auditLock)
        {
            var record = _auditLog.FirstOrDefault(r =>
                responseSnippet.Contains(r.ResponseSnippet, StringComparison.OrdinalIgnoreCase));
            if (record != null) record.IsFalsePositive = true;
        }
    }

    private LayerResult RunLayer1_Heuristics(string response, string query)
    {
        var issues = new List<string>();
        double risk = 0;

        // Risposta troppo corta per query complessa
        if (query.Length > 100 && response.Length < 30)
        {
            issues.Add("Risposta sospettosamente breve per query complessa");
            risk = Math.Max(risk, 0.6);
        }

        // Troppo hedging (segnale di incertezza)
        var hedgeMatches = _patternHedging.Matches(response).Count;
        if (hedgeMatches > 5)
        {
            issues.Add($"Alto livello di incertezza linguistica ({hedgeMatches} marker)");
            risk = Math.Max(risk, 0.4 + hedgeMatches * 0.03);
        }

        // Falsa confidenza con claim potenzialmente sbagliati
        var confMatches = _patternFalseConfidence.Matches(response).Count;
        if (confMatches > 3)
        {
            issues.Add($"Falsa confidenza su possibili claim non verificati");
            risk = Math.Max(risk, 0.35);
        }

        // Contraddizioni interne
        var contradictions = _patternSelfContradiction.Matches(response).Count;
        if (contradictions > 0)
        {
            issues.Add($"Possibile contraddizione interna rilevata ({contradictions})");
            risk = Math.Max(risk, 0.55 + contradictions * 0.1);
        }

        // Numeri eccessivi (potenzialmente inventati)
        var numMatches = _patternFakeNumbers.Matches(response).Count;
        if (numMatches > 8)
        {
            issues.Add($"Numero elevato di claim quantitativi ({numMatches}) — verificare");
            risk = Math.Max(risk, 0.4);
        }

        // Risposta identica alla query (eco-loop)
        var similarity = CosineSimilarity.TextSimilarity(query, response);
        if (similarity > 0.85)
        {
            issues.Add("Risposta troppo simile alla query — possibile eco");
            risk = Math.Max(risk, 0.7);
        }

        // Risposta contiene placeholder non sostituiti
        var placeholders = Regex.Matches(response, @"\[.{1,30}\]|\{.{1,30}\}").Count;
        if (placeholders > 2)
        {
            issues.Add($"Possibili placeholder non sostituiti: {placeholders}");
            risk = Math.Max(risk, 0.5);
        }

        // Caratteri ripetuti anomali (segnale di degenerazione modello)
        if (Regex.IsMatch(response, @"(.)\1{10,}"))
        {
            issues.Add("Caratteri ripetuti anomali — possibile degenerazione modello");
            risk = Math.Max(risk, 0.8);
        }

        return new LayerResult
        {
            Layer = 1,
            Passed = risk < 0.5 && !issues.Any(i => i.Contains("degenerazione") || i.Contains("contraddizione")),
            Risk = Math.Min(1.0, risk),
            Issues = issues
        };
    }

    private async Task<LayerResult> RunLayer2_LogicConsistencyAsync(string response)
    {
        if (response.Length < 100) return LayerResult.Pass(2);

        try
        {
            var prompt = $"""
                Analizza questa risposta per inconsistenze logiche interne.
                RISPOSTA: {response[..Math.Min(800, response.Length)]}
                
                Rispondi SOLO con JSON:
                {{
                  "is_consistent": true,
                  "inconsistencies": [],
                  "risk_score": 0.1
                }}
                """;

            var model = _router.SelectModel(ModelPurpose.Verification);
            var payload = new
            {
                model = model.ModelName,
                prompt,
                stream = false,
                format = "json",
                options = new { temperature = 0.0, num_predict = 256 }
            };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
                .RootElement.GetProperty("response").GetString() ?? "";

            var doc = JsonDocument.Parse(txt).RootElement;
            var isConsistent = doc.GetProperty("is_consistent").GetBoolean();
            var risk = doc.GetProperty("risk_score").GetDouble();
            var issues = doc.GetProperty("inconsistencies").EnumerateArray()
                .Select(e => e.GetString() ?? "")
                .Where(s => !string.IsNullOrEmpty(s))
                .ToList();

            return new LayerResult
            {
                Layer = 2,
                Passed = isConsistent && risk < 0.5,
                Risk = risk,
                Issues = issues
            };
        }
        catch (Exception ex)
        {
            _log.Debug($"[Hallucination] Layer2 skip: {ex.Message}");
            return LayerResult.Pass(2);
        }
    }

    private LayerResult RunLayer3_Relevance(string response, string query)
    {
        var issues = new List<string>();
        double risk = 0;

        // Keyword overlap
        var qWords = query.ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 3).ToHashSet();
        var rWords = response.ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 3).ToHashSet();

        if (qWords.Count > 5)
        {
            var overlap = qWords.Intersect(rWords).Count();
            var overlapRate = (double)overlap / qWords.Count;

            if (overlapRate < 0.08 && query.Length > 30)
            {
                issues.Add($"Bassa sovrapposizione keyword query-risposta ({overlapRate:P0})");
                risk = Math.Max(risk, 0.5 + (0.08 - overlapRate) * 3);
            }
        }

        // Risposta in lingua sbagliata (query in italiano, risposta in inglese)
        var queryItalian = CountItalianMarkers(query);
        var responseItalian = CountItalianMarkers(response);
        if (queryItalian > 3 && responseItalian == 0 && response.Length > 100)
        {
            issues.Add("Risposta in lingua diversa dalla query");
            risk = Math.Max(risk, 0.4);
        }

        // Topic shift drastico
        var queryTopics = ExtractKeyTopics(query);
        var responseTopics = ExtractKeyTopics(response);
        if (queryTopics.Any() && !queryTopics.Intersect(responseTopics).Any())
        {
            issues.Add("Cambio di argomento non giustificato");
            risk = Math.Max(risk, 0.45);
        }

        return new LayerResult
        {
            Layer = 3,
            Passed = risk < 0.45 && !issues.Any(),
            Risk = Math.Min(1.0, risk),
            Issues = issues
        };
    }

    private async Task<LayerResult> RunLayer4_FactualCheckAsync(
        string response, string query, string? context)
    {
        try
        {
            var factualClaims = ExtractFactualClaims(response).Take(5).ToList();
            if (!factualClaims.Any()) return LayerResult.Pass(4);

            var claimsList = string.Join("\n- ", factualClaims);
            var ctxSnippet = context != null
                ? $"CONTESTO DISPONIBILE:\n{context[..Math.Min(300, context.Length)]}\n" : "";

            var prompt = $"""
                Sei un fact-checker. Verifica questi claim estratti da una risposta AI.
                QUERY ORIGINALE: {query[..Math.Min(200, query.Length)]}
                {ctxSnippet}
                CLAIM DA VERIFICARE:
                - {claimsList}
                
                Per ogni claim indica se è plausibile, non verificabile, o falso.
                Rispondi SOLO con JSON:
                {{
                  "overall_plausibility": "high|medium|low",
                  "risk_score": 0.1,
                  "issues": ["problema 1 se esiste"],
                  "verified": true
                }}
                """;

            var model = _router.SelectModel(ModelPurpose.Verification);
            var payload = new
            {
                model = model.ModelName,
                prompt,
                stream = false,
                format = "json",
                options = new { temperature = 0.0, num_predict = 512 }
            };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
                .RootElement.GetProperty("response").GetString() ?? "";

            var doc = JsonDocument.Parse(txt).RootElement;
            var verified = doc.GetProperty("verified").GetBoolean();
            var risk = doc.GetProperty("risk_score").GetDouble();
            var issues = doc.GetProperty("issues").EnumerateArray()
                .Select(e => e.GetString() ?? "").Where(s => !string.IsNullOrEmpty(s)).ToList();

            return new LayerResult
            {
                Layer = 4,
                Passed = verified && risk < 0.5,
                Risk = risk,
                Issues = issues
            };
        }
        catch (Exception ex)
        {
            _log.Debug($"[Hallucination] Layer4 skip: {ex.Message}");
            return LayerResult.Pass(4);
        }
    }

    private async Task<LayerResult> RunLayer5_MemoryConsistencyAsync(
        string response, string query)
    {
        if (_memory == null) return LayerResult.Pass(5);

        try
        {
            var relevantMemories = await _memory.SearchAsync(query, 5);
            if (!relevantMemories.Any()) return LayerResult.Pass(5);

            var memoryContext = string.Join("\n",
                relevantMemories.Select(m => m.Content[..Math.Min(100, m.Content.Length)]));

            // Check se risposta contraddice memorie storiche
            var prompt = $"""
                Controlla se questa risposta AI contraddice informazioni storiche.
                RISPOSTA: {response[..Math.Min(400, response.Length)]}
                MEMORIA STORICA:
                {memoryContext}
                
                Rispondi SOLO con JSON:
                {{
                  "contradicts_history": false,
                  "contradiction_details": [],
                  "risk_score": 0.05
                }}
                """;

            var model = _router.SelectModel(ModelPurpose.Verification);
            var payload = new
            {
                model = model.ModelName,
                prompt,
                stream = false,
                format = "json",
                options = new { temperature = 0.0, num_predict = 256 }
            };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
                .RootElement.GetProperty("response").GetString() ?? "";

            var doc = JsonDocument.Parse(txt).RootElement;
            var contradicts = doc.GetProperty("contradicts_history").GetBoolean();
            var risk = doc.GetProperty("risk_score").GetDouble();
            var details = doc.GetProperty("contradiction_details").EnumerateArray()
                .Select(e => e.GetString() ?? "").Where(s => !string.IsNullOrEmpty(s)).ToList();

            return new LayerResult
            {
                Layer = 5,
                Passed = !contradicts,
                Risk = risk,
                Issues = details
            };
        }
        catch (Exception ex)
        {
            _log.Debug($"[Hallucination] Layer5 skip: {ex.Message}");
            return LayerResult.Pass(5);
        }
    }

    public async Task<VerificationResult> VerifyActionAsync(InternalPlan plan, string result)
    {
        if (!_cfg.EnableHallucinationDetection)
            return new VerificationResult { IsVerified = true, ConfidenceScore = 1.0, Method = "disabled" };

        Interlocked.Increment(ref _totalChecks);
        var vr = new VerificationResult
        {
            ExpectedOutput = plan.ExpectedOutput ?? plan.Action,
            ActualOutput = result,
            Method = "action_verify"
        };

        // Check 1: output non vuoto/errore
        if (string.IsNullOrWhiteSpace(result))
        {
            vr.Failures.Add("Output vuoto");
            vr.IsVerified = false;
            vr.ConfidenceScore = 0.0;
            return vr;
        }

        // Check 2: shell/code — verifica exit code
        if (plan.Capability is "shell" or "powershell" or "code")
        {
            var hasError = result.StartsWith("❌") ||
                result.Contains("Error:", StringComparison.OrdinalIgnoreCase) ||
                result.Contains("Exception:", StringComparison.OrdinalIgnoreCase) ||
                result.Contains("exit code") && !result.Contains("exit code 0");

            vr.Checks["execution_success"] = !hasError;
            if (hasError) vr.Failures.Add("Esecuzione fallita con errore");
        }

        // Check 3: file operations — verifica file esiste
        if (plan.Capability == "file_write")
        {
            var pathMatch = Regex.Match(plan.Input, @"^(.+?)\|\|\|");
            if (pathMatch.Success)
            {
                var path = pathMatch.Groups[1].Value.Trim();
                var fileExists = File.Exists(path);
                vr.Checks["file_created"] = fileExists;
                if (!fileExists) vr.Failures.Add($"File non trovato dopo scrittura: {path}");
            }
        }

        // Check 4: risultato corrisponde all'atteso
        if (!string.IsNullOrEmpty(plan.ExpectedOutput))
        {
            var similarity = CosineSimilarity.TextSimilarity(plan.ExpectedOutput, result);
            vr.Checks["output_matches_expected"] = similarity > 0.15;
            if (similarity <= 0.15)
                vr.Warnings.Add($"Output poco simile all'atteso (sim:{similarity:F2})");
        }

        // Check 5: nessun comando distruttivo non autorizzato
        if (plan.RiskLevel < PlanRiskLevel.High)
        {
            var hasDestructive = _patternHallucinatedCmd.IsMatch(result);
            vr.Checks["no_destructive_cmd"] = !hasDestructive;
            if (hasDestructive) vr.Failures.Add("Comando distruttivo rilevato nell'output");
        }

        vr.ConfidenceScore = CalculateFinalScore(vr);
        vr.IsVerified = vr.ConfidenceScore >= _cfg.ConfidenceExecuteThreshold
            && !vr.Failures.Any();
        vr.HallucinationRisk = 1.0 - vr.ConfidenceScore;

        if (!vr.IsVerified) Interlocked.Increment(ref _hallucinationsFound);
        return vr;
    }

    public async Task<VerificationResult> VerifyResponseAsync(
        string response, string query, string? context = null)
    {
        if (!_cfg.EnableHallucinationDetection)
            return new VerificationResult { IsVerified = true, ConfidenceScore = 1.0, Method = "disabled" };

        if (string.IsNullOrWhiteSpace(response))
            return new VerificationResult { IsVerified = false, Failures = new() { "Risposta vuota" }, Method = "empty_check" };

        Interlocked.Increment(ref _totalChecks);
        var sw = System.Diagnostics.Stopwatch.StartNew();

        // Cache check
        var cacheKey = $"resp:{query[..Math.Min(50, query.Length)]}:{response[..Math.Min(80, response.Length)]}";
        var cached = GetFromCache(cacheKey);
        if (cached != null) return cached;

        var result = new VerificationResult
        {
            ExpectedOutput = query,
            ActualOutput = response,
            Method = "multi_layer"
        };

        // ── LAYER 1: Euristiche rapide (nessuna chiamata AI) ────────────────
        var layer1 = RunLayer1_Heuristics(response, query);
        result.Checks["L1_heuristics"] = layer1.Passed;
        if (!layer1.Passed)
        {
            result.HallucinationRisk = Math.Max(result.HallucinationRisk, layer1.Risk);
            result.Warnings.AddRange(layer1.Issues.Select(i => $"L1: {i}"));
        }

        // ── LAYER 2: Consistenza logica interna ─────────────────────────────
        var layer2 = await RunLayer2_LogicConsistencyAsync(response);
        result.Checks["L2_logic"] = layer2.Passed;
        if (!layer2.Passed)
        {
            result.HallucinationRisk = Math.Max(result.HallucinationRisk, layer2.Risk);
            result.Failures.AddRange(layer2.Issues.Select(i => $"L2: {i}"));
        }

        // ── LAYER 3: Pertinenza risposta alla query ──────────────────────────
        var layer3 = RunLayer3_Relevance(response, query);
        result.Checks["L3_relevance"] = layer3.Passed;
        if (!layer3.Passed)
        {
            result.HallucinationRisk = Math.Max(result.HallucinationRisk, layer3.Risk);
            result.Failures.AddRange(layer3.Issues.Select(i => $"L3: {i}"));
        }

        // ── LAYER 4: Verifica fattuale se necessario (API call) ─────────────
        bool skipLayer4 = result.HallucinationRisk > 0.85 || response.Length < 50;
        if (!skipLayer4 && ContainsFactualClaims(response))
        {
            var layer4 = await RunLayer4_FactualCheckAsync(response, query, context);
            result.Checks["L4_factual"] = layer4.Passed;
            if (!layer4.Passed)
            {
                result.HallucinationRisk = Math.Max(result.HallucinationRisk, layer4.Risk);
                result.Failures.AddRange(layer4.Issues.Select(i => $"L4: {i}"));
            }
        }

        // ── LAYER 5: Cross-check con memoria (se disponibile) ───────────────
        if (_memory != null && response.Length > 100)
        {
            var layer5 = await RunLayer5_MemoryConsistencyAsync(response, query);
            result.Checks["L5_memory"] = layer5.Passed;
            if (!layer5.Passed)
            {
                result.HallucinationRisk = Math.Max(result.HallucinationRisk, layer5.Risk);
                result.Warnings.AddRange(layer5.Issues.Select(i => $"L5: {i}"));
            }
        }

        // ── Calcola score finale ─────────────────────────────────────────────
        result.ConfidenceScore = CalculateFinalScore(result);
        result.IsVerified = result.ConfidenceScore >= _cfg.ConfidenceExecuteThreshold
            && result.Failures.Count == 0;
        result.HallucinationRisk = 1.0 - result.ConfidenceScore;

        if (!result.IsVerified)
        {
            result.Suggestion = GenerateSuggestion(result);
            Interlocked.Increment(ref _hallucinationsFound);
            _log.Warn($"[Hallucination] Rilevato! Risk={result.HallucinationRisk:F2} Failures={result.Failures.Count}");
        }

        // Audit log
        AddToAuditLog(query, response, result);
        AddToCache(cacheKey, result);

        sw.Stop();
        _tel?.Record("hallucination.check", sw.Elapsed, result.IsVerified);
        return result;
    }
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class HallucinationRecord
{
    public string Query { get; set; } = "";
    public string ResponseSnippet { get; set; } = "";
    public bool IsHallucination { get; set; }
    public bool IsFalsePositive { get; set; }
    public double RiskScore { get; set; }
    public DateTime Timestamp { get; set; }
}

public class HallucinationStats
{
    public int TotalChecks { get; init; }
    public int HallucinationsFound { get; init; }
    public int FalsePositives { get; init; }
    public double DetectionRate { get; init; }
    public List<HallucinationRecord> RecentRecords { get; init; } = new();
    public int NetHallucinations => HallucinationsFound - FalsePositives;
}

public class LayerResult
{
    public int Layer { get; set; }
    public bool Passed { get; set; }
    public double Risk { get; set; }
    public List<string> Issues { get; set; } = new();
    public static LayerResult Pass(int layer) =>
        new() { Layer = layer, Passed = true, Risk = 0.0, Issues = new() };
}
