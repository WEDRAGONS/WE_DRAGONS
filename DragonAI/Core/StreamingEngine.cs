// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Core;

/// <summary>
/// StreamingEngine v5 — Gestisce le risposte in streaming da Ollama.
/// Emette i token in tempo reale per l'UI.
/// </summary>
public class StreamingEngine
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly MultiModelRouter _router;
    private int _activeStreams;

    public StreamingEngine(DragonConfig cfg, LoggingService log, MultiModelRouter router)
    {
        _cfg = cfg; _log = log; _router = router;
    }

    public async IAsyncEnumerable<string> StreamAsync(
        string prompt, ModelPurpose purpose = ModelPurpose.Default,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        Interlocked.Increment(ref _activeStreams);
        var model = _router.SelectModel(purpose);
        var sw = System.Diagnostics.Stopwatch.StartNew();

        using var http = new System.Net.Http.HttpClient
        {
            BaseAddress = new Uri(_cfg.OllamaUrl),
            Timeout = model.Timeout
        };

        try
        {
            var payload = new
            {
                model = model.ModelName,
                prompt,
                stream = true,
                options = new { temperature = model.Temperature, num_predict = model.MaxTokens }
            };

            var json = System.Text.Json.JsonSerializer.Serialize(payload);
            var content = new System.Net.Http.StringContent(json, System.Text.Encoding.UTF8, "application/json");

            using var response = await http.PostAsync("/api/generate", content, ct);
            response.EnsureSuccessStatusCode();

            using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var reader = new System.IO.StreamReader(stream);

            while (!reader.EndOfStream && !ct.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(ct);
                if (string.IsNullOrEmpty(line)) continue;

                System.Text.Json.JsonElement doc;
                try { doc = System.Text.Json.JsonDocument.Parse(line).RootElement; }
                catch { continue; }

                var token = doc.GetProperty("response").GetString();
                if (!string.IsNullOrEmpty(token)) yield return token;

                if (doc.TryGetProperty("done", out var done) && done.GetBoolean()) break;
            }
        }
        finally
        {
            Interlocked.Decrement(ref _activeStreams);
            sw.Stop();
            _log.Debug($"[Streaming] Completato in {sw.ElapsedMilliseconds}ms");
        }
    }

    public async Task<string> StreamToStringAsync(string prompt,
        ModelPurpose purpose = ModelPurpose.Default,
        Action<string>? onToken = null,
        CancellationToken ct = default)
    {
        var sb = new System.Text.StringBuilder();
        await foreach (var token in StreamAsync(prompt, purpose, ct))
        {
            sb.Append(token);
            onToken?.Invoke(token);
        }
        return sb.ToString();
    }

    public int ActiveStreams => _activeStreams;
}
