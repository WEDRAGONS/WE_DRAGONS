// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Brain.Autonomic;
public class CrashRecoveryService
{
    private readonly string _crashDir;

    public CrashRecoveryService()
    {
        _crashDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DragonAI", "CrashReports");
        Directory.CreateDirectory(_crashDir);
    }

    public void SaveCrashReport(Exception? ex)
    {
        try
        {
            var report = new
            {
                Timestamp = DateTime.Now,
                Version = App.AppVersion,
                Uptime = DateTime.Now - App.StartTime,
                Exception = ex?.ToString(),
                Environment = new
                {
                    OS = Environment.OSVersion.ToString(),
                    Runtime = Environment.Version.ToString(),
                    Processors = Environment.ProcessorCount,
                    Memory64 = Environment.Is64BitProcess
                }
            };

            var path = Path.Combine(_crashDir,
                $"crash_{DateTime.Now:yyyyMMdd_HHmmss}.json");
            File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(report,
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* Non lanciare mai eccezioni qui */ }
    }

    public List<string> GetCrashReports()
        => Directory.GetFiles(_crashDir, "*.json").OrderByDescending(f => f).Take(20).ToList();

    public bool HasRecentCrash(TimeSpan window)
    {
        var recent = DateTime.Now - window;
        return Directory.GetFiles(_crashDir, "*.json")
            .Any(f => File.GetCreationTime(f) > recent);
    }
}
