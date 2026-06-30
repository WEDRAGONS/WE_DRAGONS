namespace DragonAI.UI.Windows;

public partial class MemoryViewerWindow : Window
{
    private readonly CognitiveMemory _memory;
    private readonly MemoryReflectionEngine _reflection;
    private readonly KnowledgeGraphEngine _graph;
    private readonly SemanticMemoryEngine _semantic;
    private readonly ObservableCollection<MemoryEntryVM> _entries = new();
    private readonly ObservableCollection<InsightVM> _insights = new();

    public MemoryViewerWindow()
    {
        InitializeComponent();
        _memory = App.Services.GetRequiredService<CognitiveMemory>();
        _reflection = App.Services.GetRequiredService<MemoryReflectionEngine>();
        _graph = App.Services.GetRequiredService<KnowledgeGraphEngine>();
        _semantic = App.Services.GetRequiredService<SemanticMemoryEngine>();
        EntriesList.ItemsSource = _entries;
        InsightsList.ItemsSource = _insights;
        Loaded += async (_, __) => await LoadAllAsync();
    }

    private async void ConsolidateButton_Click(object sender, RoutedEventArgs e)
    {
        var count = await _memory.ConsolidateMemoriesAsync();
        MessageBox.Show($"Consolidati {count} ricordi", "Consolidazione", MessageBoxButton.OK, MessageBoxImage.Information);
        await LoadStatsAsync();
    }

    private static string GetInsightEmoji(string type) => type switch
    {
        "pattern" => "📊", "connection" => "🔗", "anomaly" => "⚠️",
        "suggestion" => "💡", "fact" => "📋", "sentiment" => "💭",
        "meta_cognitive" => "🧠", _ => "•"
    };


    private async Task LoadAllAsync()
    {
        await LoadRecentMemoriesAsync();
        await LoadInsightsAsync();
        await LoadStatsAsync();
    }

    private async Task LoadInsightsAsync()
    {
        var insights = await _reflection.GetRecentInsightsAsync(30);
        await Dispatcher.InvokeAsync(() =>
        {
            _insights.Clear();
            foreach (var i in insights)
                _insights.Add(new InsightVM
                {
                    Type = i.Type,
                    TypeEmoji = GetInsightEmoji(i.Type),
                    Description = i.Description[..Math.Min(150, i.Description.Length)],
                    Confidence = $"{i.Confidence:F2}",
                    Priority = i.Priority.ToString(),
                    IsActionable = i.IsActionable,
                    CreatedAt = i.CreatedAt.ToString("dd/MM HH:mm"),
                    Tags = string.Join(", ", i.Tags.Take(3))
                });
        });
    }

    private async Task LoadRecentMemoriesAsync(string query = "")
    {
        List<CognitiveMemoryEntry> entries;
        if (string.IsNullOrEmpty(query))
            entries = await _memory.GetRecentAsync(100);
        else
            entries = await _memory.SearchAsync(query, 50);

        await Dispatcher.InvokeAsync(() =>
        {
            _entries.Clear();
            foreach (var e in entries)
                _entries.Add(new MemoryEntryVM
                {
                    Id = e.Id[..8],
                    Content = e.Content[..Math.Min(120, e.Content.Length)],
                    Role = e.Role,
                    Type = e.Type.ToString(),
                    Emotion = e.Emotion,
                    Importance = e.Importance,
                    ImportanceBar = new string('█', (int)(e.Importance * 10)),
                    Timestamp = e.Timestamp.ToString("dd/MM HH:mm"),
                    DecayFactor = e.DecayFactor,
                    IsConsolidated = e.IsConsolidated,
                    Topics = string.Join(", ", e.Topics),
                    AccessCount = e.AccessCount
                });
            if (FindName("MemoryCountLabel") is System.Windows.Controls.TextBlock lbl)
                lbl.Text = $"{_entries.Count} ricordi";
        });
    }

    private async Task LoadStatsAsync()
    {
        var stats = await _memory.GetStatsAsync();
        var graphCount = await _graph.GetNodeCountAsync();
        var reflStats = _reflection.GetStats();

        await Dispatcher.InvokeAsync(() =>
        {
            void Set(string n, string v) { if (FindName(n) is System.Windows.Controls.TextBlock l) l.Text = v; }
            Set("StatsTotalLabel", stats.TotalEntries.ToString("N0"));
            Set("StatsConsolidatedLabel", stats.ConsolidatedCount.ToString("N0"));
            Set("StatsEpisodicLabel", stats.EpisodicCount.ToString("N0"));
            Set("StatsSemanticLabel", stats.SemanticCount.ToString("N0"));
            Set("StatsWorkingLabel", stats.WorkingMemorySize.ToString());
            Set("StatsAvgImpLabel", stats.AvgImportance.ToString("F3"));
            Set("StatsGraphLabel", graphCount.ToString("N0"));
            Set("StatsInsightsLabel", reflStats.TotalInsights.ToString("N0"));
            Set("StatsIndexLabel", _semantic.IndexSize.ToString("N0"));
        });
    }

    private async void SearchButton_Click(object sender, RoutedEventArgs e)
    {
        var query = (FindName("SearchBox") as System.Windows.Controls.TextBox)?.Text?.Trim();
        await LoadRecentMemoriesAsync(query ?? "");
    }

    private async void TriggerReflectionButton_Click(object sender, RoutedEventArgs e)
    {
        if (FindName("ReflectionStatusLabel") is System.Windows.Controls.TextBlock lbl)
            lbl.Text = "⏳ Riflessione in corso...";
        var insights = await _reflection.ReflectAsync();
        if (FindName("ReflectionStatusLabel") is System.Windows.Controls.TextBlock lbl2)
            lbl2.Text = $"✅ {insights.Count} insights generati";
        await LoadInsightsAsync();
    }
}
