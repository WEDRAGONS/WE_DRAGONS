namespace DragonAI.Models;
public record ChatMessage(
    string Id,
    string ThreadId,
    string Role, // "user" | "assistant" | "system" | "tool"
    string Content,
    DateTime Timestamp,
    int Tokens = 0,
    string? Summary = null,
    Dictionary<string, object>? Metadata = null
);



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class Attachment
{
    public string Name { get; set; } = "";
    public string Type { get; set; } = ""; // image | file | code | data
    public string Path { get; set; } = "";
    public byte[]? Data { get; set; }
    public long Size { get; set; }
}

public class MessageMetadata
{
    public string? IntentClassified { get; set; }
    public string? AutonomyLevel { get; set; }
    public List<string> ToolsUsed { get; set; } = new();
    public TimeSpan? ProcessingTime { get; set; }
    public string? ReasoningTrace { get; set; }
    public double? EthicsScore { get; set; }
}

public enum ReactionType { None, Like, Dislike, Flag, Star }
