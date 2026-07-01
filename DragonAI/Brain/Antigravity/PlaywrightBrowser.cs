namespace DragonAI.Brain.Antigravity;
public class PlaywrightBrowser : IAsyncDisposable
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly TimeoutManager _timeouts;
    private IBrowser? _browser;
    private IBrowserContext? _context;
    private IPage? _page;
    private bool _initialized = false;


    public PlaywrightBrowser(DragonConfig cfg, LoggingService log, TimeoutManager timeouts)
    {
        _cfg = cfg; _log = log; _timeouts = timeouts;
    }


    public async Task InitializeAsync()
    {
        if (_initialized) return;
        try
        {
            var playwright = await Playwright.CreateAsync();
            var launchOptions = new BrowserTypeLaunchOptions
            {
                Headless = false,
                SlowMo = 50,
                ExecutablePath = string.IsNullOrWhiteSpace(_cfg.BrowserExecutablePath) ? null : _cfg.BrowserExecutablePath
            };
            _browser = await playwright.Chromium.LaunchAsync(launchOptions);
            _context = await _browser.NewContextAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 720 } });
            _page = await _context.NewPageAsync();
            _initialized = true;
            _log.Info("[Playwright] Browser inizializzato");
        }
        catch (Exception ex)
        {
            _log.Error("[Playwright] Inizializzazione fallita", ex);
            _initialized = false;
            throw;
        }
    }


    public async Task<string> NavigateAsync(string url)
    {
        if (!_initialized) return "Browser non inizializzato. Chiama InitializeAsync() prima.";
        var timeout = _timeouts.GetTimeout("browser");
        try
        {
            var response = await _page!.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle, Timeout = (float)timeout.TotalMilliseconds });
            var title = await _page.TitleAsync();
            _timeouts.RecordDuration("browser", TimeSpan.FromMilliseconds(response?.Headers.ContainsKey("date")?0:0) /* semplificato */, true);
            return $"Navigato a: {url} | Titolo: {title}";
        }
        catch (Exception ex)
        {
            _timeouts.RecordDuration("browser", timeout, false);
            _log.Error($"[Playwright] Navigate fallito: {url}", ex);
            return $"Errore navigazione: {ex.Message}";
        }
    }


    public async Task<string> ExecuteJsAsync(string js)
    {
        if (!_initialized) return "Non inizializzato";
        try
        {
            var result = await _page!.EvaluateAsync<string>(js);
            return result ?? "null";
        }
        catch (Exception ex)
        {
            _log.Error("[Playwright] JS execution fallita", ex);
            return $"Errore JS: {ex.Message}";
        }
    }


    public async Task<string> ClickAsync(string selector)
    {
        if (!_initialized) return "Non inizializzato";
        try
        {
            await _page!.ClickAsync(selector);
            return $"Click su {selector} eseguito";
        }
        catch (Exception ex)
        {
            _log.Error($"[Playwright] Click fallito: {selector}", ex);
            return $"Errore click: {ex.Message}";
        }
    }


    public async Task<string> GetTextAsync(string selector)
    {
        if (!_initialized) return "Non inizializzato";
        try
        {
            var text = await _page!.InnerTextAsync(selector);
            return text ?? "";
        }
        catch (Exception ex)
        {
            _log.Error($"[Playwright] GetText fallito: {selector}", ex);
            return "";
        }
    }


    public async Task<byte[]> ScreenshotAsync()
    {
        if (!_initialized) return Array.Empty<byte>();
        return await _page!.ScreenshotAsync(new PageScreenshotOptions { Type = ScreenshotType.Png });
    }


    public async ValueTask DisposeAsync()
    {
        try { if (_page != null) await _page.CloseAsync(); } catch (Exception ex) { _log.Error("[Playwright] Dispose page", ex); }
        try { if (_context != null) await _context.CloseAsync(); } catch (Exception ex) { _log.Error("[Playwright] Dispose context", ex); }
        try { if (_browser != null) await _browser.CloseAsync(); } catch (Exception ex) { _log.Error("[Playwright] Dispose browser", ex); }
        _initialized = false;
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    public async Task<string> EvaluateJsAsync(string jsCode)
    {
        if (_page == null) return "❌ Browser non inizializzato";
        try
        {
            var result = await _page.EvaluateAsync<string>(jsCode);
            return result ?? "(nessun risultato)";
        }
        catch (Exception ex) { return $"❌ JS eval fallito: {ex.Message}"; }
    }

    public async Task<string> GetPageContentAsync()
    {
        if (_page == null) return "❌ Browser non inizializzato";
        try
        {
            var content = await _page.ContentAsync();
            // Rimuovi HTML tags
            content = Regex.Replace(content, "<[^>]+>", " ");
            content = Regex.Replace(content, @"\s+", " ").Trim();
            return content.Length > 5000 ? content[..5000] + "\n[...TRONCATO...]" : content;
        }
        catch (Exception ex) { return $"❌ GetContent fallito: {ex.Message}"; }
    }

    public async Task<string> TakeScreenshotBase64Async()
    {
        if (_page == null) return "";
        try
        {
            var bytes = await _page.ScreenshotAsync();
            return Convert.ToBase64String(bytes);
        }
        catch { return ""; }
    }

    public async Task<string> TypeTextAsync(string selector, string text)
    {
        if (_page == null) return "❌ Browser non inizializzato";
        try { await _page.FillAsync(selector, text); return $"✅ Digitato in {selector}: {text}"; }
        catch (Exception ex) { return $"❌ Type fallito: {ex.Message}"; }
    }
}
