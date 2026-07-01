namespace DragonAI.Brain;
public class ParallelAIEngine
{
    private readonly DragonConfig _cfg;
    private readonly HttpClient _http;
    private readonly TelemetryService _tel;
    private readonly RetryService _retry;
    private readonly TimeoutManager _timeouts;
    private readonly LoggingService _log;
    public ParallelAIEngine(DragonConfig cfg, TelemetryService tel, RetryService retry, TimeoutManager timeouts, LoggingService log)
    {
        _cfg = cfg; _tel = tel; _retry = retry; _timeouts = timeouts; _log = log;
        _http = new HttpClient { Timeout = TimeSpan.FromMilliseconds(cfg.ParallelTimeoutMs) };
    }


    public async Task<List<AIResponse>> QueryAllAsync(string prompt)
    {
        if (!_cfg.EnableParallelEngine) return new();
        var apis = new List<Func<CancellationToken, Task<AIResponse>>>
        {
            ct => CallOpenAI(prompt, ct),
            ct => CallClaude(prompt, ct),
            ct => CallDeepSeek(prompt, ct),
            ct => CallGrok(prompt, ct),
            ct => CallGemini(prompt, ct)
        };
        var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(_cfg.ParallelTimeoutMs));
        var tasks = apis.Select(api => Task.Run(() => _retry.RetryAsync(() => api(cts.Token), maxAttempts: _cfg.ParallelRetryAttempts, operationName: "Parallel API"), cts.Token)).ToList();
        var results = new List<AIResponse>();
        foreach (var t in tasks)
        {
            try { var r = await t; if (r.Success) results.Add(r); }
            catch (Exception ex) { _log.Warn($"[ParallelAI] API fallita: {ex.Message}"); }
        }
        return results;
    }


    private async Task<AIResponse> CallOpenAI(string p, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_cfg.OpenAIKey)) return new("OpenAI", "[Key mancante]", 0, TimeSpan.Zero, 0, 0, false);
        var sw = Stopwatch.StartNew();
        try
        {
            var req = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/chat/completions");
            req.Headers.Add("Authorization", $"Bearer {_cfg.OpenAIKey}");
            req.Content = JsonContent.Create(new { model = _cfg.OpenAIModel, messages = new[] { new { role = "user", content = p } }, max_tokens = 1024 });
            var res = await _http.SendAsync(req, ct); res.EnsureSuccessStatusCode();
            var j = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
            var txt = j.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()!;
            var tk = j.RootElement.GetProperty("usage").GetProperty("total_tokens").GetInt32();
            sw.Stop();
            var cost = tk * _cfg.ApiWeights.GetValueOrDefault("OpenAI", 0.00001);
            _tel.RecordApiCall("OpenAI", true, sw.ElapsedMilliseconds, tk, cost);
            return new AIResponse("OpenAI", txt, 0.88, sw.Elapsed, cost, tk);
        }
        catch (Exception ex)
        {
            sw.Stop(); _tel.RecordApiCall("OpenAI", false, sw.ElapsedMilliseconds, 0, 0);
            return new AIResponse("OpenAI", $"[Errore: {ex.Message}]", 0, sw.Elapsed, 0, 0, false, ex.Message);
        }
    }


    private async Task<AIResponse> CallClaude(string p, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_cfg.ClaudeKey)) return new("Claude", "[Key mancante]", 0, TimeSpan.Zero, 0, 0, false);
        var sw = Stopwatch.StartNew();
        try
        {
            var req = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages");
            req.Headers.Add("x-api-key", _cfg.ClaudeKey);
            req.Headers.Add("anthropic-version", "2023-06-01");
            req.Content = JsonContent.Create(new { model = _cfg.ClaudeModel, max_tokens = 2048, messages = new[] { new { role = "user", content = p } } });
            var res = await _http.SendAsync(req, ct); res.EnsureSuccessStatusCode();
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct)).RootElement.GetProperty("content")[0].GetProperty("text").GetString()!;
            sw.Stop(); var tk = txt.Length / 4; var cost = tk * 0.00003;
            _tel.RecordApiCall("Claude", true, sw.ElapsedMilliseconds, tk, cost);
            return new AIResponse("Claude", txt, 0.92, sw.Elapsed, cost, tk);
        }
        catch (Exception ex)
        {
            sw.Stop(); _tel.RecordApiCall("Claude", false, sw.ElapsedMilliseconds, 0, 0);
            return new AIResponse("Claude", $"[Errore: {ex.Message}]", 0, sw.Elapsed, 0, 0, false, ex.Message);
        }
    }


    private async Task<AIResponse> CallDeepSeek(string p, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_cfg.DeepSeekKey)) return new("DeepSeek", "[Key mancante]", 0, TimeSpan.Zero, 0, 0, false);
        var sw = Stopwatch.StartNew();
        try
        {
            var req = new HttpRequestMessage(HttpMethod.Post, "https://api.deepseek.com/chat/completions");
            req.Headers.Add("Authorization", $"Bearer {_cfg.DeepSeekKey}");
            req.Content = JsonContent.Create(new { model = _cfg.DeepSeekModel, messages = new[] { new { role = "user", content = p } }, max_tokens = 2048 });
            var res = await _http.SendAsync(req, ct); res.EnsureSuccessStatusCode();
            var j = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
            var txt = j.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()!;
            var tk = j.RootElement.TryGetProperty("usage", out var u) ? u.GetProperty("total_tokens").GetInt32() : txt.Length / 4;
            sw.Stop();
            var cost = tk * _cfg.ApiWeights.GetValueOrDefault("DeepSeek", 0.0000014);
            _tel.RecordApiCall("DeepSeek", true, sw.ElapsedMilliseconds, tk, cost);
            return new AIResponse("DeepSeek", txt, 0.87, sw.Elapsed, cost, tk);
        }
        catch (Exception ex)
        {
            sw.Stop(); _tel.RecordApiCall("DeepSeek", false, sw.ElapsedMilliseconds, 0, 0);
            return new AIResponse("DeepSeek", $"[Errore: {ex.Message}]", 0, sw.Elapsed, 0, 0, false, ex.Message);
        }
    }
    private async Task<AIResponse> CallGrok(string p, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_cfg.GrokKey)) return new("Grok", "[Key mancante]", 0, TimeSpan.Zero, 0, 0, false);
        var sw = Stopwatch.StartNew();
        try
        {
            var req = new HttpRequestMessage(HttpMethod.Post, "https://api.x.ai/v1/chat/completions");
            req.Headers.Add("Authorization", $"Bearer {_cfg.GrokKey}");
            req.Content = JsonContent.Create(new { model = _cfg.GrokModel, messages = new[] { new { role = "user", content = p } }, max_tokens = 2048 });
            var res = await _http.SendAsync(req, ct); res.EnsureSuccessStatusCode();
            var j = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
            var txt = j.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()!;
            var tk = j.RootElement.TryGetProperty("usage", out var u) ? u.GetProperty("total_tokens").GetInt32() : txt.Length / 4;
            sw.Stop();
            var cost = tk * _cfg.ApiWeights.GetValueOrDefault("Grok", 0.00001);
            _tel.RecordApiCall("Grok", true, sw.ElapsedMilliseconds, tk, cost);
            return new AIResponse("Grok", txt, 0.88, sw.Elapsed, cost, tk);
        }
        catch (Exception ex)
        {
            sw.Stop(); _tel.RecordApiCall("Grok", false, sw.ElapsedMilliseconds, 0, 0);
            return new AIResponse("Grok", $"[Errore: {ex.Message}]", 0, sw.Elapsed, 0, 0, false, ex.Message);
        }
    }


    private async Task<AIResponse> CallGemini(string p, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_cfg.GeminiKey)) return new("Gemini", "[Key mancante]", 0, TimeSpan.Zero, 0, 0, false);
        var sw = Stopwatch.StartNew();
        try
        {
            var u = $"https://generativelanguage.googleapis.com/v1beta/models/{_cfg.GeminiModel}:generateContent?key={_cfg.GeminiKey}";
            var res = await _http.PostAsJsonAsync(u, new { contents = new[] { new { parts = new[] { new { text = p } } } } }, ct);
            res.EnsureSuccessStatusCode();
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct)).RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString()!;
            sw.Stop(); var tk = txt.Length / 4; var cost = tk * 0.00001;
            _tel.RecordApiCall("Gemini", true, sw.ElapsedMilliseconds, tk, cost);
            return new AIResponse("Gemini", txt, 0.90, sw.Elapsed, cost, tk);
        }
        catch (Exception ex)
        {
            sw.Stop(); _tel.RecordApiCall("Gemini", false, sw.ElapsedMilliseconds, 0, 0);
            return new AIResponse("Gemini", $"[Errore: {ex.Message}]", 0, sw.Elapsed, 0, 0, false, ex.Message);
        }
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    public async Task<string> AskAllAndSynthesizeAsync(
        string question, string context = "", int models = 2)
    {
        Interlocked.Increment(ref _parallelRuns);
        var purposes = new[] { ModelPurpose.Reasoning, ModelPurpose.Analysis, ModelPurpose.Creativity };
        var selectedPurposes = purposes.Take(Math.Min(models, purposes.Length)).ToArray();

        var tasks = selectedPurposes.Select(p => AskSingleAsync(p, question, context)).ToArray();
        var results = await Task.WhenAll(tasks);
        var validResults = results.Where(r => !string.IsNullOrWhiteSpace(r)).ToList();

        if (!validResults.Any()) return "Nessuna risposta disponibile";
        if (validResults.Count == 1) return validResults[0];

        return await SynthesizeAsync(question, validResults);
    }

    private async Task<string> AskSingleAsync(ModelPurpose purpose, string question, string context)
    {
        try
        {
            var model = _router.SelectModel(purpose);
            var prompt = string.IsNullOrEmpty(context)
                ? $"Sei DRAGON. Rispondi in italiano.\n\nDOMANDA: {question}\nRISPOSTA:"
                : $"Sei DRAGON. Rispondi in italiano.\n\nCONTESTO: {context[..Math.Min(300, context.Length)]}\nDOMANDA: {question}\nRISPOSTA:";

            var payload = new
            {
                model = model.ModelName,
                prompt,
                stream = false,
                options = new { temperature = model.Temperature, num_predict = 1024 }
            };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
                .RootElement.GetProperty("response").GetString()?.Trim() ?? "";
        }
        catch (Exception ex)
        {
            _log.Warn($"[ParallelAI] AskSingle {purpose} fallito: {ex.Message}");
            return "";
        }
    }

    private async Task<string> SynthesizeAsync(string question, List<string> responses)
    {
        var combined = string.Join("\n\n---\n\n",
            responses.Select((r, i) => $"RISPOSTA {i+1}:\n{r[..Math.Min(600, r.Length)]}"));

        var prompt = $"""
            Sei DRAGON. Hai ricevuto {responses.Count} risposte diverse alla stessa domanda.
            DOMANDA: {question}
            
            {combined}
            
            Sintetizza le migliori idee da tutte le risposte in una risposta unitaria,
            coerente e completa in italiano:
            SINTESI:
            """;

        var model = _router.SelectModel(ModelPurpose.Summary);
        var payload = new
        {
            model = model.ModelName,
            prompt,
            stream = false,
            options = new { temperature = 0.3, num_predict = 1500 }
        };

        try
        {
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
                .RootElement.GetProperty("response").GetString()?.Trim()
                ?? responses[0];
        }
        catch { return responses[0]; }
    }
}
