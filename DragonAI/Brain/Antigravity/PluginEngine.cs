// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Brain.Antigravity;
public class PluginEngine
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly ToolRegistry _registry;
    private readonly List<LoadedPlugin> _plugins = new();
    private readonly object _lock = new();

    public PluginEngine(DragonConfig cfg, LoggingService log, ToolRegistry registry)
    {
        _cfg = cfg; _log = log; _registry = registry;
    }

    public async Task LoadAllAsync()
    {
        if (!_cfg.EnablePluginEngine) return;
        var pluginDir = string.IsNullOrEmpty(_cfg.PluginsDirectory)
            ? PathHelper.GetPluginsDir() : _cfg.PluginsDirectory;

        if (!Directory.Exists(pluginDir)) { Directory.CreateDirectory(pluginDir); return; }

        var manifestFiles = Directory.GetFiles(pluginDir, "plugin.json", SearchOption.AllDirectories);
        foreach (var manifest in manifestFiles)
        {
            await LoadPluginAsync(manifest);
        }
        _log.Info($"[PluginEngine] {_plugins.Count} plugin caricati");
    }

    private async Task LoadPluginAsync(string manifestPath)
    {
        try
        {
            var json = await File.ReadAllTextAsync(manifestPath);
            var plugin = JsonSerializer.Deserialize<PluginManifest>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (plugin == null) return;

            var loaded = new LoadedPlugin
            {
                Manifest = plugin,
                Directory = Path.GetDirectoryName(manifestPath)!,
                LoadedAt = DateTime.Now
            };

            lock (_lock) _plugins.Add(loaded);

            // Registra come tool
            if (plugin.Tools != null)
            {
                foreach (var tool in plugin.Tools)
                {
                    tool.Type = ToolType.Plugin;
                    tool.ExecutablePath = loaded.Directory;
                    _registry.RegisterTool(tool);
                }
            }

            _log.Debug($"[PluginEngine] Caricato: {plugin.Name} v{plugin.Version}");
        }
        catch (Exception ex)
        {
            _log.Warn($"[PluginEngine] Load {manifestPath} fallito: {ex.Message}");
        }
    }

    public int Count { get { lock (_lock) return _plugins.Count; } }
    public IReadOnlyList<LoadedPlugin> GetPlugins() { lock (_lock) return _plugins.ToList(); }
}

public class PluginManifest
{
    public string Name { get; set; } = "";
    public string Version { get; set; } = "1.0";
    public string Author { get; set; } = "";
    public string Description { get; set; } = "";
    public List<ToolDefinition>? Tools { get; set; }
    public List<string>? Dependencies { get; set; }
    public string MinDragonVersion { get; set; } = "5.0";
}

public class LoadedPlugin
{
    public PluginManifest Manifest { get; set; } = new();
    public string Directory { get; set; } = "";
    public DateTime LoadedAt { get; set; }
    public bool IsActive { get; set; } = true;
}
