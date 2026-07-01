// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Services;

public class ConfigWatcherService
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly NotificationService _notify;
    private readonly EventBusService _events;
    private FileSystemWatcher? _watcher;
    private DateTime _lastReload = DateTime.MinValue;
    private const int ReloadCooldownMs = 2000;

    public ConfigWatcherService(DragonConfig cfg, LoggingService log,
        NotificationService notify, EventBusService events)
    {
        _cfg = cfg; _log = log; _notify = notify; _events = events;
    }

    public void Start()
    {
        var configPath = PathHelper.GetConfigPath();
        if (!File.Exists(configPath)) return;

        try
        {
            _watcher = new FileSystemWatcher(Path.GetDirectoryName(configPath)!)
            {
                Filter = Path.GetFileName(configPath),
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true
            };
            _watcher.Changed += OnConfigChanged;
            _log.Debug("[ConfigWatcher] Avviato");
        }
        catch (Exception ex) { _log.Warn($"[ConfigWatcher] Avvio fallito: {ex.Message}"); }
    }

    private void OnConfigChanged(object sender, FileSystemEventArgs e)
    {
        if ((DateTime.Now - _lastReload).TotalMilliseconds < ReloadCooldownMs) return;
        _lastReload = DateTime.Now;

        _log.Info("[ConfigWatcher] Configurazione modificata — ricaricamento");
        _notify.Notify("Config", "Configurazione ricaricata", NotificationType.Info);
        _events.Publish(AppEventType.ConfigChanged, e.FullPath);
    }

    public void Stop() => _watcher?.Dispose();
}
