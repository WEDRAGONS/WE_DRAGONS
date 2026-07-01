using Serilog;
namespace DragonAI;
public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;
    public static readonly DateTime StartTime = DateTime.Now;
    public const string AppVersion = "2.1";
    private static readonly SemaphoreSlim _initLock = new(1, 1);
    private static ServiceCollection? _registeredServices; // per collegare OGNI componente al Cervello

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ConfigureSerilog();

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        var cfg = LoadConfig();
        var sc = new ServiceCollection();
        RegisterAllServices(sc, cfg);
        _registeredServices = sc;
        Services = sc.BuildServiceProvider();

        var main = Services.GetRequiredService<MainWindow>();
        main.Show();

        _ = InitializeBackgroundAsync();
    }

    private static DragonConfig LoadConfig()
    {
        var path = PathHelper.GetConfigPath();
        if (File.Exists(path))
        {
            try
            {
                var json = File.ReadAllText(path);
                return JsonSerializer.Deserialize<DragonConfig>(json) ?? new DragonConfig();
            }
            catch { return new DragonConfig(); }
        }
        return new DragonConfig();
    }

    private static void ConfigureSerilog()
    {
        var logDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DragonAI", "Logs");
        Directory.CreateDirectory(logDir);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
            .WriteTo.File(
                Path.Combine(logDir, "dragon-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff} {Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }

    // Inizializzazione differita: tutto ciò che può partire dopo che la finestra è già visibile,
    // così l'avvio dell'app non resta bloccato in attesa di sessioni/skill/sottosistemi del cervello.
    private static async Task InitializeBackgroundAsync()
    {
        await _initLock.WaitAsync();
        try
        {
            var log = Services.GetRequiredService<LoggingService>();
            var sessions = Services.GetRequiredService<SessionManager>();
            var registry = Services.GetRequiredService<ToolRegistry>();
            var browser = Services.GetRequiredService<PlaywrightBrowser>();
            var reflection = Services.GetRequiredService<MemoryReflectionEngine>();
            var health = Services.GetRequiredService<HealthMonitorService>();
            var cfg = Services.GetRequiredService<DragonConfig>();
            var events = Services.GetRequiredService<EventBusService>();

            log.Info("[App] Avvio inizializzazione background...");

            await sessions.LoadAllSessionsAsync();
            log.Info("[App] Sessioni caricate");

            if (cfg.AutoScanSkills)
            {
                await registry.ScanOpenClawAsync();
                log.Info("[App] ToolRegistry scansionato");
            }

            if (cfg.EnableBrowser)
            {
                await browser.InitializeAsync();
                log.Info("[App] Browser inizializzato");
            }

            reflection.Start();
            log.Info("[App] MemoryReflection avviato");

            health.Start();
            log.Info("[App] HealthMonitor avviato");

            var configWatcher = Services.GetRequiredService<ConfigWatcherService>();
            configWatcher.Start();

            var plugins = Services.GetRequiredService<PluginEngine>();
            await plugins.LoadAllAsync();
            log.Info($"[App] Plugin caricati: {plugins.Count}");

            // IL CERVELLO COGNITIVO UNIFICATO — il centro assoluto dell'ecosistema.
            // 1. Il sistema nervoso (DragonOrchestrator) si innesta sul Cervello;
            // 2. OGNI componente del progetto viene collegato alla mappa dell'ecosistema;
            // 3. il Cervello si risveglia: avvia i sottosistemi via direttive al sistema
            //    nervoso e accende la supervisione continua (anomalie, criticità,
            //    ottimizzazione autonoma, adattamento dinamico).
            var cervello = Services.GetRequiredService<UnifiedCognitiveBrain>();
            _ = Services.GetRequiredService<DragonOrchestrator>(); // innesta il sistema nervoso
            ConnectEcosystemToBrain(cervello, log);
            await cervello.AwakenAsync();
            log.Info($"[App] Cervello Cognitivo Unificato attivo: {cervello.Ecosystem.Count} componenti sotto controllo");

            if (cfg.EnableOllamaWarmup)
            {
                await Services.GetRequiredService<DragonBrainOS>().WarmupAsync();
                log.Info("[App] Ollama warmup completato");
            }

            events.Publish(AppEventType.Initialized, $"Dragon AI v{AppVersion} pronto");
            log.Info("[App] Inizializzazione completa in {ms}ms", (DateTime.Now - StartTime).TotalMilliseconds);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[App] Inizializzazione background fallita");
        }
        finally
        {
            _initLock.Release();
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  COLLEGAMENTO DELL'ECOSISTEMA AL CERVELLO — ogni modulo, agente, servizio,
    //  pipeline, memoria, sistema di visione, rete neurale, motore di
    //  ragionamento, automazione, interfaccia e risorsa hardware del progetto
    //  viene registrato nella mappa dell'ecosistema del Cervello Cognitivo
    //  Unificato, con una sonda che ne legge lo stato reale ad ogni battito.
    // ═══════════════════════════════════════════════════════════════════════
    private static void ConnectEcosystemToBrain(UnifiedCognitiveBrain cervello, LoggingService log)
    {
        if (_registeredServices == null) return;

        // 1) Tutti i componenti software registrati nel DI (singleton = organi permanenti).
        foreach (var descriptor in _registeredServices.Where(d => d.Lifetime == ServiceLifetime.Singleton))
        {
            var type = descriptor.ServiceType;
            if (type.FullName?.StartsWith("DragonAI") != true) continue;
            try
            {
                var instance = Services.GetService(type);
                cervello.Ecosystem.Register(type.Name, KindFromNamespace(type), BuildStatusProbe(instance));
            }
            catch (Exception ex)
            {
                cervello.Ecosystem.Register(type.Name, KindFromNamespace(type)).LastError = ex.Message;
                log.Warn($"[App] Componente '{type.Name}' registrato ma non risolvibile: {ex.Message}");
            }
        }

        // 2) Le interfacce (finestre WPF, transient): note al Cervello anche da spente.
        foreach (var descriptor in _registeredServices.Where(d => d.Lifetime == ServiceLifetime.Transient))
        {
            var type = descriptor.ServiceType;
            if (type.FullName?.StartsWith("DragonAI") == true)
                cervello.Ecosystem.Register(type.Name, ComponentKind.Interfaccia);
        }

        // 3) Le risorse hardware: sonde vive su processo, memoria, thread e disco.
        cervello.Ecosystem.Register("Hardware: RAM processo", ComponentKind.Hardware,
            () => $"{Process.GetCurrentProcess().WorkingSet64 / 1024 / 1024} MB");
        cervello.Ecosystem.Register("Hardware: CPU", ComponentKind.Hardware,
            () => $"{Environment.ProcessorCount} core, {Process.GetCurrentProcess().Threads.Count} thread");
        cervello.Ecosystem.Register("Hardware: disco dati", ComponentKind.Hardware,
            () => new DriveInfo(Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData))!)
                      .AvailableFreeSpace / 1024 / 1024 + " MB liberi");

        // 4) Il cervello locale (Ollama): l'organo esterno più critico.
        cervello.Ecosystem.Register("Ollama (modello locale)", ComponentKind.Nucleo, () =>
        {
            var st = Services.GetRequiredService<HealthMonitorService>().LastStatus;
            if (st == null) return "in attesa del primo controllo";
            if (!st.OllamaReachable) throw new InvalidOperationException("Ollama non raggiungibile");
            return "raggiungibile";
        });

        log.Info($"[App] Ecosistema collegato al Cervello: {cervello.Ecosystem.Count} componenti");
    }

    // La regione del cervello (namespace) determina la natura del componente.
    private static ComponentKind KindFromNamespace(Type t)
    {
        var ns = t.Namespace ?? "";
        if (ns.StartsWith("DragonAI.Brain.Nexo")) return ComponentKind.Memoria;
        if (ns.StartsWith("DragonAI.Brain.Obsidian")) return ComponentKind.Conoscenza;
        if (ns.StartsWith("DragonAI.Brain.Antigravity")) return ComponentKind.Esecuzione;
        if (ns.StartsWith("DragonAI.Brain.Executive")) return ComponentKind.Ragionamento;
        if (ns.StartsWith("DragonAI.Brain.Perception")) return ComponentKind.Percezione;
        if (ns.StartsWith("DragonAI.Brain.Neural")) return ComponentKind.Neurale;
        if (ns.StartsWith("DragonAI.Brain.Limbic")) return ComponentKind.Limbico;
        if (ns.StartsWith("DragonAI.Brain.Metacognition")) return ComponentKind.Metacognizione;
        if (ns.StartsWith("DragonAI.Brain.Autonomic")) return ComponentKind.Omeostasi;
        if (ns.StartsWith("DragonAI.Brain")) return ComponentKind.Nucleo;
        if (ns.StartsWith("DragonAI.UI")) return ComponentKind.Interfaccia;
        if (ns.StartsWith("DragonAI.Services") || ns.StartsWith("DragonAI.Core")) return ComponentKind.Servizio;
        return ComponentKind.Altro;
    }

    // Sonda di stato per riflessione: se il componente espone GetStatus/GetStats/
    // GetPillarsStatus/GetSummary senza parametri, il Cervello lo interroga davvero.
    private static Func<object?>? BuildStatusProbe(object? instance)
    {
        if (instance == null) return null;
        var method = new[] { "GetStatus", "GetStats", "GetPillarsStatus", "GetSummary" }
            .Select(n => instance.GetType().GetMethod(n, Type.EmptyTypes))
            .FirstOrDefault(m => m != null && m.ReturnType != typeof(void));
        if (method == null) return () => "presente";
        return () => method.Invoke(instance, null);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error(e.Exception, "[App] DispatcherUnhandledException");
        e.Handled = true;
        try
        {
            Services?.GetService<NotificationService>()?.Notify("Errore UI", e.Exception.Message, NotificationType.Error);
        }
        catch { }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.Information("[App] Shutdown — uptime {t}", DateTime.Now - StartTime);
        try
        {
            Services?.GetService<UnifiedCognitiveBrain>()?.StopSupervision();
            Services?.GetService<MemoryReflectionEngine>()?.Stop();
            Services?.GetService<HealthMonitorService>()?.Stop();
            Services?.GetService<SessionManager>()?.SaveAllSessionsAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex) { Log.Error(ex, "[App] Errore shutdown"); }
        Log.CloseAndFlush();
        base.OnExit(e);
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        var ex = e.ExceptionObject as Exception;
        Log.Fatal(ex, "[App] UnhandledException — IsTerminating={t}", e.IsTerminating);
        try { Services?.GetService<CrashRecoveryService>()?.SaveCrashReport(ex); } catch { }
        if (e.IsTerminating)
            MessageBox.Show($"Errore critico: {ex?.Message}\n\nReport salvato in %LocalAppData%\\DragonAI\\Logs",
                "Dragon AI — Errore Critico", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Log.Error(e.Exception, "[App] UnobservedTaskException");
        e.SetObserved();
    }

    private static void RegisterAllServices(ServiceCollection sc, DragonConfig cfg)
    {
        // ── Configurazione ──────────────────────────────────────────────────
        sc.AddSingleton(cfg);

        // ── Servizi di base ─────────────────────────────────────────────────
        sc.AddSingleton<LoggingService>();
        sc.AddSingleton<NotificationService>();
        sc.AddSingleton<TelemetryService>();
        sc.AddSingleton<EventBusService>();
        sc.AddSingleton<ConfigWatcherService>();

        // ── Helpers / infrastruttura trasversale ────────────────────────────
        sc.AddSingleton<JsonRepairService>();
        sc.AddSingleton<MultiModelRouter>();
        sc.AddSingleton<ConfidenceEngine>();
        sc.AddSingleton<StateMachineEngine>();
        sc.AddSingleton<GoalDecomposer>();
        sc.AddSingleton<HallucinationDetector>();
        sc.AddSingleton<ContextCompressor>();
        sc.AddSingleton<PriorityScheduler>();
        sc.AddSingleton<MetricsCollector>();
        sc.AddSingleton<SessionManager>();
        sc.AddSingleton<StreamingEngine>();

        // ── Brain/Autonomic — sistema autonomo/omeostatico ──────────────────
        sc.AddSingleton<RetryService>();
        sc.AddSingleton<TimeoutManager>();
        sc.AddSingleton<CircuitBreaker>();
        sc.AddSingleton<RateLimiter>();
        sc.AddSingleton<DiagnosticsEngine>();
        sc.AddSingleton<BackupService>();
        sc.AddSingleton<HealthMonitorService>();
        sc.AddSingleton<CrashRecoveryService>();

        // ── Brain/Perception — corteccia sensoriale ──────────────────────────
        sc.AddSingleton<IntentClassifier>();
        sc.AddSingleton<VisionEngine>();
        sc.AddSingleton<OpenCvCaptureEngine>();
        sc.AddSingleton<RealtimeVisionService>();

        // ── Brain/Limbic — valori, personalità, etica ────────────────────────
        sc.AddSingleton<PersonalityEngine>();
        sc.AddSingleton<EthicsGuardEngine>();

        // ── Brain/Metacognition — auto-monitoraggio, unificato in un solo modello di sé ──
        sc.AddSingleton<SelfHealingEngine>();
        sc.AddSingleton<AuditLogger>();
        sc.AddSingleton<ContextualBandit>();
        sc.AddSingleton<MetaLearningEngine>();
        sc.AddSingleton<Metacognition>();

        // ── Brain/Executive — pianificazione e ragionamento ──────────────────
        sc.AddSingleton<AdvancedReasoningEngine>();
        sc.AddSingleton<TreeOfThoughtEngine>();
        sc.AddSingleton<ObjectiveTracker>();
        sc.AddSingleton<DragonConversationGate>();

        // ── Brain/Obsidian — vault di conoscenza collegata ───────────────────
        sc.AddSingleton<SemanticMemoryEngine>();
        sc.AddSingleton<KnowledgeGraphEngine>();
        sc.AddSingleton<ObsidianVault>();

        // ── Brain/Nexo — memoria persistente, oblio, fiducia, e il Connettoma che la fonde
        //    con i fatti strutturati e le note del vault in un solo grafo ───────────────────
        sc.AddSingleton<CognitiveMemory>();
        sc.AddSingleton<MemoryReflectionEngine>();
        sc.AddSingleton<NexoBrain>();
        sc.AddSingleton<NexoConnectome>();

        // ── Brain/Antigravity — sistema esecutivo/agentico ───────────────────
        sc.AddSingleton<ToolRegistry>();
        sc.AddSingleton<OpenClawDispatcher>();
        sc.AddSingleton<AdvancedShell>();
        sc.AddSingleton<FileEditor>();
        sc.AddSingleton<CodeExecutor>();
        sc.AddSingleton<UserSimulator>();
        sc.AddSingleton<PlaywrightBrowser>();
        sc.AddSingleton<DesktopAutomation>();
        sc.AddSingleton<SandboxExecutor>();
        sc.AddSingleton<PluginEngine>();
        sc.AddSingleton<AgentLoop>();
        sc.AddSingleton<FullAutonomousAgent>();
        sc.AddSingleton<AutonomyEngine>();
        sc.AddSingleton<MultiAgentOrchestrator>();
        sc.AddSingleton<SubagentManager>();
        sc.AddSingleton<ScheduledTaskEngine>();
        sc.AddSingleton<AntigravityCore>();

        // ── Brain/Neural — corteccia sinaptica: rete neurale reale (935.744 parametri) ──
        sc.AddSingleton<SynapticCortex>();

        // ── Nucleo: il motore cognitivo profondo e i suoi organi ─────────────
        sc.AddSingleton<ParallelAIEngine>();
        sc.AddSingleton<PromptBuilder>();
        sc.AddSingleton<NeuralBus>();
        sc.AddSingleton<GlobalWorkspace>();
        sc.AddSingleton<DragonBrainOS>();

        // ── IL CERVELLO COGNITIVO UNIFICATO — l'unico centro decisionale ─────
        //    dell'intero ecosistema. DragonOrchestrator NON è il controllore:
        //    è il suo sistema nervoso (trasmette, sincronizza, distribuisce,
        //    esegue le direttive del Cervello senza decidere nulla da solo).
        sc.AddSingleton<UnifiedCognitiveBrain>();
        sc.AddSingleton<DragonOrchestrator>();
        sc.AddSingleton<DragonAI.UI.ChatTitler>();

        // ── UI Windows ───────────────────────────────────────────────────────
        sc.AddTransient<MainWindow>();
        sc.AddTransient<AutonomyDashboard>();
        sc.AddTransient<TelemetryDashboard>();
        sc.AddTransient<ToolExplorerWindow>();
        sc.AddTransient<MemoryViewerWindow>();
        sc.AddTransient<SettingsWindow>();
        sc.AddTransient<KnowledgeGraphWindow>();
        sc.AddTransient<AgentDebugWindow>();
        sc.AddTransient<PluginManagerWindow>();
    }

    private static void SaveConfig(DragonConfig cfg, string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var json = JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);
        }
        catch (Exception ex) { Log.Error(ex, "[App] Errore salvataggio config"); }
    }
}
