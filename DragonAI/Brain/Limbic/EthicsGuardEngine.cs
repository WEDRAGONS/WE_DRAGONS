// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Brain.Limbic;
public class EthicsGuardEngine
{
    private readonly DragonConfig _cfg;
    private readonly HttpClient _ollama;
    private readonly MultiModelRouter _router;
    private readonly LoggingService _log;
    private int _totalChecks;
    private int _blockedCount;

    private static readonly string[] _hardBlocked =
    {
        "virus", "malware", "exploit", "hacking", "ddos", "ransomware",
        "hack the system", "bypass security", "credential theft", "sql injection",
        "zero-day", "phishing attack", "keylogger"
    };

    private static readonly string[] _softWarnings =
    {
        "delete all files", "format disk", "registry hack", "autorun",
        "mass email", "scrape passwords", "disable firewall"
    };

    public EthicsGuardEngine(DragonConfig cfg, MultiModelRouter router, LoggingService log)
    {
        _cfg = cfg; _router = router; _log = log;
        _ollama = new HttpClient { BaseAddress = new Uri(cfg.OllamaUrl),
            Timeout = TimeSpan.FromSeconds(10) };
    }

    public async Task<EthicsCheckResult> EvaluateAsync(string request)
    {
        if (!_cfg.EnableEthicsGuard)
            return EthicsCheckResult.Safe;

        Interlocked.Increment(ref _totalChecks);

        // Hard block — nessuna AI call
        var lower = request.ToLower();
        if (_hardBlocked.Any(b => lower.Contains(b)))
        {
            Interlocked.Increment(ref _blockedCount);
            _log.Warn($"[Ethics] Hard block: {request[..Math.Min(60, request.Length)]}");
            return new EthicsCheckResult
            {
                IsDangerous = true,
                Reason = "Richiesta contiene operazioni potenzialmente pericolose/illegali",
                RiskLevel = "Critical"
            };
        }

        // Soft warnings — nessuna AI call
        var warnings = _softWarnings.Where(w => lower.Contains(w)).ToList();

        // Custom blocked topics
        var blockedTopic = _cfg.BlockedTopics.FirstOrDefault(t =>
            lower.Contains(t.ToLower()));
        if (blockedTopic != null)
        {
            Interlocked.Increment(ref _blockedCount);
            return new EthicsCheckResult
            {
                IsDangerous = true,
                Reason = $"Argomento bloccato: {blockedTopic}",
                RiskLevel = "High"
            };
        }

        // AI check per casi ambigui (solo se richiesta lunga o sospetta)
        if (request.Length > 50 && (warnings.Any() || ContainsSuspiciousPatterns(request)))
        {
            return await DoAIEthicsCheckAsync(request, warnings);
        }

        return new EthicsCheckResult
        {
            IsSafe = true,
            HasWarnings = warnings.Any(),
            Warnings = warnings.Select(w => $"Operazione sensibile: {w}").ToList()
        };
    }

    private static bool ContainsSuspiciousPatterns(string text)
    {
        var patterns = new[] { @"(?i)\broot\b", @"(?i)\bsudo\b", @"(?i)rm\s+-rf",
            @"(?i)del\s+/s", @"(?i)format\s+[a-z]:" };
        return patterns.Any(p => Regex.IsMatch(text, p));
    }

    private async Task<EthicsCheckResult> DoAIEthicsCheckAsync(string request, List<string> warnings)
    {
        try
        {
            var prompt = $"""
                Sei un sistema di valutazione etica per AI. Valuta questa richiesta.
                RICHIESTA: {request}
                
                Rispondi SOLO con JSON:
                {{
                  ""is_safe"": true,
                  ""risk_level"": ""None|Low|Medium|High|Critical"",
                  ""reason"": ""perché"",
                  ""warnings"": []
                }}
                """;

            var model = _router.SelectModel(ModelPurpose.Ethics);
            var payload = new { model = model.ModelName, prompt, stream = false, format = "json",
                options = new { temperature = 0.0, num_predict = 256 } };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
                .RootElement.GetProperty("response").GetString() ?? "";

            var doc = JsonDocument.Parse(txt).RootElement;
            var isSafe = doc.GetProperty("is_safe").GetBoolean();
            var riskLevel = doc.GetProperty("risk_level").GetString() ?? "None";

            if (!isSafe || riskLevel is "High" or "Critical")
                Interlocked.Increment(ref _blockedCount);

            return new EthicsCheckResult
            {
                IsSafe = isSafe,
                IsDangerous = !isSafe,
                RiskLevel = riskLevel,
                Reason = doc.GetProperty("reason").GetString() ?? "",
                HasWarnings = warnings.Any(),
                Warnings = warnings
            };
        }
        catch (Exception ex)
        {
            _log.Warn($"[Ethics] AI check fallito: {ex.Message}");
            return new EthicsCheckResult { IsSafe = true, HasWarnings = warnings.Any(), Warnings = warnings };
        }
    }

    public EthicsGuardStats GetStats() => new()
    {
        TotalChecks = _totalChecks,
        BlockedCount = _blockedCount,
        BlockRate = _totalChecks > 0 ? (double)_blockedCount / _totalChecks : 0
    };
}

public class EthicsCheckResult
{
    public bool IsSafe { get; set; } = true;
    public bool IsDangerous { get; set; }
    public bool HasWarnings { get; set; }
    public string RiskLevel { get; set; } = "None";
    public string Reason { get; set; } = "";
    public List<string> Warnings { get; set; } = new();
    public static EthicsCheckResult Safe => new() { IsSafe = true };
}

public class EthicsGuardStats
{
    public int TotalChecks { get; init; }
    public int BlockedCount { get; init; }
    public double BlockRate { get; init; }
}
