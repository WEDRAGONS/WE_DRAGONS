namespace DragonAI.Models;
public class ShellResult
{
    public string Command { get; set; } = "";
    public string Output { get; set; } = "";
    public string ErrorOutput { get; set; } = "";
    public string Error { get; set; } = "";
    public int ExitCode { get; set; }
    public bool Success { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public TimeSpan Duration { get; set; }
}
