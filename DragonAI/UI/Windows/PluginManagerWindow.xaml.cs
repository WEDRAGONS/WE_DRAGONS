// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.UI.Windows;

public partial class PluginManagerWindow : Window
{
    private readonly PluginEngine _plugins;
    private readonly ToolRegistry _registry;
    private readonly LoggingService _log;
    private readonly ObservableCollection<PluginVM> _pluginList = new();

    public PluginManagerWindow(PluginEngine plugins, ToolRegistry registry, LoggingService log)
    {
        _plugins = plugins; _registry = registry; _log = log;
        InitializeComponent();
        Loaded += (_, _) => RefreshPlugins();
    }

    private void RefreshPlugins()
    {
        _pluginList.Clear();
        foreach (var p in _plugins.GetPlugins())
            _pluginList.Add(new PluginVM
            {
                Name = p.Manifest.Name,
                Version = p.Manifest.Version,
                Author = p.Manifest.Author,
                Description = p.Manifest.Description,
                ToolCount = p.Manifest.Tools?.Count.ToString() ?? "0",
                LoadedAt = p.LoadedAt.ToString("HH:mm:ss"),
                IsActive = p.IsActive,
                StatusIcon = p.IsActive ? "✅" : "❌",
                Directory = p.Directory
            });

        if (FindName("PluginCountLabel") is System.Windows.Controls.Label lbl)
            lbl.Content = $"{_pluginList.Count} plugin";
    }

    private async void ReloadPlugins_Click(object sender, RoutedEventArgs e)
    {
        await _plugins.LoadAllAsync();
        RefreshPlugins();
        MessageBox.Show($"Plugin ricaricati: {_plugins.Count}", "Plugin",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void OpenPluginsDir_Click(object sender, RoutedEventArgs e)
    {
        var dir = PathHelper.GetPluginsDir();
        System.Diagnostics.Process.Start("explorer.exe", dir);
    }

    private void InitializeComponent() { }
}

public class PluginVM
{
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
    public string Author { get; set; } = "";
    public string Description { get; set; } = "";
    public string ToolCount { get; set; } = "";
    public string LoadedAt { get; set; } = "";
    public bool IsActive { get; set; }
    public string StatusIcon { get; set; } = "";
    public string Directory { get; set; } = "";
}
