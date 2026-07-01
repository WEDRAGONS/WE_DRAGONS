namespace DragonAI.UI.Windows;
public partial class ToolExplorerWindow : Window
{
    private readonly ToolRegistry _registry;
    public ToolExplorerWindow()
    {
        InitializeComponent();
        _registry = App.Services.GetRequiredService<ToolRegistry>();
        Refresh();
    }
    private void Refresh()
    {
        SkillsList.Items.Clear();
        foreach (var t in _registry.Tools)
            SkillsList.Items.Add($"[{t.Category}] {t.Name}: {t.Description}\n  Schema: {t.Schema ?? "N/A"}\n  Esempi: {t.ExamplesJson ?? "N/A"}");
        CountText.Text = $"{_registry.Tools.Count} skill scoperte";
        StatusText.Text = _registry.IsCliAvailable ? $"CLI: {_registry.CliVersion}" : "CLI non disponibile";
    }
    private async void Rescan_Click(object sender, RoutedEventArgs e)
    {
        StatusText.Text = "Scan in corso...";
        await _registry.ScanOpenClawAsync(force: true);
        Refresh();
    }
}
