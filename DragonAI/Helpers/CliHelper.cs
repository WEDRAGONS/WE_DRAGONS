namespace DragonAI.Helpers;
public static class CliHelper
{
    public static async Task<ShellResult> RunAsync(string exe, string args, int timeoutMs, string? workingDir = null)
    {
        var psi = new ProcessStartInfo(exe, args)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workingDir ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        };
        var sw = Stopwatch.StartNew();
        try
        {
            using var proc = Process.Start(psi);
            if (proc == null) return new ShellResult { Success = false, Error = "Processo nullo" };
            var tOut = proc.StandardOutput.ReadToEndAsync();
            var tErr = proc.StandardError.ReadToEndAsync();
            var completed = await Task.WhenAny(Task.WhenAll(tOut, tErr), Task.Delay(timeoutMs));
            if (completed != Task.WhenAll(tOut, tErr))
            {
                try { proc.Kill(); } catch { /* ignore */ }
                return new ShellResult { Success = false, Error = "Timeout", ExitCode = -1, Duration = sw.Elapsed };
            }
            sw.Stop();
            await proc.WaitForExitAsync();
            return new ShellResult
            {
                Command = $"{exe} {args}",
                Output = await tOut,
                ErrorOutput = await tErr,
                ExitCode = proc.ExitCode,
                Success = proc.ExitCode == 0,
                Duration = sw.Elapsed,
                StartTime = DateTime.Now - sw.Elapsed,
                EndTime = DateTime.Now
            };
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new ShellResult { Success = false, Error = ex.Message, ExitCode = -1, Duration = sw.Elapsed };
        }
    }
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class CliResult
{
    public string Output { get; set; } = "";
    public string ErrorOutput { get; set; } = "";
    public string? Error { get; set; }
    public int ExitCode { get; set; }
    public bool Success { get; set; }
    public TimeSpan Duration { get; set; }
    public bool TimedOut { get; set; }
}
