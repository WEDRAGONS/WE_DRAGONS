namespace DragonAI.Brain.Antigravity;
public class FileEditor
{
    private readonly LoggingService _log;
    private readonly HallucinationDetector? _hallucination;
    public FileEditor(LoggingService log, HallucinationDetector? hallucination = null)
    {
        _log = log; _hallucination = hallucination;
    }
    public async Task<string> ReadAsync(string path)
    {
        try
        {
            if (!File.Exists(path)) return "File non trovato";
            return await File.ReadAllTextAsync(path);
        }
        catch (Exception ex)
        {
            _log.Error($"[FileEditor] Read fallito: {path}", ex);
            return $"Errore: {ex.Message}";
        }
    }
    public async Task<string> WriteAsync(string path, string content, bool append = false, bool verify = true)
    {
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
            if (append) await File.AppendAllTextAsync(path, content);
            else await File.WriteAllTextAsync(path, content);
            _log.Info($"[FileEditor] Scritto: {path}");
            if (verify && _hallucination != null)
            {
                var ok = await _hallucination.VerifyFileWriteAsync(path, content.Length > 100 ? content[..100] : content);
                if (!ok) return $"Scritto ma verifica fallita: {path}";
            }
            return $"Scritto: {path}";
        }
        catch (Exception ex)
        {
            _log.Error($"[FileEditor] Write fallito: {path}", ex);
            return $"Errore: {ex.Message}";
        }
    }
    public async Task<string> ReplaceAsync(string path, string oldStr, string newStr, bool verify = true)
    {
        try
        {
            if (!File.Exists(path)) return "File non trovato";
            var txt = await File.ReadAllTextAsync(path);
            if (!txt.Contains(oldStr)) return "Stringa non trovata";
            await File.WriteAllTextAsync(path, txt.Replace(oldStr, newStr));
            _log.Info($"[FileEditor] Sostituito in: {path}");
            if (verify && _hallucination != null)
            {
                var ok = await _hallucination.VerifyFileWriteAsync(path, newStr.Length > 100 ? newStr[..100] : newStr);
                if (!ok) return $"Sostituito ma verifica fallita: {path}";
            }
            return "Sostituito";
        }
        catch (Exception ex)
        {
            _log.Error($"[FileEditor] Replace fallito: {path}", ex);
            return $"Errore: {ex.Message}";
        }
    }
    public async Task<string> DeleteAsync(string path, bool verify = true)
    {
        try
        {
            if (File.Exists(path)) { File.Delete(path); _log.Info($"[FileEditor] Eliminato file: {path}"); }
            else if (Directory.Exists(path)) { Directory.Delete(path, true); _log.Info($"[FileEditor] Eliminata cartella: {path}"); }
            else return "Non trovato";
            if (verify && _hallucination != null)
            {
                var ok = await _hallucination.VerifyFileDeleteAsync(path);
                if (!ok) return $"Eliminato ma verifica fallita: {path}";
            }
            return "Eliminato";
        }
        catch (Exception ex)
        {
            _log.Error($"[FileEditor] Delete fallito: {path}", ex);
            return $"Errore: {ex.Message}";
        }
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    public async Task<string> AppendAsync(string path, string content)
    {
        path = ResolvePath(path);
        try
        {
            await File.AppendAllTextAsync(path, "\n" + content, Encoding.UTF8);
            return $"✅ Contenuto aggiunto a {path}";
        }
        catch (Exception ex) { return $"❌ Errore append: {ex.Message}"; }
    }

    private async Task BackupAsync(string path)
    {
        try
        {
            var backupDir = PathHelper.GetBackupsDir();
            var name = $"{Path.GetFileNameWithoutExtension(path)}_{DateTime.Now:yyyyMMdd_HHmmss}{Path.GetExtension(path)}";
            File.Copy(path, Path.Combine(backupDir, name));
        }
        catch { /* Backup non critico */ }
    }

    public IReadOnlyList<FileEditRecord> GetAuditLog() { lock (_logLock) return _auditLog.ToList(); }

    public string ListDirectory(string path = "")
    {
        path = string.IsNullOrEmpty(path) ? PathHelper.GetWorkDir() : ResolvePath(path);
        if (!Directory.Exists(path)) return $"❌ Directory non trovata: {path}";

        var dirs = Directory.GetDirectories(path).Select(d => $"📁 {Path.GetFileName(d)}/");
        var files = Directory.GetFiles(path).Select(f =>
        {
            var info = new FileInfo(f);
            return $"📄 {info.Name} ({info.Length:N0} bytes, {info.LastWriteTime:MM/dd HH:mm})";
        });

        return $"📂 {path}:\n" + string.Join("\n", dirs.Concat(files));
    }

    private void RecordEdit(string operation, string path, bool success, string? error = null)
    {
        lock (_logLock)
        {
            _auditLog.Add(new FileEditRecord
            {
                Operation = operation, Path = path,
                Success = success, Error = error, Timestamp = DateTime.Now
            });
            if (_auditLog.Count > 300) _auditLog.RemoveAt(0);
        }
    }

    private string ResolvePath(string path)
    {
        if (Path.IsPathRooted(path)) return path;
        var workDir = string.IsNullOrEmpty(_cfg.WorkingDirectory)
            ? PathHelper.GetWorkDir() : _cfg.WorkingDirectory;
        return Path.Combine(workDir, path);
    }
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class FileEditRecord
{
    public string Operation { get; set; } = "";
    public string Path { get; set; } = "";
    public bool Success { get; set; }
    public string? Error { get; set; }
    public DateTime Timestamp { get; set; }
}
