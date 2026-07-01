// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.UI.Windows;

public partial class AgentDebugWindow : Window
{
    private readonly AgentLoop _agentLoop;
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly ObservableCollection<AgentStepVM> _steps = new();
    private CancellationTokenSource? _cts;

    public AgentDebugWindow(AgentLoop agentLoop, DragonConfig cfg, LoggingService log)
    {
        _agentLoop = agentLoop; _cfg = cfg; _log = log;
        InitializeComponent();
        Closing += (_, _) => _cts?.Cancel();
    }

    private async void RunDebug_Click(object sender, RoutedEventArgs e)
    {
        var goal = (FindName("DebugGoalBox") as System.Windows.Controls.TextBox)?.Text?.Trim();
        if (string.IsNullOrEmpty(goal)) return;

        _steps.Clear();
        _cts = new CancellationTokenSource();
        SetRunning(true);

        try
        {
            var context = "Modalità debug attiva — mostra tutti gli step";
            await foreach (var step in _agentLoop.ExecuteAsync(goal, context, _cts.Token))
            {
                await Dispatcher.InvokeAsync(() =>
                {
                    _steps.Add(new AgentStepVM
                    {
                        StepNum = step.StepNumber,
                        Type = step.Type,
                        Status = step.Status,
                        StatusEmoji = GetStepEmoji(step.Status),
                        Output = step.Output[..Math.Min(300, step.Output.Length)],
                        Confidence = $"{step.Confidence:F3}",
                        Duration = step.Duration?.TotalMilliseconds.ToString("F0") + "ms" ?? "...",
                        ToolUsed = step.ToolUsed ?? "",
                        IsVerified = step.IsVerified,
                        RiskLevel = step.RiskLevel.ToString(),
                        RetryCount = step.RetryCount,
                        HasThinking = step.ThinkingSteps.Any()
                    });

                    if (FindName("StepListView") is System.Windows.Controls.ListView lv)
                        lv.ScrollIntoView(_steps.Last());
                });

                if (step.Status == "complete") break;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _log.Error("[AgentDebug] Errore", ex); }
        finally { SetRunning(false); }
    }

    private void CancelDebug_Click(object sender, RoutedEventArgs e) => _cts?.Cancel();

    private void ClearSteps_Click(object sender, RoutedEventArgs e) => _steps.Clear();

    private async void ExportSteps_Click(object sender, RoutedEventArgs e)
    {
        var path = Path.Combine(PathHelper.GetExportsDir(),
            $"agent_debug_{DateTime.Now:yyyyMMdd_HHmmss}.json");
        var json = System.Text.Json.JsonSerializer.Serialize(_steps.ToList(),
            new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(path, json);
        MessageBox.Show($"Esportato: {path}", "Export", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void SetRunning(bool running)
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (FindName("RunDebugButton") is System.Windows.Controls.Button rb) rb.IsEnabled = !running;
            if (FindName("CancelDebugButton") is System.Windows.Controls.Button cb) cb.IsEnabled = running;
            if (FindName("StepCountLabel") is System.Windows.Controls.Label sl) sl.Content = $"{_steps.Count} step";
        });
    }

    private static string GetStepEmoji(string status) => status switch
    {
        "success" => "✅", "error" => "❌", "healed" => "🔧",
        "running" => "⚡", "rejected" => "🚫", "waiting" => "⏳",
        "complete" => "🎯", "blocked" => "🔴", _ => "•"
    };

    private void InitializeComponent() { }
}

public class AgentStepVM
{
    public int StepNum { get; set; }
    public string Type { get; set; } = "";
    public string Status { get; set; } = "";
    public string StatusEmoji { get; set; } = "";
    public string Output { get; set; } = "";
    public string Confidence { get; set; } = "";
    public string Duration { get; set; } = "";
    public string ToolUsed { get; set; } = "";
    public bool IsVerified { get; set; }
    public string RiskLevel { get; set; } = "";
    public int RetryCount { get; set; }
    public bool HasThinking { get; set; }
    public string VerifiedIcon => IsVerified ? "✅" : "❓";
}
