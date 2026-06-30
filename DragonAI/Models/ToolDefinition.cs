namespace DragonAI.Models;
public class ToolDefinition
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "skill";
    public bool UserInvocable { get; set; } = true;
    public string? Schema { get; set; }
    public string? ExamplesJson { get; set; }
    public List<double>? DescriptionEmbedding { get; set; }
    public DateTime DiscoveredAt { get; set; } = DateTime.Now;
    public string Source { get; set; } = "openclaw";
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public enum ToolType { OpenClaw, BuiltIn, Plugin, RemoteMcp, NativeFunction }
