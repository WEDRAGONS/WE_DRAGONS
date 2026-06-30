namespace DragonAI.Brain.Antigravity;
public class AdvancedShell
{
    private readonly DragonConfig _cfg;
    private readonly NotificationService _notify;
    private readonly LoggingService _log;
    private readonly TimeoutManager _timeouts;
    private readonly RetryService _retry;
    private readonly string _workDir;
    private readonly object _hLock = new();
    private readonly List<ShellHistoryEntry> _history = new();
    private static readonly string[] _hardBlockedPatterns =
        { "rm -rf /", "format c:", ":(){ :|:& };:", "mkfs", "dd if=/dev/zero" };

    public AdvancedShell(DragonConfig cfg, NotificationService notify, LoggingService log, TimeoutManager timeouts, RetryService retry)
    {
        _cfg = cfg; _notify = notify; _log = log; _timeouts = timeouts; _retry = retry;
        _workDir = string.IsNullOrWhiteSpace(cfg.WorkingDirectory)
            ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            : cfg.WorkingDirectory;
    }

    public async Task<ShellResult> ExecuteCmdAsync(string command, int? timeoutMs = null)
    {
        if (!_cfg.EnableCmdExecution)
            return new ShellResult { Success = false, Error = "CMD disabilitato in config" };
        var to = timeoutMs ?? (int)_timeouts.GetTimeout("shell").TotalMilliseconds;
        return await _retry.RetryAsync(
            () => RunProcessAsync("cmd.exe", $"/c {command}", to),
            operationName: $"CMD: {command[..Math.Min(40, command.Length)]}"
        );
    }

    public async Task<ShellResult> ExecutePowerShellAsync(string command, int? timeoutMs = null)
    {
        var to = timeoutMs ?? (int)_timeouts.GetTimeout("shell").TotalMilliseconds;
        return await _retry.RetryAsync(
            () => RunProcessAsync("powershell.exe", $"-NoProfile -Command \"{command.Replace("\"", "\\\"")}\"", to),
            operationName: $"PS: {command[..Math.Min(40, command.Length)]}"
        );
    }

    public async Task<ShellResult> RunProcessAsync(string exe, string args, int timeoutMs)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var cli = await CliHelper.RunAsync(exe, args, timeoutMs, _workDir);
            var result = new ShellResult
            {
                Command = $"{exe} {args}",
                Output = cli.Output,
                ErrorOutput = cli.ErrorOutput,
                Error = cli.Error,
                ExitCode = cli.ExitCode,
                Success = cli.Success,
                StartTime = DateTime.Now - cli.Duration,
                EndTime = DateTime.Now,
                Duration = cli.Duration
            };
            _timeouts.RecordDuration("shell", cli.Duration, cli.Success);
            RecordHistory(result);
            return result;
        }
        catch (Exception ex)
        {
            sw.Stop();
            _log.Error($"[AdvancedShell] RunProcess fallito: {exe} {args}", ex);
            _timeouts.RecordDuration("shell", sw.Elapsed, false);
            return new ShellResult { Success = false, Error = ex.Message, Duration = sw.Elapsed };
        }
    }

    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    private static ShellResult ErrorResult(string error) =>
        new() { Success = false, Error = error, ExitCode = -1 };

    public async Task<ShellResult> ExecuteBashAsync(string command,
        string? workingDir = null, CancellationToken ct = default)
    {
        return await ExecuteShellAsync("bash", $"-c \"{command.Replace("\"", "\\\"")}\"", workingDir, ct);
    }

    private async Task<ShellResult> ExecuteShellAsync(
        string exe, string args, string? workingDir, CancellationToken ct)
    {
        if (!_cfg.EnableCmdExecution)
            return ErrorResult("Esecuzione shell disabilitata in configurazione");

        if (_hardBlockedPatterns.Any(p => args.Contains(p, StringComparison.OrdinalIgnoreCase)))
            return ErrorResult("Comando bloccato per sicurezza");

        var to = (int)_timeouts.GetTimeout("shell").TotalMilliseconds;
        var result = await RunProcessAsync(exe, args, to);
        return result;
    }

    public IReadOnlyList<ShellHistoryEntry> GetHistory() { lock (_hLock) return _history.ToList(); }

    private void RecordHistory(ShellResult result)
    {
        lock (_hLock)
        {
            _history.Add(new ShellHistoryEntry
            {
                Command = result.Command[..Math.Min(200, result.Command.Length)],
                Success = result.Success,
                ExitCode = result.ExitCode,
                Duration = result.Duration,
                Timestamp = DateTime.Now
            });
            if (_history.Count > 500) _history.RemoveAt(0);
        }
    }
}


// ── Classi di supporto ────────────────────────────────────────────
public class ShellHistoryEntry
{
    public string Command { get; set; } = "";
    public bool Success { get; set; }
    public int ExitCode { get; set; }
    public TimeSpan Duration { get; set; }
    public DateTime Timestamp { get; set; }
}
