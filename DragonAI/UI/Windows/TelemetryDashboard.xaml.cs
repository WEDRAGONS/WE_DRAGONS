namespace DragonAI.UI.Windows;

public partial class TelemetryDashboard : Window
{
    private readonly TelemetryService _tel;
    private readonly DragonBrainOS _brain;
    private readonly ConfidenceEngine _confidence;
    private readonly HallucinationDetector _hallucination;
    private readonly SelfHealingEngine _selfHealing;
    private readonly ObservableCollection<MetricRowVM> _metricRows = new();

    public TelemetryDashboard()
    {
        InitializeComponent();
        _tel = App.Services.GetRequiredService<TelemetryService>();
        _brain = App.Services.GetRequiredService<DragonBrainOS>();
        _confidence = App.Services.GetRequiredService<ConfidenceEngine>();
        _hallucination = App.Services.GetRequiredService<HallucinationDetector>();
        _selfHealing = App.Services.GetRequiredService<SelfHealingEngine>();
        MetricsGrid.ItemsSource = _metricRows;
        Loaded += async (_, __) => await RefreshAsync();
    }

    private void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = Path.Combine(PathHelper.GetExportsDir(), $"telemetry_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            var metrics = _tel.GetAll();
            var csv = "Provider,Chiamate,LatenzaMediaMs,SuccessRate,Token\n" +
                string.Join("\n", metrics.Select(kv =>
                    $"{kv.Key},{kv.Value.TotalCalls},{kv.Value.AvgLatencyMs:F1},{kv.Value.SuccessRate:F1}%,{kv.Value.TotalTokens}"));
            File.WriteAllText(path, csv);
            MessageBox.Show($"Esportato: {path}", "Export CSV", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show($"Errore: {ex.Message}", "Export fallito", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private async Task RefreshAsync()
    {
        await Dispatcher.InvokeAsync(() =>
        {
            _metricRows.Clear();
            var metrics = _tel.GetAll();
            foreach (var kv in metrics.OrderByDescending(m => m.Value.TotalCalls).Take(30))
            {
                _metricRows.Add(new MetricRowVM
                {
                    Name = kv.Key,
                    AvgMs = $"{kv.Value.AvgLatencyMs:F1}ms",
                    SuccessRate = $"{kv.Value.SuccessRate:F1}%",
                    TotalCalls = kv.Value.TotalCalls.ToString("N0"),
                    Tokens = kv.Value.TotalTokens.ToString("N0"),
                    SuccessColor = kv.Value.SuccessRate >= 90
                        ? System.Windows.Media.Brushes.LimeGreen
                        : kv.Value.SuccessRate >= 70 ? System.Windows.Media.Brushes.Orange
                        : System.Windows.Media.Brushes.Crimson
                });
            }

            var brainStatus = _brain.GetStatus();
            var halluStats = _hallucination.GetStats();
            var confStats = _confidence.GetStats();
            var healStats = _selfHealing.GetStats();
            UpdateSummaryCards(brainStatus, halluStats, confStats, healStats);
            UpdateLogPanel();
        });
    }

    private void ResetMetrics_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("Reset tutte le metriche?", "Conferma", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
        {
            _tel.Reset();
            _ = RefreshAsync();
        }
    }

    private void UpdateLogPanel()
    {
        var recentLogs = App.Services.GetRequiredService<LoggingService>().GetRecent(50);
        if (FindName("LogListBox") is System.Windows.Controls.ListBox lb)
            lb.ItemsSource = recentLogs.Select(l => l.Formatted).Reverse().ToList();
    }

    private void UpdateSummaryCards(BrainOSStatus brain, HallucinationStats halluc, ConfidenceStats conf, SelfHealingStats heal)
    {
        void Set(string name, string value)
        {
            if (FindName(name) is System.Windows.Controls.TextBlock lbl) lbl.Text = value;
        }
        Set("TotalRequestsLabel", brain.TotalRequests.ToString("N0"));
        Set("CacheHitLabel", brain.CacheHitRate.ToString("P1"));
        Set("AvgLatencyLabel", $"{brain.AvgLatencyMs:F1}ms");
        Set("HalluDetectedLabel", halluc.HallucinationsFound.ToString("N0"));
        Set("HalluRateLabel", halluc.DetectionRate.ToString("P1"));
        Set("ConfAvgLabel", conf.AvgScore.ToString("F3"));
        Set("HealSuccessLabel", heal.SuccessRate.ToString("P1"));
        Set("HealCountLabel", heal.TotalHealing.ToString("N0"));
    }
}
