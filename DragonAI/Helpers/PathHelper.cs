namespace DragonAI.Helpers;
public static class PathHelper
{
    private static string AppData => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DragonAI");

    public static string GetAppDataPath(string subPath)
    {
        var path = Path.Combine(AppData, subPath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return path;
    }

    public static string GetLogPath() => GetAppDataPath($"logs/dragon_{DateTime.Now:yyyyMMdd}.log");
    public static string GetConfigPath() => GetAppDataPath("config.json");
    public static string GetMemoryDbPath() => GetAppDataPath("cognitive_memory.db");
    public static string GetSessionsPath() => GetAppDataPath("sessions");
    public static string GetToolCachePath() => GetAppDataPath("tool_cache.json");
    public static string GetPersonalityPath() => GetAppDataPath("personality.json");
    public static string GetHealingCachePath() => GetAppDataPath("healing_cache.json");
    public static string GetReflectionPath() => GetAppDataPath("reflections.json");

    public static string GetBackupsDir() => GetAppDataPath("Backups");
    public static string GetExportsDir() => GetAppDataPath("Exports");
    public static string GetWorkDir() => GetAppDataPath("Work");
    public static string GetPluginsDir() => GetAppDataPath("Plugins");
    public static string GetOpenClawDir() => GetAppDataPath("OpenClaw");
    public static string GetInsightsPath() => GetAppDataPath("Data/insights.json");
    public static string GetObjectivesPath() => GetAppDataPath("Data/objectives.db");
    public static string GetCacheDir() => GetAppDataPath("Cache");
    public static string GetSemanticDbPath() => GetAppDataPath("Data/semantic.db");
    public static string GetKnowledgeGraphPath() => GetAppDataPath("Data/knowledge.db");
    public static string GetLogDir() => GetAppDataPath("logs");
    public static string GetSessionsDir() => GetAppDataPath("sessions");

    // ── Brain/Obsidian — vault locale di note in markdown ──
    public static string GetObsidianVaultDir() => GetAppDataPath("Vault");

    // ── Brain/Nexo — memoria persistente condivisa, oblio, trust, log del sistema nervoso ──
    public static string GetNexoDbPath() => GetAppDataPath("Data/nexo_brain.db");
    public static string GetNexoDataDir() => GetAppDataPath("Nexo");

    // ── Brain/Antigravity — subagent, task schedulati, trascrizioni di esecuzione ──
    public static string GetAntigravityDataDir() => GetAppDataPath("Antigravity");

    // ── Corteccia sinaptica — pesi della rete neurale persistiti fra le sessioni ──
    public static string GetSynapticWeightsPath() => GetAppDataPath("Neural/synaptic_weights.bin");

    public static string SanitizeFileName(string name)
        => string.Join("_", name.Split(Path.GetInvalidFileNameChars())).Trim('_', ' ');

    public static long GetDirectorySize(string path)
    {
        if (!Directory.Exists(path)) return 0;
        return new DirectoryInfo(path).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
    }
}
