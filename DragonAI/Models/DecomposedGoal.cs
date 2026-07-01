namespace DragonAI.Models;
public class DecomposedGoal
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string OriginalGoal { get; set; } = "";
    public List<PlanStep> Steps { get; set; } = new();
    public Dictionary<string, List<string>> Dependencies { get; set; } = new();
    public bool IsParallelizable { get; set; }
}


public class PlanStep
{
    public int Order { get; set; }
    public string Description { get; set; } = "";
    public string Capability { get; set; } = "";
    public string ExpectedOutput { get; set; } = "";
    public List<string> Dependencies { get; set; } = new();
    public bool RequiresVerification { get; set; } = true;
    public double EstimatedConfidence { get; set; } = 0.85;
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class GoalStep
{
    public int Order { get; set; }
    public string Description { get; set; } = "";
    public string Capability { get; set; } = "chat";
    public string ExpectedOutput { get; set; } = "";
    public List<int> Dependencies { get; set; } = new();
    public bool RequiresVerification { get; set; } = true;
    public int EstimatedTimeMs { get; set; }
    public PlanRiskLevel Risk { get; set; } = PlanRiskLevel.Low;
    public bool IsOptional { get; set; }
    public string? Fallback { get; set; }
    public Dictionary<string, object> Parameters { get; set; } = new();
}
