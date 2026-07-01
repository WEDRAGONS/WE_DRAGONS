namespace DragonAI.UI.Windows;

public partial class AutonomyDashboard : Window
{
    private readonly AgentLoop _agentLoop;
    private readonly AutonomyEngine _autonomy;
    private readonly SessionManager _sessions;
    private readonly ObjectiveTracker _objectives;
    private readonly LoggingService _log;
    private CancellationTokenSource? _runCts;
    private readonly ObservableCollection<TaskDashboardVM> _tasks = new();
    private readonly ObservableCollection<ObjectiveVM> _objectivesList = new();

    public AutonomyDashboard()
    {
        InitializeComponent();
        _agentLoop = App.Services.GetRequiredService<AgentLoop>();
        _autonomy = App.Services.GetRequiredService<AutonomyEngine>();
        _sessions = App.Services.GetRequiredService<SessionManager>();
        _objectives = App.Services.GetRequiredService<ObjectiveTracker>();
        _log = App.Services.GetRequiredService<LoggingService>();
        TasksList.ItemsSource = _tasks;
        ObjectivesList.ItemsSource = _objectivesList;
        Loaded += async (_, __) => await RefreshAsync();
    }

    private void StopAgentLoop_Click(object sender, RoutedEventArgs e)
    {
        _runCts?.Cancel();
        AddLog("⏹️ Stop richiesto");
    }

    private void AddLog(string message)
    {
        Dispatcher.InvokeAsync(() =>
        {
            LogItems?.Items.Add($"[{DateTime.Now:HH:mm:ss}] {message}");
            if (LogItems?.Items.Count > 200) LogItems.Items.RemoveAt(0);
            LogItems?.ScrollIntoView(LogItems.Items[^1]);
        });
    }

    private async Task<string> BuildContextAsync()
    {
        var sessions = _sessions.GetAll();
        if (!sessions.Any()) return "";
        var latest = sessions.First();
        return string.Join("\n", latest.Actions.TakeLast(5).Select(a => $"{a.Description}: {a.Output[..Math.Min(100, a.Output.Length)]}"));
    }

    private static string GetTaskEmoji(string status) => status switch
    {
        "running" => "⚡", "completed" => "✅", "failed" => "❌",
        "paused" => "⏸️", "cancelled" => "🚫", "starting" => "🔄", _ => "•"
    };


    private async Task RefreshAsync()
    {
        await Dispatcher.InvokeAsync(async () =>
        {
            // Tasks attivi
            var activeTasks = _autonomy.GetAllTasks();
            _tasks.Clear();
            foreach (var t in activeTasks.OrderByDescending(x => x.StartedAt).Take(20))
                _tasks.Add(new TaskDashboardVM
                {
                    Id = t.Id,
                    GoalPreview = t.Goal[..Math.Min(60, t.Goal.Length)],
                    Status = t.Status,
                    StatusEmoji = GetTaskEmoji(t.Status),
                    StartedAt = t.StartedAt.ToString("HH:mm:ss"),
                    Duration = (DateTime.Now - t.StartedAt).ToString(@"hh\:mm\:ss"),
                    Progress = t.Progress,
                    Priority = t.Priority
                });

            // Obiettivi
            var objs = await _objectives.GetActiveAsync();
            _objectivesList.Clear();
            foreach (var o in objs)
                _objectivesList.Add(new ObjectiveVM
                {
                    Id = o.Id, Description = o.Description,
                    Status = o.StatusEmoji, Progress = o.Progress,
                    Priority = o.Priority,
                    ProgressPercent = $"{o.Progress:P0}"
                });

            // Stats header
            var stats = await _objectives.GetStatsAsync();
            UpdateStatsHeader(activeTasks.Count(t => t.Status == "running"), stats);
        });
    }

    private async void RunAgentLoop_Click(object sender, RoutedEventArgs e)
    {
        var goal = GoalInputBox?.Text?.Trim();
        if (string.IsNullOrEmpty(goal)) return;
        GoalInputBox!.Text = "";

        _runCts = new CancellationTokenSource();
        SetRunningState(true);
        AddLog($"🔄 AgentLoop avviato: {goal}");

        try
        {
            var context = await BuildContextAsync();
            await foreach (var step in _agentLoop.ExecuteAsync(goal, context, _runCts.Token))
            {
                AddLog($"[{step.Type}][{step.Status}] {step.Output[..Math.Min(100, step.Output.Length)]}");
                if (step.Status == "complete") { AddLog($"✅ Completato: {step.Output[..Math.Min(200, step.Output.Length)]}"); break; }
            }
        }
        catch (OperationCanceledException) { AddLog("⏹️ AgentLoop cancellato"); }
        catch (Exception ex) { AddLog($"❌ Errore: {ex.Message}"); }
        finally { SetRunningState(false); _runCts?.Dispose(); }
    }

    private void SetRunningState(bool running)
    {
        Dispatcher.InvokeAsync(() =>
        {
            RunButton.IsEnabled = !running;
            StopButton.IsEnabled = running;
        });
    }

    private async void StartNewTask_Click(object sender, RoutedEventArgs e)
    {
        var goalText = GoalInputBox?.Text?.Trim();
        if (string.IsNullOrEmpty(goalText)) return;

        GoalInputBox!.Text = "";
        _log.Info($"[AutonomyDashboard] Avvio task: {goalText}");

        var taskId = await _autonomy.StartTaskAsync(goalText, "");
        AddLog($"🤖 Task avviato [{taskId}]: {goalText}");
    }

    private void StopTask_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string taskId)
        {
            _autonomy.CancelTask(taskId);
            AddLog($"⏹️ Task {taskId} cancellato");
        }
    }

    private void UpdateStatsHeader(int activeCount, ObjectiveStats stats)
    {
        if (ActiveCountLabel != null) ActiveCountLabel.Content = $"{activeCount}";
        if (CompletedCountLabel != null) CompletedCountLabel.Content = $"{stats.Completed}";
        if (CompletionRateLabel != null) CompletionRateLabel.Content = $"{stats.CompletionRate:P0}";
    }
}
