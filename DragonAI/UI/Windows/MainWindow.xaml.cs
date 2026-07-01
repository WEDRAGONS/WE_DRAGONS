namespace DragonAI.UI.Windows;

public partial class MainWindow : Window
{
    private readonly DragonOrchestrator _orchestrator;
    private readonly ChatTitler _titler;
    private readonly RealtimeVisionService _realtimeVision;
    private readonly SessionManager _sessions;
    private readonly TelemetryService _tel;
    private readonly NotificationService _notify;
    private readonly CognitiveMemory _mem;
    private readonly ObjectiveTracker _obj;
    private readonly FullAutonomousAgent _fullAgent;

    private readonly ObservableCollection<ChatMessageVM> _messages = new();
    private readonly List<Attachment> _pendingAttachments = new();
    private DragonSession? _currentSession;
    private DispatcherTimer? _statusTimer;
    private bool _titled;

    public MainWindow()
    {
        InitializeComponent();
        _orchestrator   = App.Services.GetRequiredService<DragonOrchestrator>();
        _titler         = App.Services.GetRequiredService<ChatTitler>();
        _realtimeVision = App.Services.GetRequiredService<RealtimeVisionService>();
        _sessions       = App.Services.GetRequiredService<SessionManager>();
        _tel            = App.Services.GetRequiredService<TelemetryService>();
        _notify         = App.Services.GetRequiredService<NotificationService>();
        _mem            = App.Services.GetRequiredService<CognitiveMemory>();
        _obj            = App.Services.GetRequiredService<ObjectiveTracker>();
        _fullAgent      = App.Services.GetRequiredService<FullAutonomousAgent>();

        ChatItems.ItemsSource = _messages;

        _notify.OnNotify += n => Dispatcher.Invoke(() =>
        {
            NotifList.Items.Insert(0, $"{Emoji(n.Type)} {n.Title}: {n.Message}");
            ShowToast(n.Title, n.Message, n.Type);
        });

        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        AnimateWindowIn();
        PulseStatusDot();
        SetupStatusTimer();

        await _sessions.LoadAllSessionsAsync();
        await _sessions.LoadAllChatsAsync();
        await _fullAgent.ResumePendingSessionsAsync();

        _currentSession = _sessions.GetOrCreateCurrent("Nuova conversazione");
        _realtimeVision.StartContinuous();

        // ripristina i messaggi della sessione corrente
        if (_currentSession.Messages.Any())
            foreach (var m in _currentSession.Messages.TakeLast(50))
                _messages.Add(ToVM(m));
        else
            AddSystem("Ciao Cateno. Sistema pronto, memoria cognitiva attiva. Scrivi \"Dragon\" e partiamo.");

        await RefreshObjectivesAsync();
        RefreshChatHistory();
        RefreshStats();
    }

    // ══════════════════════════ INVIO / PIPELINE ══════════════════════════
    private async void Send_Click(object s, RoutedEventArgs e) => await HandleSendAsync();
    private void Input_KeyDown(object s, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0)
        {
            e.Handled = true;
            _ = HandleSendAsync();
        }
    }

    private async Task HandleSendAsync()
    {
        var text = InputBox.Text?.Trim() ?? "";
        if (string.IsNullOrEmpty(text) && _pendingAttachments.Count == 0) return;

        // comandi slash
        if (text.StartsWith("/")) { InputBox.Clear(); await HandleCommandAsync(text); return; }

        _currentSession ??= _sessions.GetOrCreateCurrent("Nuova conversazione");

        if (!string.IsNullOrEmpty(text))
        {
            _messages.Add(new ChatMessageVM { Role = "user", Content = text });
            var userMsg = new ChatMessage(Guid.NewGuid().ToString("N"), _currentSession.Id, "user", text, DateTime.Now);
            _sessions.AddMessage(_currentSession.Id, userMsg);
        }

        var attachments = _pendingAttachments.ToList();
        _pendingAttachments.Clear();
        InputBox.Clear();
        ScrollToBottom();

        SetProcessing(true);
        AddTyping();
        try
        {
            var reply = await _orchestrator.HandleAsync(text, attachments);
            RemoveTyping();

            if (reply.Handled)
            {
                var vm = new ChatMessageVM
                {
                    Role = "assistant",
                    Content = string.IsNullOrWhiteSpace(reply.Text) ? "(nessuna risposta)" : reply.Text,
                    ToolsText = reply.ToolsUsed.Count > 0 ? "⚙ " + string.Join(" · ", reply.ToolsUsed) : ""
                };
                _messages.Add(vm);

                var aiMsg = new ChatMessage(Guid.NewGuid().ToString("N"), _currentSession.Id, "assistant", reply.Text, DateTime.Now);
                _sessions.AddMessage(_currentSession.Id, aiMsg);

                await EnsureTitleAsync(text);
                await _mem.StoreMemoryAsync($"User: {text}\nDragon: {reply.Text}", "assistant");
            }
            ModeText.Text = _orchestrator.IsActive ? "Dragon attivo" : "Chat";
            StatusText.Text = reply.ConversationEnded ? "Pronto" : (_orchestrator.IsActive ? "In ascolto" : "Pronto");
        }
        catch (Exception ex)
        {
            RemoveTyping();
            AddSystem($"❌ Errore: {ex.Message}");
        }
        finally
        {
            SetProcessing(false);
            RefreshChatHistory();
            RefreshStats();
            ScrollToBottom();
        }
    }

    // ══════════════════════════ COMANDI SLASH ══════════════════════════
    private async Task HandleCommandAsync(string command)
    {
        var parts = command[1..].Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var cmd = parts.Length > 0 ? parts[0].ToLowerInvariant() : "";
        var args = parts.Length > 1 ? parts[1] : "";
        switch (cmd)
        {
            case "nuova":
                NewChat();
                AddSystem("✨ Nuova conversazione avviata.");
                break;
            case "cancella":
                _messages.Clear();
                if (_currentSession != null) { _currentSession.Messages.Clear(); await _sessions.SaveAllSessionsAsync(); }
                AddSystem("🧹 Chat svuotata.");
                break;
            case "esporta":
                await ExportConversationAsync();
                break;
            case "aiuto":
            case "help":
                AddSystem("Comandi: /nuova · /cancella · /esporta · /aiuto. Per il resto scrivi normalmente: Dragon si attiva da solo se nomini \"Dragon\".");
                break;
            default:
                AddSystem($"Comando sconosciuto: /{cmd}");
                break;
        }
    }

    private async Task ExportConversationAsync()
    {
        if (_currentSession == null || _currentSession.Messages.Count == 0) { AddSystem("Nessun messaggio da esportare."); return; }
        try
        {
            var dir = PathHelper.GetExportsDir();
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, $"chat_{DateTime.Now:yyyyMMdd_HHmmss}.md");
            var sb = new StringBuilder();
            sb.AppendLine($"# Dragon AI — {_currentSession.Title}");
            sb.AppendLine($"*Esportato: {DateTime.Now:dd/MM/yyyy HH:mm}*\n");
            foreach (var m in _currentSession.Messages)
            {
                var who = m.Role switch { "user" => "👤 Tu", "assistant" => "🐉 Dragon", _ => "⚙️ Sistema" };
                sb.AppendLine($"\n---\n### {who} — {m.Timestamp:HH:mm}\n{m.Content}");
            }
            await File.WriteAllTextAsync(path, sb.ToString());
            AddSystem($"✅ Esportata in:\n{path}");
        }
        catch (Exception ex) { AddSystem($"❌ Export fallito: {ex.Message}"); }
    }

    // ══════════════════════════ ALLEGATI ══════════════════════════
    private void AttachFile_Click(object s, RoutedEventArgs e)  => PickAttachment("file",  "Tutti i file|*.*");
    private void AttachImage_Click(object s, RoutedEventArgs e) => PickAttachment("image", "Immagini|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp");
    private void AttachAudio_Click(object s, RoutedEventArgs e) => PickAttachment("file",  "Audio|*.mp3;*.wav;*.m4a;*.ogg;*.flac");

    private void PickAttachment(string type, string filter)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = filter + "|Tutti i file|*.*", Multiselect = true };
        if (dlg.ShowDialog() != true) return;
        foreach (var path in dlg.FileNames)
        {
            var info = new FileInfo(path);
            _pendingAttachments.Add(new Attachment { Name = info.Name, Type = type, Path = path, Size = info.Length });
            AddSystem($"{(type == "image" ? "🖼" : "📎")} Allegato pronto: {info.Name}");
        }
    }

    // ══════════════════════════ TITOLO / CRONOLOGIA ══════════════════════════
    private void ChatTitle_LostFocus(object s, RoutedEventArgs e)
    {
        if (_currentSession != null) { _currentSession.Title = ChatTitleBox.Text; RefreshChatHistory(); }
    }

    private async Task EnsureTitleAsync(string firstUserMessage)
    {
        if (_titled || string.IsNullOrWhiteSpace(firstUserMessage)) return;
        _titled = true;
        try
        {
            var (title, subtitle) = await _titler.GenerateAsync(firstUserMessage);
            ChatTitleBox.Text = title;
            ChatSubtitle.Text = subtitle;
            if (_currentSession != null) _currentSession.Title = title;
            RefreshChatHistory();
        }
        catch { }
    }

    private void RefreshChatHistory()
    {
        try { ChatHistoryList.ItemsSource = DragonChatHistory.Build(_sessions.GetAllChats()); }
        catch { }
    }

    private async Task RefreshObjectivesAsync()
    {
        try { ObjList.ItemsSource = (await _obj.GetActiveAsync()).Select(o => o.ToString()).ToList(); }
        catch { }
    }

    // ══════════════════════════ NAVIGAZIONE ══════════════════════════
    private void NewChat_Click(object s, RoutedEventArgs e) => NewChat();
    private void NewChat()
    {
        _messages.Clear();
        _pendingAttachments.Clear();
        _titled = false;
        _currentSession = _sessions.CreateChatSession("Nuova conversazione");
        ChatTitleBox.Text = "Nuova conversazione";
        ChatSubtitle.Text = "Dragon assegnerà titolo e riassunto…";
        ModeText.Text = "Chat";
        RefreshChatHistory();
    }
    private void ToolExplorer_Click(object s, RoutedEventArgs e) => Open<ToolExplorerWindow>();
    private void Telemetry_Click(object s, RoutedEventArgs e)    => Open<TelemetryDashboard>();
    private void Memory_Click(object s, RoutedEventArgs e)       => Open<MemoryViewerWindow>();
    private void Settings_Click(object s, RoutedEventArgs e)     => App.Services.GetRequiredService<SettingsWindow>().ShowDialog();
    private static void Open<T>() where T : Window => App.Services.GetRequiredService<T>().Show();

    private void Window_MouseLeftButtonDown(object s, MouseButtonEventArgs e)
    { if (e.ChangedButton == MouseButton.Left) DragMove(); }

    // ══════════════════════════ CHAT UI ══════════════════════════
    private ChatMessageVM ToVM(ChatMessage m) => new() { Id = m.Id, Role = m.Role, Content = m.Content, Timestamp = m.Timestamp.ToString("HH:mm") };
    private void AddSystem(string text) => _messages.Add(new ChatMessageVM { Role = "system", Content = text });

    private void AddTyping()
    {
        _messages.Add(new ChatMessageVM { Id = "__typing__", Role = "assistant", IsTyping = true, Content = "• • •" });
        ScrollToBottom();
    }
    private void RemoveTyping()
    {
        var t = _messages.FirstOrDefault(m => m.IsTyping);
        if (t != null) _messages.Remove(t);
    }
    private void ScrollToBottom() => Dispatcher.InvokeAsync(() => ChatScroll.ScrollToEnd());

    // ══════════════════════════ EFFETTI ══════════════════════════
    private void AnimateWindowIn()
    {
        Opacity = 0;
        var st = new ScaleTransform(0.98, 0.98);
        RenderTransformOrigin = new Point(0.5, 0.5);
        RenderTransform = st;
        var dur = TimeSpan.FromMilliseconds(350);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, dur));
        st.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.98, 1, dur) { EasingFunction = ease });
        st.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.98, 1, dur) { EasingFunction = ease });
    }

    private void PulseStatusDot()
    {
        var anim = new DoubleAnimation(1.0, 0.35, TimeSpan.FromSeconds(1.1))
        { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() };
        StatusDot.BeginAnimation(OpacityProperty, anim);
    }

    private void SetProcessing(bool on)
    {
        StatusText.Text = on ? "Elaboro…" : (_orchestrator.IsActive ? "In ascolto" : "Pronto");
        StatusDot.Fill = on
            ? (SolidColorBrush)new BrushConverter().ConvertFromString("#FF6B35")!
            : (SolidColorBrush)new BrushConverter().ConvertFromString("#00F5A0")!;
    }

    private void ShowToast(string title, string message, NotificationType type)
    {
        var accent = type switch
        {
            NotificationType.Success => "#00F5A0",
            NotificationType.Error => "#F72585",
            NotificationType.Warning => "#FF6B35",
            NotificationType.OpenClaw => "#00E5FF",
            _ => "#7C3AED"
        };
        var border = new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 8),
            Background = (SolidColorBrush)new BrushConverter().ConvertFromString("#EE12121E")!,
            BorderBrush = (SolidColorBrush)new BrushConverter().ConvertFromString(accent)!,
            BorderThickness = new Thickness(1),
            MaxWidth = 320,
            Opacity = 0
        };
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 12,
            Foreground = (SolidColorBrush)new BrushConverter().ConvertFromString(accent)! });
        sp.Children.Add(new TextBlock { Text = message, FontSize = 11, TextWrapping = TextWrapping.Wrap,
            Foreground = Brushes.White, Margin = new Thickness(0, 2, 0, 0) });
        border.Child = sp;
        ToastHost.Children.Insert(0, border);

        border.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.2) };
        timer.Tick += (_, __) =>
        {
            timer.Stop();
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(250));
            fade.Completed += (_, ___) => ToastHost.Children.Remove(border);
            border.BeginAnimation(OpacityProperty, fade);
        };
        timer.Start();
    }

    // ══════════════════════════ STATO / TELEMETRIA ══════════════════════════
    private void SetupStatusTimer()
    {
        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        _statusTimer.Tick += (_, __) => RefreshStats();
        _statusTimer.Start();
    }

    private void RefreshStats()
    {
        try
        {
            var metrics = _tel.GetAll().Values;
            LatText.Text = $"{(metrics.Any() ? metrics.Average(m => m.AvgLatencyMs) : 0):F0} ms";
            CostText.Text = $"${metrics.Sum(m => m.TotalCostUsd):F4}";
            MemText.Text = $"{GC.GetTotalMemory(false) / 1024 / 1024} MB";
        }
        catch { }
    }

    private static string Emoji(NotificationType t) => t switch
    {
        NotificationType.Success => "✅", NotificationType.Error => "❌", NotificationType.Warning => "⚠️",
        NotificationType.OpenClaw => "🦾", NotificationType.Fallback => "🔄", NotificationType.Progress => "⏳", _ => "ℹ️"
    };
}
