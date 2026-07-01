// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Brain.Autonomic;
public class DiagnosticsEngine
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly TelemetryService _tel;
    private readonly HealthMonitorService _health;

    public DiagnosticsEngine(DragonConfig cfg, LoggingService log,
        TelemetryService tel, HealthMonitorService health)
    {
        _cfg = cfg; _log = log; _tel = tel; _health = health;
    }

    public async Task<DiagnosticsReport> RunFullDiagnosticsAsync()
    {
        var report = new DiagnosticsReport { StartedAt = DateTime.Now };
        var sw = System.Diagnostics.Stopwatch.StartNew();

        _log.Info("[Diagnostics] Avvio diagnostica completa...");

        // 1. Health Check
        report.HealthStatus = await _health.CheckAsync();

        // 2. Ollama Connectivity
        report.OllamaTests = await TestOllamaAsync();

        // 3. Database integrity
        report.DatabaseChecks = await CheckDatabasesAsync();

        // 4. File system
        report.FileSystemChecks = CheckFileSystem();

        // 5. Memory
        report.MemoryChecks = CheckMemoryUsage();

        // 6. Configuration
        report.ConfigValidation = ValidateConfig();

        // 7. Telemetria riassunta
        report.TelemetrySummary = GetTelemetrySummary();

        sw.Stop();
        report.Duration = sw.Elapsed;
        report.IsHealthy = report.HealthStatus.IsHealthy &&
            report.DatabaseChecks.All(c => c.Success) &&
            report.FileSystemChecks.All(c => c.Success) &&
            report.ConfigValidation.IsValid;

        _log.Info($"[Diagnostics] Completata in {sw.ElapsedMilliseconds}ms — Stato: {(report.IsHealthy ? "✅ OK" : "❌ PROBLEMI")}");
        return report;
    }

    private async Task<List<DiagCheck>> TestOllamaAsync()
    {
        var checks = new List<DiagCheck>();
        try
        {
            using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var res = await http.GetAsync($"{_cfg.OllamaUrl}/api/tags");
            sw.Stop();

            checks.Add(new DiagCheck
            {
                Name = "Ollama API raggiungibile",
                Success = res.IsSuccessStatusCode,
                Detail = $"HTTP {(int)res.StatusCode} in {sw.ElapsedMilliseconds}ms",
                Category = "connectivity"
            });

            if (res.IsSuccessStatusCode)
            {
                var content = await res.Content.ReadAsStringAsync();
                var modelsDoc = System.Text.Json.JsonDocument.Parse(content);
                var modelCount = modelsDoc.RootElement.GetProperty("models")
                    .GetArrayLength();

                checks.Add(new DiagCheck
                {
                    Name = "Modelli disponibili",
                    Success = modelCount > 0,
                    Detail = $"{modelCount} modelli caricati",
                    Category = "models"
                });

                // Verifica modello principale
                var modelsList = modelsDoc.RootElement.GetProperty("models")
                    .EnumerateArray()
                    .Select(m => m.GetProperty("name").GetString() ?? "")
                    .ToList();
                var brainModelAvailable = modelsList.Any(m =>
                    m.StartsWith(_cfg.BrainModel.Split(':')[0]));
                checks.Add(new DiagCheck
                {
                    Name = $"Modello principale: {_cfg.BrainModel}",
                    Success = brainModelAvailable,
                    Detail = brainModelAvailable ? "✅ Disponibile" : "❌ Non trovato — verifica il nome in config",
                    Category = "models"
                });
            }
        }
        catch (Exception ex)
        {
            checks.Add(new DiagCheck
            {
                Name = "Ollama API",
                Success = false,
                Detail = $"❌ {ex.Message}",
                Category = "connectivity"
            });
        }
        return checks;
    }

    private async Task<List<DiagCheck>> CheckDatabasesAsync()
    {
        var checks = new List<DiagCheck>();
        var dbs = new[]
        {
            ("Memory DB", PathHelper.GetMemoryDbPath()),
            ("Semantic DB", PathHelper.GetSemanticDbPath()),
            ("Knowledge Graph DB", PathHelper.GetKnowledgeGraphPath()),
            ("Objectives DB", PathHelper.GetObjectivesPath())
        };

        foreach (var (name, path) in dbs)
        {
            try
            {
                var dir = System.IO.Path.GetDirectoryName(path)!;
                var canWrite = CanWriteToDirectory(dir);
                long size = File.Exists(path) ? new FileInfo(path).Length : 0;

                checks.Add(new DiagCheck
                {
                    Name = name,
                    Success = canWrite,
                    Detail = File.Exists(path)
                        ? $"✅ Esiste ({size:N0} bytes)"
                        : canWrite ? "⚠️ Non creato ancora (verrà creato automaticamente)" : "❌ Directory non scrivibile",
                    Category = "database"
                });
            }
            catch (Exception ex)
            {
                checks.Add(new DiagCheck { Name = name, Success = false, Detail = ex.Message, Category = "database" });
            }
        }
        return checks;
    }

    private List<DiagCheck> CheckFileSystem()
    {
        var checks = new List<DiagCheck>();
        var dirs = new[]
        {
            ("Log Directory", PathHelper.GetLogDir()),
            ("Sessions Directory", PathHelper.GetSessionsDir()),
            ("Backups Directory", PathHelper.GetBackupsDir()),
            ("Exports Directory", PathHelper.GetExportsDir()),
            ("Work Directory", PathHelper.GetWorkDir()),
            ("Plugins Directory", PathHelper.GetPluginsDir()),
            ("OpenClaw Directory", PathHelper.GetOpenClawDir())
        };

        foreach (var (name, path) in dirs)
        {
            var exists = Directory.Exists(path);
            var canWrite = exists && CanWriteToDirectory(path);
            var freeMb = GetFreeDiskMb(path);

            checks.Add(new DiagCheck
            {
                Name = name,
                Success = exists && canWrite,
                Detail = exists
                    ? $"✅ Disponibile | Libero: {freeMb:F0}MB"
                    : "❌ Non trovata — verrà creata automaticamente",
                Category = "filesystem"
            });
        }

        // Spazio disco totale
        var drive = new System.IO.DriveInfo(
            System.IO.Path.GetPathRoot(Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData))!);
        checks.Add(new DiagCheck
        {
            Name = "Spazio disco",
            Success = drive.AvailableFreeSpace > 500 * 1024 * 1024, // > 500MB
            Detail = $"Libero: {drive.AvailableFreeSpace / 1024 / 1024:N0}MB / {drive.TotalSize / 1024 / 1024 / 1024:N0}GB",
            Category = "filesystem"
        });

        return checks;
    }

    private List<DiagCheck> CheckMemoryUsage()
    {
        var proc = System.Diagnostics.Process.GetCurrentProcess();
        var memMb = proc.WorkingSet64 / 1024 / 1024;

        return new List<DiagCheck>
        {
            new()
            {
                Name = "Uso RAM processo",
                Success = memMb < 1500,
                Detail = $"{memMb:N0}MB ({(memMb < 500 ? "✅ Ottimo" : memMb < 1000 ? "⚠️ Elevato" : "❌ Critico")})",
                Category = "memory"
            },
            new()
            {
                Name = "Thread attivi",
                Success = proc.Threads.Count < 200,
                Detail = $"{proc.Threads.Count} thread",
                Category = "memory"
            },
            new()
            {
                Name = "GC Gen 2 collections",
                Success = GC.CollectionCount(2) < 1000,
                Detail = $"Gen0={GC.CollectionCount(0)} Gen1={GC.CollectionCount(1)} Gen2={GC.CollectionCount(2)}",
                Category = "memory"
            }
        };
    }

    private ConfigValidationResult ValidateConfig()
    {
        var issues = new List<string>();
        var warnings = new List<string>();

        if (string.IsNullOrEmpty(_cfg.OllamaUrl))
            issues.Add("OllamaUrl non configurato");
        if (!Uri.TryCreate(_cfg.OllamaUrl, UriKind.Absolute, out _))
            issues.Add($"OllamaUrl non valido: {_cfg.OllamaUrl}");
        if (string.IsNullOrEmpty(_cfg.BrainModel))
            issues.Add("BrainModel non configurato");
        if (_cfg.MaxAgentSteps < 1 || _cfg.MaxAgentSteps > 100)
            warnings.Add($"MaxAgentSteps={_cfg.MaxAgentSteps} (consigliato: 5-25)");
        if (_cfg.BrainTemperature < 0 || _cfg.BrainTemperature > 2)
            issues.Add($"BrainTemperature={_cfg.BrainTemperature} fuori range [0-2]");
        if (_cfg.BrainMaxTokens < 256)
            warnings.Add($"BrainMaxTokens={_cfg.BrainMaxTokens} molto basso");
        if (_cfg.ReflectionIntervalMinutes < 5)
            warnings.Add("ReflectionInterval molto basso — può causare overhead");

        return new ConfigValidationResult
        {
            IsValid = !issues.Any(),
            Issues = issues,
            Warnings = warnings
        };
    }

    private string GetTelemetrySummary()
    {
        var all = _tel.GetAll();
        if (!all.Any()) return "Nessuna telemetria disponibile";
        var totalCalls = all.Values.Sum(m => m.TotalCount);
        var avgSuccess = all.Values.Average(m => m.SuccessRate);
        var avgLatency = all.Values.Average(m => m.AvgLatencyMs);
        return $"Chiamate totali: {totalCalls:N0} | Successo medio: {avgSuccess:P1} | Latenza media: {avgLatency:F1}ms";
    }

    private static bool CanWriteToDirectory(string path)
    {
        try
        {
            var testFile = System.IO.Path.Combine(path, $"__write_test_{Guid.NewGuid():N}__");
            File.WriteAllText(testFile, "test");
            File.Delete(testFile);
            return true;
        }
        catch { return false; }
    }

    private static double GetFreeDiskMb(string path)
    {
        try
        {
            var drive = new System.IO.DriveInfo(System.IO.Path.GetPathRoot(path)!);
            return drive.AvailableFreeSpace / 1024.0 / 1024.0;
        }
        catch { return 0; }
    }
}

public class DiagnosticsReport
{
    public DateTime StartedAt { get; set; }
    public TimeSpan Duration { get; set; }
    public bool IsHealthy { get; set; }
    public SystemHealthStatus? HealthStatus { get; set; }
    public List<DiagCheck> OllamaTests { get; set; } = new();
    public List<DiagCheck> DatabaseChecks { get; set; } = new();
    public List<DiagCheck> FileSystemChecks { get; set; } = new();
    public List<DiagCheck> MemoryChecks { get; set; } = new();
    public ConfigValidationResult ConfigValidation { get; set; } = new();
    public string TelemetrySummary { get; set; } = "";
    public List<string> AllIssues => OllamaTests.Where(c => !c.Success).Select(c => c.Detail)
        .Concat(DatabaseChecks.Where(c => !c.Success).Select(c => c.Detail))
        .Concat(FileSystemChecks.Where(c => !c.Success).Select(c => c.Detail))
        .Concat(MemoryChecks.Where(c => !c.Success).Select(c => c.Detail))
        .Concat(ConfigValidation.Issues)
        .ToList();
    public string Summary =>
        IsHealthy ? $"✅ Tutto OK — {Duration.TotalMilliseconds:F0}ms"
                  : $"❌ {AllIssues.Count} problemi — {Duration.TotalMilliseconds:F0}ms";
}

public class DiagCheck
{
    public string Name { get; set; } = "";
    public bool Success { get; set; }
    public string Detail { get; set; } = "";
    public string Category { get; set; } = "";
    public string Icon => Success ? "✅" : "❌";
}

public class ConfigValidationResult
{
    public bool IsValid { get; set; }
    public List<string> Issues { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}
