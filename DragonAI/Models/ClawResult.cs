namespace DragonAI.Models;
public record ClawResult(
    string ToolName,
    string Status,
    string Output,
    string Error,
    TimeSpan Duration,
    DateTime ExecutedAt)
{
    public bool IsSuccess => Status == "success";
    public bool IsError => Status == "error";
    public bool IsUnsupported => Status == "unsupported";
}


public record OpenClawSkillInfo(
    string Name,
    string Description,
    string Category,
    string Version,
    bool IsAvailable);
