namespace DragonAI.Brain.Antigravity;
public class ToolRegistry
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly NotificationService _notify;
    private readonly List<ToolDefinition> _tools = new();
    private readonly string _cachePath;
    private DateTime _lastScan = DateTime.MinValue;
    private readonly HttpClient? _httpClient;
    private bool _cliAvailable;
    public string CliVersion { get; private set; } = "";
    public bool IsCliAvailable => _cliAvailable;
    public IReadOnlyList<ToolDefinition> Tools => _tools.AsReadOnly();
    public event Action<IEnumerable<string>>? OnSkillsDiscovered;


    public ToolRegistry(DragonConfig cfg, LoggingService log, NotificationService notify)
    {
        _cfg = cfg; _log = log; _notify = notify;
        _cachePath = PathHelper.GetToolCachePath();
        if (!string.IsNullOrWhiteSpace(cfg.OpenClawGatewayUrl))
            _httpClient = new HttpClient { BaseAddress = new Uri(cfg.OpenClawGatewayUrl), Timeout = cfg.OpenClawTimeout };
        LoadCache();
    }


    public async Task<int> ScanOpenClawAsync(bool force = false)
    {
        if (!force && _lastScan > DateTime.Now.AddMinutes(-5) && _tools.Any()) return _tools.Count;
        try
        {
            var result = await CliHelper.RunAsync(_cfg.OpenClawCliPath, "--list --json", (int)_cfg.OpenClawTimeout.TotalMilliseconds);
            _cliAvailable = result.Success && !result.Error.Contains("not found") && !result.Error.Contains("non riconosciuto");
            if (_cliAvailable) CliVersion = result.Output.Trim().Split('
')[0];
            if (!result.Success || string.IsNullOrWhiteSpace(result.Output))
            {
                _notify.Notify("OpenClaw", "Nessuna skill installata", NotificationType.Info);
                return 0;
            }
            var discovered = ParseOpenClawSkills(result.Output);
            _tools.Clear();
            _tools.AddRange(discovered);
            SaveCache();
            _lastScan = DateTime.Now;
            OnSkillsDiscovered?.Invoke(_tools.Select(t => t.Name));
            _log.Info($"Scoperte {discovered.Count} skill OpenClaw");
            _notify.Notify("OpenClaw", $"Scoperte {discovered.Count} skill reali via CLI", NotificationType.Success);
            return discovered.Count;
        }
        catch (Exception ex)
        {
            _log.Error("ScanOpenClaw fallito", ex);
            _notify.Notify("ToolRegistry", $"Scan fallito: {ex.Message}", NotificationType.Warning);
            _lastScan = DateTime.Now;
            return _tools.Count;
        }
    }


    private List<ToolDefinition> ParseOpenClawSkills(string json)
    {
        var result = new List<ToolDefinition>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            JsonElement array = root.ValueKind == JsonValueKind.Array ? root :
                               root.TryGetProperty("skills", out var s) ? s :
                               root.TryGetProperty("data", out var d) ? d :
                               root.TryGetProperty("items", out var it) ? it :
                               root.TryGetProperty("tools", out var t) ? t : root;
            if (array.ValueKind != JsonValueKind.Array) { _log.Warn("Formato JSON OpenClaw non riconosciuto"); return result; }
            foreach (var item in array.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                var name = item.TryGetProperty("name", out var n) ? n.GetString() ?? "" :
                           item.TryGetProperty("id", out var id) ? id.GetString() ?? "" : "";
                if (string.IsNullOrEmpty(name)) continue;
                var desc = item.TryGetProperty("description", out var descEl) ? descEl.GetString() ?? "" :
                           item.TryGetProperty("desc", out var d2) ? d2.GetString() ?? "" : "";
                var schema = item.TryGetProperty("schema", out var sch) ? sch.ToString() : null;
                var examples = item.TryGetProperty("examples", out var ex) ? ex.ToString() : null;
                result.Add(new ToolDefinition
                {
                    Name = name,
                    Description = desc,
                    Category = item.TryGetProperty("category", out var c) ? c.GetString() ?? "skill" :
                               item.TryGetProperty("type", out var tp) ? tp.GetString() ?? "skill" : "skill",
                    UserInvocable = item.TryGetProperty("user_invocable", out var ui) && ui.GetBoolean(),
                    Schema = schema,
                    ExamplesJson = examples,
                    DiscoveredAt = DateTime.Now,
                    Source = "openclaw"
                });
            }
        }
        catch (Exception ex) { _log.Error("ParseOpenClawSkills fallito", ex); }
        return result;
    }


    public List<ToolDefinition> FindBySemanticDescription(string query, List<double> queryEmbedding, int topK = 5)
    {
        // Se gli embedding non sono disponibili, fallback su contains
        if (queryEmbedding == null || queryEmbedding.Count == 0)
            return _tools.Where(t => t.Description.Contains(query, StringComparison.OrdinalIgnoreCase)).Take(topK).ToList();
        var scored = _tools.Select(t =>
        {
            var sim = t.DescriptionEmbedding != null && t.DescriptionEmbedding.Count > 0
                ? Helpers.CosineSimilarity.Compute(queryEmbedding, t.DescriptionEmbedding)
                : t.Description.Contains(query, StringComparison.OrdinalIgnoreCase) ? 0.5 : 0;
            return (t, sim);
        }).Where(x => x.sim > 0.4).OrderByDescending(x => x.sim).Take(topK).Select(x => x.t).ToList();
        return scored;
    }


    public string GetToolDescriptions()
    {
        return string.Join("\n", _tools.Select(t =>
            $"- {t.Name} ({t.Category}): {t.Description}\n  Schema: {t.Schema ?? "N/A"}\n  Esempi: {t.ExamplesJson ?? "N/A"}"));
    }


    private void SaveCache()
    {
        try { File.WriteAllText(_cachePath, JsonSerializer.Serialize(_tools, new JsonSerializerOptions { WriteIndented = true })); }
        catch (Exception ex) { _log.Error("SaveCache fallito", ex); }
    }
    private void LoadCache()
    {
        try
        {
            if (!File.Exists(_cachePath)) return;
            var loaded = JsonSerializer.Deserialize<List<ToolDefinition>>(File.ReadAllText(_cachePath));
            if (loaded != null) _tools.AddRange(loaded);
        }
        catch (Exception ex) { _log.Error("LoadCache fallito", ex); }
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    public ToolDefinition? FindTool(string name)
    {
        lock (_tools)
            return _tools.FirstOrDefault(t =>
                t.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && t.IsEnabled);
    }

    public RegistryStats GetStats()
    {
        lock (_tools)
            return new RegistryStats
            {
                TotalTools   = _tools.Count,
                EnabledTools = _tools.Count(t => t.IsEnabled),
                ByCategory   = _tools.GroupBy(t => t.Category).ToDictionary(g => g.Key, g => g.Count()),
                LastScan     = _lastScan,
                CliAvailable = _cliAvailable,
                CliVersion   = CliVersion
            };
    }

    public void RecordUsage(string name, bool success, double latencyMs)
    {
        lock (_tools)
        {
            var tool = _tools.FirstOrDefault(t => t.Name == name);
            if (tool == null) return;
            tool.UsageCount++;
            tool.LastUsed = DateTime.Now;
            tool.AvgLatencyMs = (tool.AvgLatencyMs * (tool.UsageCount - 1) + latencyMs) / tool.UsageCount;
            var sc = (int)(tool.SuccessRate * (tool.UsageCount - 1)) + (success ? 1 : 0);
            tool.SuccessRate = (double)sc / tool.UsageCount;
        }
    }

    public void RegisterTool(ToolDefinition tool)
    {
        lock (_tools)
        {
            var existing = _tools.FirstOrDefault(t => t.Name == tool.Name);
            if (existing != null) _tools.Remove(existing);
            _tools.Add(tool);
        }
        _log.Debug($"[ToolRegistry] Registrato: {tool.Name} [{tool.Type}]");
    }

    public List<ToolDefinition> SearchTools(string query)
    {
        lock (_tools)
            return _tools
                .Where(t => t.IsEnabled &&
                    (t.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                     t.Description.Contains(query, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(t => t.SuccessRate)
                .ToList();
    }
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class RegistryStats
{
    public int TotalTools { get; init; }
    public int EnabledTools { get; init; }
    public Dictionary<string, int> ByCategory { get; init; } = new();
    public DateTime LastScan { get; init; }
    public bool CliAvailable { get; init; }
    public string CliVersion { get; init; } = "";
}
