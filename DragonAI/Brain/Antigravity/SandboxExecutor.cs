// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Brain.Antigravity;
public class SandboxExecutor
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly string _sandboxDir;

    public SandboxExecutor(DragonConfig cfg, LoggingService log)
    {
        _cfg = cfg; _log = log;
        _sandboxDir = Path.Combine(Path.GetTempPath(), "DragonAI_Sandbox");
        Directory.CreateDirectory(_sandboxDir);
    }

    public async Task<SandboxResult> ExecuteInSandboxAsync(
        string code, string language, CancellationToken ct = default)
    {
        if (!_cfg.EnableSandboxExecution)
            return new SandboxResult { Success = false, Error = "Sandbox disabilitata" };

        var sandboxId = Guid.NewGuid().ToString("N")[..8];
        var workDir = Path.Combine(_sandboxDir, sandboxId);
        Directory.CreateDirectory(workDir);

        _log.Debug($"[Sandbox] Esecuzione {language} in {sandboxId}");

        try
        {
            var ext = language.ToLower() switch
            {
                "python" => ".py", "javascript" => ".js",
                "csharp" => ".cs", "powershell" => ".ps1",
                _ => ".txt"
            };
            var file = Path.Combine(workDir, $"code{ext}");
            await File.WriteAllTextAsync(file, code, ct);

            var (exe, args) = language.ToLower() switch
            {
                "python" => ("python", $"\"{file}\""),
                "javascript" => ("node", $"\"{file}\""),
                "powershell" => ("powershell", $"-File \"{file}\""),
                _ => ("cmd", $"/c type \"{file}\"")
            };

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(30000);

            var result = await CliHelper.RunAsync(exe, args, 30000, workDir, ct: cts.Token);
            return new SandboxResult
            {
                Success = result.Success,
                Output = result.Output,
                Error = result.Error ?? result.ErrorOutput,
                SandboxId = sandboxId
            };
        }
        catch (Exception ex)
        {
            return new SandboxResult { Success = false, Error = ex.Message, SandboxId = sandboxId };
        }
        finally
        {
            try { Directory.Delete(workDir, true); } catch { }
        }
    }
}

public class SandboxResult
{
    public bool Success { get; set; }
    public string Output { get; set; } = "";
    public string? Error { get; set; }
    public string SandboxId { get; set; } = "";
}
