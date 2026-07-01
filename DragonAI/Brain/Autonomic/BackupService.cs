// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Brain.Autonomic;
public class BackupService
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly AuditLogger? _audit;
    private readonly string _backupDir;
    private int _totalBackups;

    public BackupService(DragonConfig cfg, LoggingService log, AuditLogger? audit = null)
    {
        _cfg = cfg; _log = log; _audit = audit;
        _backupDir = PathHelper.GetBackupsDir();
    }

    public async Task<string> CreateBackupAsync(string? tag = null)
    {
        var backupId = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var name = tag != null ? $"backup_{tag}_{backupId}" : $"backup_{backupId}";
        var targetDir = System.IO.Path.Combine(_backupDir, name);
        Directory.CreateDirectory(targetDir);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        int copiedFiles = 0;

        try
        {
            // Copia DB memoria
            var memDb = PathHelper.GetMemoryDbPath();
            if (File.Exists(memDb))
            {
                File.Copy(memDb, System.IO.Path.Combine(targetDir, "memory.db"));
                copiedFiles++;
            }

            // Copia knowledge graph
            var kgDb = PathHelper.GetKnowledgeGraphPath();
            if (File.Exists(kgDb))
            {
                File.Copy(kgDb, System.IO.Path.Combine(targetDir, "knowledge.db"));
                copiedFiles++;
            }

            // Copia configurazione
            var cfgPath = PathHelper.GetConfigPath();
            if (File.Exists(cfgPath))
            {
                File.Copy(cfgPath, System.IO.Path.Combine(targetDir, "config.json"));
                copiedFiles++;
            }

            // Copia personality
            var pPath = PathHelper.GetPersonalityPath();
            if (File.Exists(pPath))
            {
                File.Copy(pPath, System.IO.Path.Combine(targetDir, "personality.json"));
                copiedFiles++;
            }

            // Copia insights
            var iPath = PathHelper.GetInsightsPath();
            if (File.Exists(iPath))
            {
                File.Copy(iPath, System.IO.Path.Combine(targetDir, "insights.json"));
                copiedFiles++;
            }

            // Manifesto backup
            var manifest = new
            {
                BackupId = name,
                CreatedAt = DateTime.Now,
                Version = App.AppVersion,
                FilesCount = copiedFiles,
                Tag = tag ?? "manual",
                Size = PathHelper.GetDirectorySize(targetDir)
            };
            await File.WriteAllTextAsync(
                System.IO.Path.Combine(targetDir, "manifest.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));

            sw.Stop();
            Interlocked.Increment(ref _totalBackups);
            _log.Info($"[Backup] ✅ Creato: {name} ({copiedFiles} file, {sw.ElapsedMilliseconds}ms)");
            _audit?.LogAICall("backup", name, true, sw.Elapsed.TotalMilliseconds);

            // Pulizia vecchi backup (mantieni ultimi 10)
            await CleanupOldBackupsAsync(10);

            return targetDir;
        }
        catch (Exception ex)
        {
            _log.Error($"[Backup] Creazione fallita: {name}", ex);
            try { Directory.Delete(targetDir, true); } catch { }
            throw;
        }
    }

    public async Task RestoreBackupAsync(string backupPath)
    {
        if (!Directory.Exists(backupPath))
            throw new DirectoryNotFoundException($"Backup non trovato: {backupPath}");

        _log.Info($"[Backup] Ripristino: {backupPath}");

        // Crea backup pre-restore per sicurezza
        await CreateBackupAsync("pre_restore");

        var fileMap = new Dictionary<string, string>
        {
            ["memory.db"] = PathHelper.GetMemoryDbPath(),
            ["knowledge.db"] = PathHelper.GetKnowledgeGraphPath(),
            ["config.json"] = PathHelper.GetConfigPath(),
            ["personality.json"] = PathHelper.GetPersonalityPath(),
            ["insights.json"] = PathHelper.GetInsightsPath()
        };

        int restored = 0;
        foreach (var (srcFile, destPath) in fileMap)
        {
            var srcPath = System.IO.Path.Combine(backupPath, srcFile);
            if (!File.Exists(srcPath)) continue;
            File.Copy(srcPath, destPath, overwrite: true);
            restored++;
        }

        _log.Info($"[Backup] ✅ Ripristinati {restored} file da {System.IO.Path.GetFileName(backupPath)}");
    }

    private async Task CleanupOldBackupsAsync(int keepCount)
    {
        try
        {
            var backups = Directory.GetDirectories(_backupDir)
                .OrderByDescending(d => Directory.GetCreationTime(d))
                .Skip(keepCount)
                .ToList();

            foreach (var old in backups)
            {
                Directory.Delete(old, true);
                _log.Debug($"[Backup] Eliminato vecchio backup: {System.IO.Path.GetFileName(old)}");
            }
        }
        catch (Exception ex) { _log.Warn($"[Backup] Cleanup fallito: {ex.Message}"); }
    }

    public List<BackupInfo> GetAvailableBackups()
    {
        return Directory.GetDirectories(_backupDir)
            .OrderByDescending(d => Directory.GetCreationTime(d))
            .Select(d => new BackupInfo
            {
                Path = d,
                Name = System.IO.Path.GetFileName(d),
                CreatedAt = Directory.GetCreationTime(d),
                SizeMb = PathHelper.GetDirectorySize(d) / 1024.0 / 1024.0
            })
            .ToList();
    }

    public int TotalBackups => _totalBackups;
}

public class BackupInfo
{
    public string Path { get; set; } = "";
    public string Name { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public double SizeMb { get; set; }
    public string FormattedSize => $"{SizeMb:F1} MB";
}
