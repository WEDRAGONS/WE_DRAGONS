namespace DragonAI.UI.Windows;

public partial class SettingsWindow : Window
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly NotificationService _notify;
    private DragonConfig _tempCfg = new();

    public SettingsWindow()
    {
        InitializeComponent();
        _cfg = App.Services.GetRequiredService<DragonConfig>();
        _log = App.Services.GetRequiredService<LoggingService>();
        _notify = App.Services.GetRequiredService<NotificationService>();
        Loaded += OnLoaded;
    }

    private void BindConfigToUI()
    {
        void SetText(string n, string v) { if (FindName(n) is System.Windows.Controls.TextBox t) t.Text = v; }
        void SetCheck(string n, bool v) { if (FindName(n) is System.Windows.Controls.CheckBox c) c.IsChecked = v; }
        void SetSlider(string n, double v) { if (FindName(n) is System.Windows.Controls.Slider s) s.Value = v; }
        void SetCombo(string n, string v) { if (FindName(n) is System.Windows.Controls.ComboBox c) c.Text = v; }

        // AI
        SetText("OllamaUrlBox", _tempCfg.OllamaUrl);
        SetText("BrainModelBox", _tempCfg.BrainModel);
        SetText("CodingModelBox", _tempCfg.CodingModel);
        SetText("VisionModelBox", _tempCfg.VisionModel);
        SetText("EmbeddingModelBox", _tempCfg.EmbeddingModel);
        SetText("OpenAIKeyBox", _tempCfg.OpenAIKey);
        SetText("ClaudeKeyBox", _tempCfg.ClaudeKey);
        SetText("DeepSeekKeyBox", _tempCfg.DeepSeekKey);
        SetText("GrokKeyBox", _tempCfg.GrokKey);
        SetText("GeminiKeyBox", _tempCfg.GeminiKey);
        SetText("GoogleVisionKeyBox", _tempCfg.GoogleVisionApiKey);
        SetSlider("TempSlider", _tempCfg.BrainTemperature);
        SetText("MaxTokensBox", _tempCfg.BrainMaxTokens.ToString());

        // Memory
        SetCheck("EnableSemanticCheck", _tempCfg.EnableSemanticMemory);
        SetCheck("EnableReflectionCheck", _tempCfg.EnableMemoryReflection);
        SetText("ReflectionIntervalBox", _tempCfg.ReflectionIntervalMinutes.ToString());
        SetText("MaxMemoryBox", _tempCfg.MaxMemoryEntries.ToString());
        SetText("ContextWindowBox", _tempCfg.ContextWindowSize.ToString());

        // Agent
        SetCheck("EnableAgentCheck", _tempCfg.EnableAgentLoop);
        SetCheck("EnableHallucinationCheck", _tempCfg.EnableHallucinationDetection);
        SetCheck("EnableTotCheck", _tempCfg.EnableTreeOfThought);
        SetText("MaxStepsBox", _tempCfg.MaxAgentSteps.ToString());
        SetCheck("EnableSelfHealingCheck", _tempCfg.EnableSelfHealing);
        SetCheck("EnableEthicsCheck", _tempCfg.EnableEthicsGuard);

        // Autonomy
        SetCheck("EnableAutonomyCheck", _tempCfg.EnableFullAutonomy360);
        SetCheck("EnableMultiAgentCheck", _tempCfg.EnableMultiAgent);
        SetText("MaxParallelAgentsBox", _tempCfg.MaxParallelAgents.ToString());

        // Execution
        SetCheck("EnableCmdCheck", _tempCfg.EnableCmdExecution);
        SetCheck("EnableBrowserCheck", _tempCfg.EnableBrowser);
        SetCheck("EnableCodeCheck", _tempCfg.EnableCodeExecution);
        SetText("WorkDirBox", _tempCfg.WorkingDirectory);

        // UI
        SetCheck("EnableAnimationsCheck", _tempCfg.EnableAnimations);
        SetCheck("EnableMarkdownCheck", _tempCfg.EnableMarkdownRendering);
        SetCheck("ShowThinkingCheck", _tempCfg.ShowThinkingSteps);
        SetCombo("ThemeCombo", _tempCfg.Theme);
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) { DialogResult = false; Close(); }

    private void CollectConfigFromUI()
    {
        string GetText(string n) => (FindName(n) as System.Windows.Controls.TextBox)?.Text?.Trim() ?? "";
        bool GetCheck(string n) => (FindName(n) as System.Windows.Controls.CheckBox)?.IsChecked == true;
        double GetSlider(string n) => (FindName(n) as System.Windows.Controls.Slider)?.Value ?? 0;

        _cfg.OllamaUrl = GetText("OllamaUrlBox").Or(_cfg.OllamaUrl);
        _cfg.BrainModel = GetText("BrainModelBox").Or(_cfg.BrainModel);
        _cfg.CodingModel = GetText("CodingModelBox").Or(_cfg.CodingModel);
        _cfg.VisionModel = GetText("VisionModelBox").Or(_cfg.VisionModel);
        _cfg.OpenAIKey = GetText("OpenAIKeyBox").Or(_cfg.OpenAIKey);
        _cfg.ClaudeKey = GetText("ClaudeKeyBox").Or(_cfg.ClaudeKey);
        _cfg.DeepSeekKey = GetText("DeepSeekKeyBox").Or(_cfg.DeepSeekKey);
        _cfg.GrokKey = GetText("GrokKeyBox").Or(_cfg.GrokKey);
        _cfg.GeminiKey = GetText("GeminiKeyBox").Or(_cfg.GeminiKey);
        _cfg.GoogleVisionApiKey = GetText("GoogleVisionKeyBox").Or(_cfg.GoogleVisionApiKey);
        _cfg.EmbeddingModel = GetText("EmbeddingModelBox").Or(_cfg.EmbeddingModel);
        _cfg.BrainTemperature = (float)GetSlider("TempSlider");
        if (int.TryParse(GetText("MaxTokensBox"), out int mt)) _cfg.BrainMaxTokens = mt;
        _cfg.EnableSemanticMemory = GetCheck("EnableSemanticCheck");
        _cfg.EnableMemoryReflection = GetCheck("EnableReflectionCheck");
        if (int.TryParse(GetText("ReflectionIntervalBox"), out int ri)) _cfg.ReflectionIntervalMinutes = ri;
        _cfg.EnableAgentLoop = GetCheck("EnableAgentCheck");
        _cfg.EnableHallucinationDetection = GetCheck("EnableHallucinationCheck");
        _cfg.EnableTreeOfThought = GetCheck("EnableTotCheck");
        if (int.TryParse(GetText("MaxStepsBox"), out int ms)) _cfg.MaxAgentSteps = ms;
        _cfg.EnableSelfHealing = GetCheck("EnableSelfHealingCheck");
        _cfg.EnableEthicsGuard = GetCheck("EnableEthicsCheck");
        _cfg.EnableFullAutonomy360 = GetCheck("EnableAutonomyCheck");
        _cfg.EnableMultiAgent = GetCheck("EnableMultiAgentCheck");
        if (int.TryParse(GetText("MaxParallelAgentsBox"), out int pa)) _cfg.MaxParallelAgents = pa;
        _cfg.EnableCmdExecution = GetCheck("EnableCmdCheck");
        _cfg.EnableBrowser = GetCheck("EnableBrowserCheck");
        _cfg.EnableCodeExecution = GetCheck("EnableCodeCheck");
        _cfg.WorkingDirectory = GetText("WorkDirBox");
        _cfg.EnableAnimations = GetCheck("EnableAnimationsCheck");
        _cfg.EnableMarkdownRendering = GetCheck("EnableMarkdownCheck");
        _cfg.ShowThinkingSteps = GetCheck("ShowThinkingCheck");
    }


    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Copia config in temp per edit non-distruttivo
        _tempCfg = System.Text.Json.JsonSerializer.Deserialize<DragonConfig>(
            System.Text.Json.JsonSerializer.Serialize(_cfg)) ?? new DragonConfig();

        BindConfigToUI();
    }

    private void ResetDefaultsButton_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("Reset alle impostazioni predefinite?", "Conferma",
            MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
        {
            _tempCfg = new DragonConfig();
            BindConfigToUI();
            _notify.Notify("Settings", "Valori predefiniti ripristinati", NotificationType.Info);
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        CollectConfigFromUI();
        SaveConfigToDisk();
        _notify.NotifySuccess("Impostazioni", "Salvate! Riavvia per applicare alcune modifiche.");
        DialogResult = true;
        Close();
    }

    private void SaveConfigToDisk()
    {
        var path = PathHelper.GetConfigPath();
        var json = System.Text.Json.JsonSerializer.Serialize(_cfg,
            new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json);
        _log.Info("[Settings] Config salvata su disco");
    }

    private void TestOllamaButton_Click(object sender, RoutedEventArgs e)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(5) };
                var res = await http.GetAsync($"{_cfg.OllamaUrl}/api/tags");
                Dispatcher.Invoke(() => MessageBox.Show(
                    res.IsSuccessStatusCode ? "✅ Ollama raggiungibile!" : $"❌ HTTP {res.StatusCode}",
                    "Test Ollama", MessageBoxButton.OK,
                    res.IsSuccessStatusCode ? MessageBoxImage.Information : MessageBoxImage.Warning));
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() => MessageBox.Show($"❌ Connessione fallita: {ex.Message}",
                    "Test Ollama", MessageBoxButton.OK, MessageBoxImage.Error));
            }
        });
    }
}
