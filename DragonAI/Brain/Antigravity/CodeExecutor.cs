using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;
namespace DragonAI.Brain.Antigravity;
public class CodeExecutor
{
    private readonly DragonConfig _cfg;
    private readonly TimeoutManager _timeouts;
    private readonly RetryService _retry;
    private readonly LoggingService _log;
    private readonly HallucinationDetector? _hallucination;
    private readonly AdvancedShell _shell;
    private readonly string _tempDir;
    public CodeExecutor(DragonConfig cfg, TimeoutManager timeouts, RetryService retry, LoggingService log, AdvancedShell shell, HallucinationDetector? hallucination = null)
    {
        _cfg = cfg; _timeouts = timeouts; _retry = retry; _log = log; _shell = shell; _hallucination = hallucination;
        _tempDir = Path.Combine(Path.GetTempPath(), "DragonAI_code");
        Directory.CreateDirectory(_tempDir);
    }
    public async Task<string> ExecuteAsync(string language, string code, int? timeoutMs = null, bool verify = true)
    {
        var to = timeoutMs ?? (int)_timeouts.GetTimeout("code").TotalMilliseconds;
        try
        {
            var result = language.ToLower() switch
            {
                "csharp" or "cs" => await _retry.RetryAsync(
                    () => ExecuteCSharpAsync(code, to), operationName: "CSharp script"),
                "powershell" or "ps1" => await _retry.RetryAsync(
                    () => RunProcessAsync("powershell.exe", $"-Command \"{code.Replace("\"", "\\\"")}\"", to), operationName: "PowerShell code"),
                "python" or "py" => await _retry.RetryAsync(
                    () => RunProcessAsync("python", $"-c \"{code.Replace("\"", "\\\"")}\"", to), operationName: "Python code"),
                "javascript" or "js" => await _retry.RetryAsync(
                    () => RunProcessAsync("node", $"-e \"{code.Replace("\"", "\\\"")}\"", to), operationName: "JS code"),
                "bash" or "sh" => await ExecuteBashAsync(code, default),
                "sql" or "sqlite" => await ExecuteSQLAsync(code, default),
                _ => $"Linguaggio non supportato: {language}"
            };
            if (verify && _hallucination != null && result.Contains("Errore"))
            {
                _log.Warn("[CodeExecutor] Output contiene errore, possibile allucinazione da verificare");
            }
            return result;
        }
        catch (Exception ex)
        {
            _log.Error("[CodeExecutor] ExecuteAsync fallito", ex);
            return $"Errore: {ex.Message}";
        }
    }
    private async Task<string> ExecuteCSharpAsync(string code, int timeoutMs)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var result = await CSharpScript.EvaluateAsync(code,
                ScriptOptions.Default.AddImports("System", "System.IO", "System.Collections.Generic", "System.Linq", "System.Text")
                .AddReferences(typeof(System.Linq.Enumerable).Assembly),
                cancellationToken: new System.Threading.CancellationTokenSource(timeoutMs).Token);
            sw.Stop();
            _timeouts.RecordDuration("code", sw.Elapsed, true);
            return result?.ToString() ?? "null";
        }
        catch (Exception ex)
        {
            sw.Stop();
            _timeouts.RecordDuration("code", sw.Elapsed, false);
            _log.Error("[CodeExecutor] CSharpScript fallito", ex);
            return $"Errore C#: {ex.Message}";
        }
    }
    private async Task<string> RunProcessAsync(string exe, string args, int timeoutMs)
    {
        var r = await CliHelper.RunAsync(exe, args, timeoutMs);
        _timeouts.RecordDuration("code", r.Duration, r.Success);
        return r.Success ? r.Output : $"Errore: {r.Error}";
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    private void CleanupOldTempFiles()
    {
        try
        {
            foreach (var f in Directory.GetFiles(_tempDir)
                .Where(f => File.GetCreationTime(f) < DateTime.Now.AddHours(-1)))
                TryDelete(f);
        }
        catch { }
    }

    private async Task<string> ExecuteBashAsync(string code, CancellationToken ct)
    {
        var res = await _shell.ExecuteBashAsync(code, ct: ct);
        return res.Success
            ? $"✅ Bash ({res.Duration.TotalMilliseconds:F0}ms):\n{res.Output}"
            : $"❌ Bash Error:\n{res.ErrorOutput ?? res.Error}";
    }

    private async Task<string> ExecuteJSAsync(string code, CancellationToken ct)
    {
        var file = Path.Combine(_tempDir, $"script_{Guid.NewGuid():N}.js");
        await File.WriteAllTextAsync(file, code, ct);
        try
        {
            var res = await _shell.ExecuteCmdAsync($"node \"{file}\"");
            return res.Success
                ? $"✅ Node.js ({res.Duration.TotalMilliseconds:F0}ms):\n{res.Output}"
                : $"❌ Node Error:\n{res.ErrorOutput ?? res.Error}";
        }
        finally { TryDelete(file); }
    }

    private async Task<string> ExecutePowerShellAsync(string code, CancellationToken ct)
    {
        var res = await _shell.ExecutePowerShellAsync(code);
        return res.Success
            ? $"✅ PowerShell ({res.Duration.TotalMilliseconds:F0}ms):\n{res.Output}"
            : $"❌ PS Error:\n{res.ErrorOutput ?? res.Error}";
    }

    private async Task<string> ExecutePythonAsync(string code, CancellationToken ct)
    {
        var file = Path.Combine(_tempDir, $"script_{Guid.NewGuid():N}.py");
        await File.WriteAllTextAsync(file, code, ct);
        try
        {
            var res = await _shell.ExecuteCmdAsync($"python \"{file}\"");
            return res.Success
                ? $"✅ Python ({res.Duration.TotalMilliseconds:F0}ms):\n{res.Output}"
                : $"❌ Python Error:\n{res.ErrorOutput ?? res.Error}";
        }
        finally { TryDelete(file); }
    }

    private async Task<string> ExecuteSQLAsync(string code, CancellationToken ct)
    {
        // Esegui su SQLite in-memory
        var tempDb = Path.Combine(_tempDir, $"temp_{Guid.NewGuid():N}.db");
        try
        {
            using var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={tempDb}");
            await conn.OpenAsync(ct);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = code;
            var result = new StringBuilder();
            using var reader = await cmd.ExecuteReaderAsync(ct);
            for (int i = 0; i < reader.FieldCount; i++)
                result.Append($"{reader.GetName(i)}\t");
            result.AppendLine();
            while (await reader.ReadAsync(ct))
            {
                for (int i = 0; i < reader.FieldCount; i++)
                    result.Append($"{reader.GetValue(i)}\t");
                result.AppendLine();
            }
            return $"✅ SQL:\n{result}";
        }
        catch (Exception ex) { return $"❌ SQL Error: {ex.Message}"; }
        finally { TryDelete(tempDb); }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
