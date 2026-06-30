namespace DragonAI.Brain.Perception;
public class VisionEngine
{
    private readonly DragonConfig _cfg;
    private readonly HttpClient _ollama;
    private readonly TimeoutManager _timeouts;
    private readonly RetryService _retry;
    private readonly LoggingService _log;
    private readonly MultiModelRouter _router;
    private byte[] _lastScreenshot = Array.Empty<byte>();
    public VisionEngine(DragonConfig cfg, TimeoutManager timeouts, RetryService retry, LoggingService log, MultiModelRouter router)
    {
        _cfg = cfg; _timeouts = timeouts; _retry = retry; _log = log; _router = router;
        _ollama = new HttpClient { BaseAddress = new Uri(cfg.OllamaUrl), Timeout = TimeSpan.FromSeconds(45) };
    }
    public async Task<string> AnalyzeScreenAsync(byte[] imageBytes)
    {
        if (!_cfg.EnableVision) return "Vision disabilitata";
        var timeout = _timeouts.GetTimeout("vision");
        try
        {
            var model = _router.SelectModel(ModelPurpose.Vision);
            // Ollama vision API: base64 image in prompt
            var b64 = Convert.ToBase64String(imageBytes);
            var prompt = $"Descrivi dettagliatamente questa immagine in italiano. [img-1]";
            var payload = new
            {
                model = model.ModelName,
                prompt,
                images = new[] { b64 },
                stream = false
            };
            var result = await _retry.RetryAsync(async () =>
            {
                var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
                res.EnsureSuccessStatusCode();
                var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("response").GetString() ?? "";
                return txt;
            }, operationName: "Vision analyze");
            _timeouts.RecordDuration("vision", timeout, true);
            return result;
        }
        catch (Exception ex)
        {
            _timeouts.RecordDuration("vision", timeout, false);
            _log.Error("[VisionEngine] AnalyzeScreen fallito", ex);
            return $"Errore vision: {ex.Message}";
        }
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    public async Task<string> AnalyzeImageAsync(byte[] imageBytes, string question)
    {
        try
        {
            var base64 = Convert.ToBase64String(imageBytes);
            var model = _router.SelectModel(ModelPurpose.Vision);

            var payload = new
            {
                model = model.ModelName,
                prompt = $"Analizza questa immagine e rispondi in italiano a: {question}",
                images = new[] { base64 },
                stream = false,
                options = new { temperature = 0.2, num_predict = 1024 }
            };

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            res.EnsureSuccessStatusCode();
            sw.Stop();

            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
                .RootElement.GetProperty("response").GetString() ?? "";

            _tel?.Record("vision.analyze", sw.Elapsed, true);
            _log.Debug($"[Vision] Analisi completata in {sw.ElapsedMilliseconds}ms");
            return txt;
        }
        catch (Exception ex)
        {
            _log.Warn($"[Vision] AnalyzeImage fallito: {ex.Message}");
            return $"❌ Analisi visiva fallita: {ex.Message}";
        }
    }

    public async Task<byte[]?> CaptureScreenAsync()
    {
        try
        {
            // WPF screenshot via PrintScreen simulation
            var bitmap = CaptureScreen();
            if (bitmap == null) return null;

            using var ms = new System.IO.MemoryStream();
            bitmap.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg);
            _lastScreenshot = ms.ToArray();
            _lastCapture = DateTime.Now;

            _log.Debug($"[Vision] Screenshot: {_lastScreenshot.Length:N0} bytes");
            return _lastScreenshot;
        }
        catch (Exception ex)
        {
            _log.Warn($"[Vision] CaptureScreen fallito: {ex.Message}");
            return null;
        }
    }

    public async Task<string> DescribeScreenAsync()
    {
        var bytes = await CaptureScreenAsync();
        if (bytes == null) return "❌ Screenshot non disponibile";
        return await AnalyzeImageAsync(bytes,
            "Descrivi dettagliatamente cosa vedi nello schermo");
    }

    public async Task<string> FindElementAsync(string elementDescription)
    {
        var bytes = await CaptureScreenAsync();
        if (bytes == null) return "❌ Screenshot non disponibile";
        return await AnalyzeImageAsync(bytes,
            $"Trova '{elementDescription}' nello schermo e indicane la posizione approssimativa");
    }
}
