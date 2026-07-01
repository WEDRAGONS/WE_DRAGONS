// ════════════════════════════════════════════════════════════════════════════
using System.Windows.Automation;

namespace DragonAI.Brain.Perception;
/// <summary>
/// Tiene lo schermo "sotto osservazione" in continuo, sa dire cosa c'è a video,
/// e sa analizzare una regione specifica (es. l'arma su COD) cercando poi sul web.
/// Il ritaglio usa l'imaging WPF: nessuna dipendenza da System.Drawing.
/// </summary>
public class RealtimeVisionService
{
    private readonly VisionEngine _vision;
    private readonly ParallelAIEngine _ai;
    private readonly LoggingService _log;
    private readonly DragonConfig _cfg;
    private readonly HttpClient _http = new();
    private readonly FastVisionService _fast;

    private CancellationTokenSource? _loopCts;
    private volatile bool _running;
    private byte[]? _latestFrame;
    private readonly object _lock = new();

    public int IntervalMs { get; set; } = 33; // ~30 fps di cattura (1000/30)
    public bool IsRunning => _running;

    public RealtimeVisionService(VisionEngine vision, ParallelAIEngine ai, LoggingService log, DragonConfig cfg,
        OpenCvCaptureEngine? cv = null)
    {
        _vision = vision; _ai = ai; _log = log; _cfg = cfg;
        _fast = new FastVisionService(cfg, log, cv ?? new OpenCvCaptureEngine(cfg, log)); // vista veloce: OpenCV (movimento/preprocessing) + RF-DETR (riconoscimento)
    }

    public Task EnsureRunningAsync(CancellationToken ct = default)
    {
        if (!_running) StartContinuous();
        return Task.CompletedTask;
    }

    public void StartContinuous()
    {
        if (_running) return;
        _running = true;
        IntervalMs = Math.Max(5, 1000 / Math.Max(1, _cfg.VisionCaptureFps)); // fps -> intervallo
        _loopCts = new CancellationTokenSource();
        var ct = _loopCts.Token;
        _ = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var frame = await _vision.CaptureScreenAsync();
                    if (frame != null) lock (_lock) _latestFrame = frame;
                }
                catch (Exception ex) { _log.Error($"[Vision] cattura: {ex.Message}"); }
                try { await Task.Delay(IntervalMs, ct); } catch { }
            }
            _running = false;
        }, ct);
        _log.Info("[Vision] Streaming schermo avviato.");
    }

    public void Stop() { _loopCts?.Cancel(); _running = false; }

    private byte[]? Latest() { lock (_lock) return _latestFrame; }

    /// <summary>"Cosa ho davanti?" — descrive l'intero schermo attuale.</summary>
        public async Task<string> WhatAmILookingAtAsync(CancellationToken ct = default)
    {
        var frame = Latest() ?? await _vision.CaptureScreenAsync();
        if (frame == null) return "Non riesco a vedere lo schermo in questo momento.";
        var uiaCtx = await ReadUiaContextAsync(ct);
        // Comprensione OPERATIVA: non una descrizione generica, ma cosa c'e', dove, in che
        // stato e cosa si puo' fare ORA — cosi' il cervello agisce con precisione.
        var prompt =
            "Sei gli OCCHI di un agente che opera il PC come un utente. Descrivi lo schermo in modo OPERATIVO e conciso:\n" +
            "1) QUALE app/sito/schermata e' (titolo, contesto);\n" +
            "2) ELEMENTI chiave (pulsanti, campi, menu, icone, risultati) con posizione approssimativa (alto/centro/basso, sinistra/destra);\n" +
            "3) STATO attuale (selezioni, caricamenti, popup, errori);\n" +
            "4) AZIONI possibili ORA per avanzare;\n" +
            "5) TRASCRIVI il testo chiave a video (titoli, etichette, messaggi, valori).\n" +
            "Solo informazioni utili ad agire, in italiano.";
        var fullPrompt = string.IsNullOrWhiteSpace(uiaCtx) ? prompt
            : prompt + "\n\nDATI ESATTI DELL'INTERFACCIA (da Windows UI Automation, AFFIDABILI come verita' di base):\n" + uiaCtx;
        try { return await _vision.AnalyzeImageAsync(frame, fullPrompt); }
        catch
        {
            try { return await _vision.AnalyzeScreenAsync(frame); }
            catch { return string.IsNullOrWhiteSpace(uiaCtx) ? "Non riesco ad analizzare lo schermo." : "Lettura interfaccia:\n" + uiaCtx; }
        }
    }

    /// <summary>
    /// Ritaglia una regione, la analizza e cerca sul web le info ottenute.
    /// Es: screenshot del riquadro dell'arma su COD -> riconoscimento -> ricerca stats.
    /// </summary>
    public async Task<RegionAnalysis> AnalyzeRegionAndSearchWebAsync(
        int x, int y, int width, int height, string question, CancellationToken ct = default)
    {
        var full = Latest() ?? await _vision.CaptureScreenAsync();
        if (full == null) return new RegionAnalysis { Error = "Schermo non disponibile" };

        byte[] crop;
        try { crop = CropPng(full, x, y, width, height); }
        catch (Exception ex) { _log.Error($"[Vision] crop: {ex.Message}"); crop = full; }

        var analysis = await _vision.AnalyzeImageAsync(crop, question);
        var terms = await ExtractSearchTermsAsync(analysis);
        var web   = await WebSearchAsync(terms, ct);

        return new RegionAnalysis
        {
            Region        = $"{width}x{height}@{x},{y}",
            VisionAnalysis= analysis,
            SearchQuery   = terms,
            WebFindings   = web
        };
    }

    private async Task<string> ExtractSearchTermsAsync(string analysis)
    {
        var q = "Da questo riconoscimento visivo estrai SOLO 3-6 parole chiave per una ricerca web "
              + "(niente frasi, solo i termini):\n" + analysis;
        var t = await _ai.AskAllAndSynthesizeAsync(q, "", 1);
        return t.Replace("\n", " ").Trim();
    }

    // HOOK ricerca web — collega qui il TUO motore (Bing/Google/SerpAPI).
    // Default funzionante: DuckDuckGo Instant Answer (nessuna chiave richiesta).
    private async Task<string> WebSearchAsync(string query, CancellationToken ct)
    {
        try
        {
            var url = $"https://api.duckduckgo.com/?q={Uri.EscapeDataString(query)}&format=json&no_html=1";
            using var resp = await _http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode) return $"(ricerca non disponibile: {(int)resp.StatusCode})";
            var json = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var abs = root.TryGetProperty("AbstractText", out var a) ? a.GetString() : "";
            if (!string.IsNullOrWhiteSpace(abs)) return abs!;
            if (root.TryGetProperty("RelatedTopics", out var rt) && rt.ValueKind == JsonValueKind.Array)
            {
                var sb = new StringBuilder();
                foreach (var it in rt.EnumerateArray().Take(3))
                    if (it.TryGetProperty("Text", out var txt)) sb.AppendLine("• " + txt.GetString());
                if (sb.Length > 0) return sb.ToString().Trim();
            }
            return "Nessun risultato rilevante.";
        }
        catch (Exception ex) { return $"(errore ricerca: {ex.Message})"; }
    }

    // Ritaglio PNG con imaging WPF. NB: se chiamato da thread non-UI e dà errore di
    // threading, racchiudilo in Application.Current.Dispatcher.Invoke(...).
    // ─────────────────────────────────────────────────────────────
    //  PUNTO 4 — Visione AUTONOMA: decide da sola regione vs fullscreen,
    //  ESTRAE le info E fa la REVERSE IMAGE SEARCH dell'immagine, poi riporta tutto.
    // ─────────────────────────────────────────────────────────────
    public async Task<AutoVisionResult> AutoVisionAsync(string? hint = null, CancellationToken ct = default)
    {
        var result = new AutoVisionResult();
        await EnsureRunningAsync(ct);                 // visione in tempo reale attiva (pacchetto foto)
        var full = Latest() ?? await _vision.CaptureScreenAsync();
        if (full == null) { result.Error = "Schermo non disponibile"; return result; }

        // 1) Il cervello decide AUTONOMAMENTE: regione vs fullscreen + azione prioritaria
        var strategy = await DecideVisionStrategyAsync(full, hint, ct);
        result.CaptureMode = strategy.Capture;
        result.PrimaryAction = strategy.Action;
        result.Reason = strategy.Reason;

        // 2) Applica la cattura decisa
        byte[] target = full;
        if (strategy.Capture == "region" && strategy.W > 0 && strategy.H > 0)
        {
            try { target = CropPng(full, strategy.X, strategy.Y, strategy.W, strategy.H); result.Region = $"{strategy.W}x{strategy.H}@{strategy.X},{strategy.Y}"; }
            catch (Exception ex) { _log.Error($"[Vision] crop auto: {ex.Message}"); target = full; result.Region = "fullscreen (crop fallito)"; }
        }
        else result.Region = "fullscreen";

        // 3) ESTRAE info dall'immagine (sempre)
        result.Extracted = await _vision.AnalyzeImageAsync(target,
            hint ?? "Descrivi in dettaglio cosa si vede e trascrivi ogni testo presente.");

        // 4) REVERSE IMAGE SEARCH dell'immagine (sempre) — nuova capacita
        result.ReverseImage = await ReverseImageSearchAsync(target, ct);

        // 5) Ricerca web dei termini estratti (complementare)
        var terms = await ExtractSearchTermsAsync(result.Extracted);
        result.SearchQuery = terms;
        result.WebFindings = await WebSearchAsync(terms, ct);

        return result;
    }

    // Osserva lo schermo IN TEMPO REALE per N secondi e reagisce quando compare qualcosa.
    // Fa parte del pacchetto visione: usa lo stream continuo gia' attivo.
    public async Task<string> MonitorScreenAsync(string watchFor, int seconds = 8, CancellationToken ct = default)
    {
        await EnsureRunningAsync(ct);
        var sb = new StringBuilder($"Monitoraggio schermo in tempo reale ({seconds}s) — cerco: {watchFor}\n");
        var deadline = DateTime.Now.AddSeconds(Math.Clamp(seconds, 2, 60));
        string last = "";
        while (DateTime.Now < deadline && !ct.IsCancellationRequested)
        {
            var frame = Latest();
            if (frame != null)
            {
                var desc = await _vision.AnalyzeImageAsync(frame,
                    $"In una frase: cosa sta succedendo a schermo? Compare '{watchFor}'? Inizia con SI o NO.");
                if (desc != last) { sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] {desc}"); last = desc; }
                if (desc.TrimStart().StartsWith("SI", StringComparison.OrdinalIgnoreCase))
                {
                    sb.AppendLine($"-> Rilevato '{watchFor}'! Interrompo il monitoraggio.");
                    break;
                }
            }
            try { await Task.Delay(Math.Max(IntervalMs, 1000), ct); } catch { break; }
        }
        return sb.ToString().Trim();
    }

    // Decisione autonoma: il cervello (IA sintetizzate) sceglie cattura e azione.
    private async Task<VisionStrategy> DecideVisionStrategyAsync(byte[] full, string? hint, CancellationToken ct)
    {
        var strat = new VisionStrategy();
        try
        {
            var overview = await _vision.AnalyzeScreenAsync(full);
            var prompt =
                "Sei il modulo visione di DRAGON. In base a cosa c'e' a schermo e all'eventuale richiesta, " +
                "decidi se concentrarti su una REGIONE specifica o su tutto lo schermo, e se l'azione prioritaria " +
                "e' ESTRARRE informazioni o fare una RICERCA INVERSA dell'immagine.\n" +
                $"SCHERMO: {overview}\n" +
                $"RICHIESTA: {hint ?? "(nessuna, agisci in autonomia)"}\n" +
                "Rispondi SOLO con JSON: {\"capture\":\"region|fullscreen\",\"x\":0,\"y\":0,\"w\":0,\"h\":0,\"action\":\"extract|reverse_search\",\"reason\":\"...\"}";
            var json = ExtractJson(await _ai.AskAllAndSynthesizeAsync(prompt, "", 1));
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            strat.Capture = r.TryGetProperty("capture", out var c) ? (c.GetString() ?? "fullscreen") : "fullscreen";
            strat.Action  = r.TryGetProperty("action", out var a) ? (a.GetString() ?? "extract") : "extract";
            strat.Reason  = r.TryGetProperty("reason", out var rs) ? (rs.GetString() ?? "") : "";
            strat.X = r.TryGetProperty("x", out var x) ? x.GetInt32() : 0;
            strat.Y = r.TryGetProperty("y", out var y) ? y.GetInt32() : 0;
            strat.W = r.TryGetProperty("w", out var w) ? w.GetInt32() : 0;
            strat.H = r.TryGetProperty("h", out var h) ? h.GetInt32() : 0;
        }
        catch (Exception ex)
        {
            _log.Error($"[Vision] decisione autonoma fallita, uso fullscreen+extract: {ex.Message}");
            strat.Capture = "fullscreen"; strat.Action = "extract";
        }
        return strat;
    }

    // REVERSE IMAGE SEARCH — Google Vision WEB_DETECTION (accetta i byte in base64).
    public async Task<string> ReverseImageSearchAsync(byte[] image, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_cfg.GoogleVisionApiKey))
            return "(Ricerca immagine inversa non configurata: imposta la chiave Google Vision nelle impostazioni)";
        try
        {
            var b64 = Convert.ToBase64String(image);
            var body = new
            {
                requests = new[]
                {
                    new
                    {
                        image = new { content = b64 },
                        features = new[] { new { type = "WEB_DETECTION", maxResults = 10 } }
                    }
                }
            };
            var url = $"https://vision.googleapis.com/v1/images:annotate?key={_cfg.GoogleVisionApiKey}";
            using var resp = await _http.PostAsJsonAsync(url, body, ct);
            if (!resp.IsSuccessStatusCode) return $"(ricerca immagine non disponibile: {(int)resp.StatusCode})";
            return ParseWebDetection(await resp.Content.ReadAsStringAsync(ct));
        }
        catch (Exception ex) { return $"(errore ricerca immagine: {ex.Message})"; }
    }

    private static string ParseWebDetection(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var resp0 = doc.RootElement.GetProperty("responses")[0];
            if (!resp0.TryGetProperty("webDetection", out var web)) return "Nessuna corrispondenza trovata.";
            var sb = new StringBuilder();
            if (web.TryGetProperty("bestGuessLabels", out var bg) && bg.GetArrayLength() > 0)
                sb.AppendLine("Ipotesi: " + (bg[0].TryGetProperty("label", out var lbl) ? lbl.GetString() : ""));
            if (web.TryGetProperty("webEntities", out var ents))
            {
                sb.AppendLine("Entita riconosciute:");
                foreach (var e in ents.EnumerateArray().Take(5))
                    if (e.TryGetProperty("description", out var d) && !string.IsNullOrWhiteSpace(d.GetString()))
                        sb.AppendLine("- " + d.GetString());
            }
            if (web.TryGetProperty("pagesWithMatchingImages", out var pages))
            {
                sb.AppendLine("Pagine con l'immagine:");
                foreach (var pg in pages.EnumerateArray().Take(5))
                    if (pg.TryGetProperty("url", out var u)) sb.AppendLine("- " + u.GetString());
            }
            var outp = sb.ToString().Trim();
            return string.IsNullOrWhiteSpace(outp) ? "Nessuna corrispondenza trovata." : outp;
        }
        catch { return "Risultato ricerca immagine non interpretabile."; }
    }

    // Targeting visivo preciso: trova un elemento a schermo e ne restituisce le coordinate (centro).
        public async Task<(bool found, int x, int y, string label)> LocateTargetAsync(string description, CancellationToken ct = default)
    {
        await EnsureRunningAsync(ct);
        // (Niente UIA qui: gli occhi RF-DETR vedono il bersaglio, non serve una libreria che dica dov'e'.)

        // 1) VISTA VELOCE (YOLO/istantanea): se trova, vince subito.
        if (_cfg.EnableFastVision)
        {
            var fast = _fast.FindTarget(description);
            if (fast != null) return (true, fast.Value.x, fast.Value.y, $"fast:{fast.Value.source}");
        }
        var frame = Latest() ?? await _vision.CaptureScreenAsync();
        if (frame == null || frame.Length == 0) return (false, 0, 0, "");

        int sw = 1920, sh = 1080;
        try { var b = System.Windows.Forms.Screen.PrimaryScreen!.Bounds; sw = b.Width; sh = b.Height; } catch { }

        // 2) MODELLO: fino a 2 tentativi, prompt sempre piu' esplicito, con validazione delle coordinate.
        for (int attempt = 0; attempt < 2; attempt++)
        {
            var prompt =
                $"Nello screenshot ({sw}x{sh} px, origine 0,0 in alto a sinistra) individua con PRECISIONE: {description}. " +
                (attempt == 0 ? "" : "Se non sei certo, indica l'elemento PIU' probabile. ") +
                "Rispondi SOLO con JSON {\"found\":true,\"x\":0,\"y\":0,\"label\":\"\"} con x,y = centro in PIXEL.";
            try
            {
                var json = ExtractJson(await _vision.AnalyzeImageAsync(frame, prompt));
                using var doc = JsonDocument.Parse(json);
                var r = doc.RootElement;
                bool found = r.TryGetProperty("found", out var fp) && fp.ValueKind == JsonValueKind.True;
                int x = r.TryGetProperty("x", out var xp) && xp.TryGetInt32(out var xi) ? xi : 0;
                int y = r.TryGetProperty("y", out var yp) && yp.TryGetInt32(out var yi) ? yi : 0;
                string label = r.TryGetProperty("label", out var lp) ? (lp.GetString() ?? "") : "";
                if (found && x > 0 && y > 0 && x < sw && y < sh) return (true, x, y, label);
            }
            catch { }
        }

        // 3) FALLBACK: cerca tra gli elementi mappati uno con etichetta compatibile.
        try
        {
            var els = await MapScreenElementsAsync(ct);
            var d = description.ToLowerInvariant();
            var last = d.Split(' ').LastOrDefault() ?? d;
            var hit = els.FirstOrDefault(e => !string.IsNullOrEmpty(e.Label) &&
                (d.Contains(e.Label.ToLowerInvariant()) || e.Label.ToLowerInvariant().Contains(last)));
            if (hit != null && hit.X > 0 && hit.Y > 0) return (true, hit.X, hit.Y, hit.Label);
        }
        catch { }

        return (false, 0, 0, "");
    }

    // Mappa degli elementi UI cliccabili a schermo, con coordinate (centro in pixel).
        public async Task<List<ScreenElement>> MapScreenElementsAsync(CancellationToken ct = default)
    {
        await EnsureRunningAsync(ct);
        var list = new List<ScreenElement>();

        // Vista = SOLO occhi RF-DETR (niente libreria che dica dov'e' il bottone).


        // 1) VISTA VELOCE (YOLO/istantanea): elementi sicuri con coordinate esatte.
        if (_cfg.EnableFastVision)
        {
            try
            {
                var fastEls = _fast.SnapshotElements();
                list.AddRange(fastEls.Select(e => new ScreenElement { Label = e.Name, Type = e.Type, X = e.CenterX, Y = e.CenterY }));
            }
            catch { }
        }

        return list;
    }

    // ════════════════════════════════════════════════════════════════════════
    //  OCCHI DI PRECISIONE — Windows UI Automation
    //  Legge l'albero REALE dei controlli della finestra attiva (nome, tipo, stato,
    //  coordinate al pixel): per quasi tutte le app Windows e per i browser/Electron
    //  e' verita' esatta, non stima. Si fonde con YOLO e col modello visivo cosi'
    //  Dragon "vede" in ogni situazione. Gira su thread STA con timeout: una app
    //  lenta o bloccata non puo' mai congelare l'agente.
    // ════════════════════════════════════════════════════════════════════════
    // Vista in tempo reale = SOLO gli occhi (RF-DETR), con tracking. Niente libreria che dica dov'e' il bottone.
    public async Task<List<ScreenElement>> MapScreenElementsFastAsync(CancellationToken ct = default)
    {
        // Occhi RF-DETR in TEMPO REALE: la cache dura quanto un fotogramma live (1000/ReactiveFps), non 120ms.
        int liveMs = Math.Max(16, 1000 / Math.Max(1, _cfg.ReactiveFps));
        if (DateTime.Now - _fastCacheAt < TimeSpan.FromMilliseconds(liveMs) && _fastCache.Count > 0) return _fastCache;
        await EnsureRunningAsync(ct);
        var list = new List<ScreenElement>();
        if (_cfg.EnableFastVision)
        {
            try
            {
                var dets = _fast.SnapshotElements();   // occhi RF-DETR
                UpdateTracking(dets);
                list.AddRange(dets.Select(x => new ScreenElement { Label = x.Name, Type = x.Type, X = x.CenterX, Y = x.CenterY }));
            }
            catch { }
        }
        _fastCache = list; _fastCacheAt = DateTime.Now;
        return list;
    }

    
    // ════════════════════════════════════════════════════════════════════════
    //  VISIONE DESKTOP AVANZATA - finestre, tracking oggetti, cache, OCR
    // ════════════════════════════════════════════════════════════════════════
    private readonly ObjectTracker _tracker = new ObjectTracker();
    private string _trackedSummary = "";
    private List<ScreenElement> _fastCache = new();
    private DateTime _fastCacheAt = DateTime.MinValue;

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int GetWindowTextLength(IntPtr hWnd);
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder lpString, int nMaxCount);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out WinRect lpRect);
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct WinRect { public int Left, Top, Right, Bottom; }

    // Riconoscimento finestre: elenco delle finestre aperte (titolo, posizione, dimensione).
    public List<(string Title, int X, int Y, int W, int H)> ListOpenWindows()
    {
        var wins = new List<(string, int, int, int, int)>();
        try
        {
            EnumWindows((h, l) =>
            {
                try
                {
                    if (!IsWindowVisible(h)) return true;
                    int len = GetWindowTextLength(h);
                    if (len <= 0) return true;
                    var sb = new StringBuilder(len + 2);
                    GetWindowText(h, sb, sb.Capacity);
                    var title = sb.ToString();
                    if (string.IsNullOrWhiteSpace(title)) return true;
                    if (GetWindowRect(h, out var r))
                    {
                        int w = r.Right - r.Left, ht = r.Bottom - r.Top;
                        if (w > 40 && ht > 40) wins.Add((title, r.Left, r.Top, w, ht));
                    }
                }
                catch { }
                return true;
            }, IntPtr.Zero);
        }
        catch { }
        return wins;
    }

    public string DescribeWindows()
    {
        var w = ListOpenWindows();
        if (w.Count == 0) return "";
        return "Finestre aperte:\n" + string.Join("\n", w.Take(12).Select(x => $"- \"{x.Title}\" @({x.X},{x.Y}) {x.W}x{x.H}"));
    }

    // Tracking oggetti (ID stabili + velocita') sulle detection YOLO frame-by-frame.
    private void UpdateTracking(List<FastElement> dets)
    {
        try
        {
            var tracked = _tracker.Update(dets);
            var conf = tracked.Where(o => o.Confirmed && !o.Stale).Take(15)
                .Select(o => o.Speed > 2
                    ? $"#{o.Id} {o.Label} si muove @({o.CenterX:F0},{o.CenterY:F0}) v={o.Speed:F0}"
                    : $"#{o.Id} {o.Label} fermo @({o.CenterX:F0},{o.CenterY:F0})");
            _trackedSummary = string.Join("; ", conf);
        }
        catch { }
    }
    public string DescribeTrackedObjects() => string.IsNullOrWhiteSpace(_trackedSummary) ? "" : "Oggetti tracciati: " + _trackedSummary;

    // Scena in tempo reale SENZA modello visivo: RF-DETR (oggetti tracciati) + UI Automation (finestre, controlli, testo).
    // E' la VISTA del loop autonomo. llava NON entra qui: resta solo per la funzione foto.
    public async Task<string> DescribeSceneFastAsync(CancellationToken ct = default)
    {
        var sb = new StringBuilder();
        try
        {
            var els = await MapScreenElementsFastAsync(ct); // occhi RF-DETR (popola il tracking)
            try { var dt = DescribeTrackedObjects(); if (dt.Length > 0) sb.AppendLine(dt); } catch { }
            if (els.Count > 0)
                sb.AppendLine("Cosa vedo (" + els.Count + "): " +
                    string.Join(", ", els.Take(45).Select(e => $"[{e.Type}] {e.Label} @({e.X},{e.Y})")));
        }
        catch { }
        var s = sb.ToString().Trim();
        return s.Length > 0 ? s : "(scena non leggibile)";
    }

    // LETTURA TESTO live = testo ESATTO dai controlli (UI Automation): zero modello, zero latenza.
    // La lettura "a foto" (llava) resta SEPARATA nella funzione foto, fuori dal loop di automazione.
    public async Task<string> ReadScreenTextAsync(CancellationToken ct = default)
    {
        var sb = new StringBuilder();
        // 1) Testo ESATTO e immediato dai controlli (UI Automation): zero latenza, zero modello.
        try
        {
            var els = await Task.Run(() => RunSta(HarvestUiaElements, 1500, new List<ScreenElement>()), ct);
            var txt = els.Where(e => !string.IsNullOrWhiteSpace(e.Label)).Select(e => e.Label).Distinct().Take(150).ToList();
            if (txt.Count > 0) sb.AppendLine("Testo dei controlli:\n" + string.Join("\n", txt));
        }
        catch { }
        return sb.ToString().Trim();
    }


    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    private static T RunSta<T>(Func<T> fn, int timeoutMs, T fallback)
    {
        T result = fallback;
        var done = new ManualResetEventSlim(false);
        var th = new Thread(() => { try { result = fn(); } catch { } finally { done.Set(); } });
        th.IsBackground = true;
        try { th.SetApartmentState(ApartmentState.STA); } catch { }
        th.Start();
        return done.Wait(timeoutMs) ? result : fallback;
    }

    private List<ScreenElement> HarvestUiaElements()
    {
        var found = new List<ScreenElement>();
        AutomationElement? root;
        try
        {
            var hwnd = GetForegroundWindow();
            root = hwnd != IntPtr.Zero ? AutomationElement.FromHandle(hwnd) : AutomationElement.RootElement;
        }
        catch { try { root = AutomationElement.RootElement; } catch { return found; } }
        if (root == null) return found;

        var walker = TreeWalker.ControlViewWalker;
        var queue = new Queue<(AutomationElement el, int depth)>();
        queue.Enqueue((root, 0));
        int visited = 0;
        var seen = new HashSet<string>();
        while (queue.Count > 0 && visited < 2000 && found.Count < 80)
        {
            var (el, depth) = queue.Dequeue();
            visited++;
            try
            {
                var info = el.Current;
                if (!info.IsOffscreen)
                {
                    var r = info.BoundingRectangle;
                    if (r.Width >= 4 && r.Height >= 4 && !double.IsInfinity(r.X) && !double.IsInfinity(r.Y) && !double.IsNaN(r.X) && !double.IsNaN(r.Y))
                    {
                        int cx = (int)(r.X + r.Width / 2);
                        int cy = (int)(r.Y + r.Height / 2);
                        string label = info.Name ?? "";
                        if (string.IsNullOrWhiteSpace(label))
                        {
                            try { if (el.TryGetCurrentPattern(ValuePattern.Pattern, out var vp)) label = ((ValuePattern)vp).Current.Value ?? ""; } catch { }
                        }
                        string ctype = "control";
                        try { ctype = info.ControlType?.ProgrammaticName?.Replace("ControlType.", "") ?? "control"; } catch { }
                        bool useful = ctype is "Button" or "Hyperlink" or "Edit" or "Document" or "MenuItem" or "ListItem"
                            or "TabItem" or "CheckBox" or "RadioButton" or "ComboBox" or "Text" or "TreeItem" or "Image" or "SplitButton";
                        if ((useful || !string.IsNullOrWhiteSpace(label)) && cx > 0 && cy > 0)
                        {
                            var key = cx + ":" + cy + ":" + label;
                            if (seen.Add(key))
                            {
                                if (!info.IsEnabled && label.Length > 0) label += " (disabilitato)";
                                found.Add(new ScreenElement { Label = label.Trim(), Type = ctype.ToLowerInvariant(), X = cx, Y = cy });
                            }
                        }
                    }
                }
            }
            catch { }
            if (depth < 14)
            {
                try
                {
                    var child = walker.GetFirstChild(el);
                    while (child != null && queue.Count < 4000)
                    {
                        queue.Enqueue((child, depth + 1));
                        child = walker.GetNextSibling(child);
                    }
                }
                catch { }
            }
        }
        return found;
    }

    private Task<List<ScreenElement>> HarvestUiaElementsAsync(CancellationToken ct = default)
        => Task.Run(() => RunSta(HarvestUiaElements, 1500, new List<ScreenElement>()), ct);

    private string ReadUiaContext()
    {
        var sb = new StringBuilder();
        try
        {
            var hwnd = GetForegroundWindow();
            var win = hwnd != IntPtr.Zero ? AutomationElement.FromHandle(hwnd) : null;
            if (win != null) { try { sb.AppendLine("Finestra attiva: " + (win.Current.Name ?? "(senza titolo)")); } catch { } }
            try
            {
                var foc = AutomationElement.FocusedElement;
                if (foc != null)
                {
                    var fi = foc.Current;
                    var ft = ""; try { ft = fi.ControlType?.ProgrammaticName?.Replace("ControlType.", "") ?? ""; } catch { }
                    sb.AppendLine($"Elemento a fuoco: {ft} \"{fi.Name}\"");
                }
            }
            catch { }
        }
        catch { }
        try
        {
            var els = HarvestUiaElements();
            var labels = els.Where(e => !string.IsNullOrWhiteSpace(e.Label)).Select(e => $"- [{e.Type}] {e.Label} @({e.X},{e.Y})").Take(40).ToList();
            if (labels.Count > 0) { sb.AppendLine("Controlli/testi visibili:"); foreach (var l in labels) sb.AppendLine(l); }
        }
        catch { }
        try { var dw = DescribeWindows(); if (dw.Length > 0) sb.AppendLine(dw); } catch { }
        try { var dt = DescribeTrackedObjects(); if (dt.Length > 0) sb.AppendLine(dt); } catch { }
        return sb.ToString().Trim();
    }

    private Task<string> ReadUiaContextAsync(CancellationToken ct = default)
        => Task.Run(() => RunSta(ReadUiaContext, 1500, ""), ct);


    private static string ExtractJsonArray(string s)
    {
        int i = s.IndexOf('['), j = s.LastIndexOf(']');
        return (i >= 0 && j > i) ? s[i..(j + 1)] : "[]";
    }

    private static string ExtractJson(string s)
    {
        int i = s.IndexOf('{'), j = s.LastIndexOf('}');
        return (i >= 0 && j > i) ? s[i..(j + 1)] : "{}";
    }

    private static byte[] CropPng(byte[] source, int x, int y, int width, int height)
    {
        using var ms = new MemoryStream(source);
        var decoder = System.Windows.Media.Imaging.BitmapDecoder.Create(
            ms,
            System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,
            System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
        var frame = decoder.Frames[0];

        x = Math.Max(0, Math.Min(x, frame.PixelWidth - 1));
        y = Math.Max(0, Math.Min(y, frame.PixelHeight - 1));
        width  = Math.Max(1, Math.Min(width,  frame.PixelWidth  - x));
        height = Math.Max(1, Math.Min(height, frame.PixelHeight - y));

        var cropped = new System.Windows.Media.Imaging.CroppedBitmap(
            frame, new System.Windows.Int32Rect(x, y, width, height));

        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(cropped));
        using var outMs = new MemoryStream();
        encoder.Save(outMs);
        return outMs.ToArray();
    }
}

public class RegionAnalysis
{
    public string Region { get; set; } = "";
    public string VisionAnalysis { get; set; } = "";
    public string SearchQuery { get; set; } = "";
    public string WebFindings { get; set; } = "";
    public string? Error { get; set; }
}


// ════════════════════════════════════════════════════════════════════════════

public class AutoVisionResult
{
    public string CaptureMode { get; set; } = "";
    public string Region { get; set; } = "";
    public string PrimaryAction { get; set; } = "";
    public string Reason { get; set; } = "";
    public string Extracted { get; set; } = "";
    public string ReverseImage { get; set; } = "";
    public string SearchQuery { get; set; } = "";
    public string WebFindings { get; set; } = "";
    public string? Error { get; set; }

    public string ToReport()
    {
        if (Error != null) return $"\u26a0\ufe0f {Error}";
        var sb = new StringBuilder();
        sb.AppendLine($"Cattura: {CaptureMode} ({Region})");
        sb.AppendLine($"Azione prioritaria: {PrimaryAction}" + (string.IsNullOrWhiteSpace(Reason) ? "" : $" - {Reason}"));
        sb.AppendLine($"\nInfo estratte:\n{Extracted}");
        sb.AppendLine($"\nRicerca immagine inversa:\n{ReverseImage}");
        if (!string.IsNullOrWhiteSpace(WebFindings))
            sb.AppendLine($"\nRicerca web ({SearchQuery}):\n{WebFindings}");
        return sb.ToString().Trim();
    }
}

public class VisionStrategy
{
    public string Capture { get; set; } = "fullscreen";
    public string Action { get; set; } = "extract";
    public string Reason { get; set; } = "";
    public int X, Y, W, H;
}

// Elemento UI cliccabile individuato dalla visione (coordinate centro in pixel).
public class ScreenElement
{
    public string Label { get; set; } = "";
    public string Type { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
}
