namespace DragonAI.Models;
public class InternalPlan
{
    public bool IsComplete { get; set; }
    public string FinalAnswer { get; set; } = "";
    public string Action { get; set; } = "";
    public string Reasoning { get; set; } = "";
    public string Capability { get; set; } = "";
    public string Input { get; set; } = "";
    public double Confidence { get; set; }
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class AgentStep
{
    public int StepNumber { get; set; }
    public string Type { get; set; } = "";
    public string Status { get; set; } = "pending"; // pending | running | success | error | rejected | waiting | verified
    public string Output { get; set; } = "";
    public double Confidence { get; set; }
    public DateTime StartTime { get; set; } = DateTime.Now;
    public DateTime? EndTime { get; set; }
    public TimeSpan? Duration => EndTime.HasValue ? EndTime.Value - StartTime : null;
    public string? ToolUsed { get; set; }
    public bool IsVerified { get; set; }
    public string? VerificationResult { get; set; }
    public List<string> ThinkingSteps { get; set; } = new();
    public string? ReasoningTrace { get; set; }
    public PlanRiskLevel RiskLevel { get; set; } = PlanRiskLevel.Low;
    public Dictionary<string, object> Metadata { get; set; } = new();
    public int RetryCount { get; set; }
    public string? HealingResult { get; set; }
}

public enum PlanRiskLevel { Low, Medium, High, Critical }
