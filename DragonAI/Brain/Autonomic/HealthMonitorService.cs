// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Brain.Autonomic;
public class HealthMonitorService
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly NotificationService _notify;
    private Timer? _timer;
    private SystemHealthStatus? _lastStatus;
    public event EventHandler<SystemHealthStatus>? OnHealthCheck;

    public HealthMonitorService(DragonConfig cfg, LoggingService log, NotificationService notify)
    {
        _cfg = cfg; _log = log; _notify = notify;
    }

    public void Start()
    {
        _timer = new Timer(async _ => await CheckAsync(), null,
            TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2));
        _log.Debug("[HealthMonitor] Avviato");
    }

    public void Stop() => _timer?.Dispose();

    public async Task<SystemHealthStatus> CheckAsync()
    {
        var status = new SystemHealthStatus();
        try
        {
            // 1. Ollama
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            try
            {
                var r = await http.GetAsync($"{_cfg.OllamaUrl}/api/tags");
                status.OllamaReachable = r.IsSuccessStatusCode;
            }
            catch { status.OllamaReachable = false; }

            if (!status.OllamaReachable)
                status.Errors.Add("Ollama non raggiungibile");

            // 2. Memoria sistema
            var proc = System.Diagnostics.Process.GetCurrentProcess();
            status.MemoryUsedMb = proc.WorkingSet64 / 1024 / 1024;
            status.MemoryOk = status.MemoryUsedMb < 2048;
            if (!status.MemoryOk)
                status.Warnings.Add($"Uso memoria alto: {status.MemoryUsedMb}MB");

            // 3. Disco
            var drive = new System.IO.DriveInfo(System.IO.Path.GetPathRoot(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData))!);
            status.DiskFreeMb = drive.AvailableFreeSpace / 1024 / 1024;
            status.DiskOk = status.DiskFreeMb > 500;
            if (!status.DiskOk)
                status.Warnings.Add($"Spazio disco basso: {status.DiskFreeMb}MB");

            // 4. CPU (approssimazione)
            status.CpuPercent = proc.TotalProcessorTime.TotalSeconds /
                (Environment.ProcessorCount * (DateTime.Now - App.StartTime).TotalSeconds) * 100;

            status.IsHealthy = status.OllamaReachable && status.MemoryOk && status.DiskOk && !status.Errors.Any();
            _lastStatus = status;
            OnHealthCheck?.Invoke(this, status);

            if (!status.IsHealthy)
                _log.Warn("[Health] Sistema non ottimale: {errors}", string.Join(", ", status.Errors));
        }
        catch (Exception ex)
        {
            _log.Error("[Health] Check fallito", ex);
            status.Errors.Add(ex.Message);
        }
        return status;
    }

    public SystemHealthStatus? LastStatus => _lastStatus;
}
