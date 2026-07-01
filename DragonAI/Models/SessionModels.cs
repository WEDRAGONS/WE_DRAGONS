namespace DragonAI.Models;
public enum SessionState
{
    Planning,
    Acting,
    Verifying,
    Recovering,
    WaitingUserInput,
    Completed,
    Failed,
    Cancelled,
    Resuming,
    Running, // legacy, mapped to Acting
    Paused
}


public class WorkSession
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Goal { get; set; } = "";
    public string OriginalRequest { get; set; } = "";
    public SessionState State { get; set; } = SessionState.Planning;
    public List<SessionAction> Actions { get; set; } = new();
    public int CompletedSteps { get; set; }
    public int TotalSteps { get; set; }
    public string CurrentStep { get; set; } = "";
    public double Progress { get; set; }
    public string? PendingUserInput { get; set; }
    public Dictionary<string, object> Context { get; set; } = new();
    public string? FinalResult { get; set; }
    public string? LastError { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? CompletedAt { get; set; }
    public DateTime LastUpdated { get; set; } = DateTime.Now;
}


public class SessionAction
{
    public int StepNumber { get; set; }
    public string Description { get; set; } = "";
    public string Input { get; set; } = "";
    public string Output { get; set; } = "";
    public string Status { get; set; } = "pending"; // pending | running | success | error
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public TimeSpan Duration { get; set; }
    public double Confidence { get; set; }
    public List<string> VerificationChecks { get; set; } = new();
}


// AgentStep rimosso (duplicato): versione completa in Models/InternalPlan.cs



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class DragonSession
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "Nuova sessione";
    public string Goal { get; set; } = "";
    public SessionState State { get; set; } = SessionState.Planning;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime LastActivity { get; set; } = DateTime.Now;
    public List<ChatMessage> Messages { get; set; } = new();
    public List<AgentStep> Steps { get; set; } = new();
    public Dictionary<string, string> Variables { get; set; } = new();
    public List<string> CompletedObjectives { get; set; } = new();
    public List<string> PendingObjectives { get; set; } = new();
    public int TotalTokensUsed { get; set; }
    public string? AssignedAgentId { get; set; }
    public int Priority { get; set; } = 5;
    public SessionMetrics Metrics { get; set; } = new();
    public bool IsAutonomous { get; set; }
    public string? ParentSessionId { get; set; }
    public List<string> SubSessionIds { get; set; } = new();
    public double ProgressPercent { get; set; }
    public string? LastError { get; set; }
    public int RetryCount { get; set; }
}

public class SessionMetrics
{
    public int TotalSteps { get; set; }
    public int SuccessfulSteps { get; set; }
    public int FailedSteps { get; set; }
    public int RecoveredSteps { get; set; }
    public double AvgStepConfidence { get; set; }
    public TimeSpan TotalDuration { get; set; }
    public int HallucinationsDetected { get; set; }
    public int HallucinationsPrevented { get; set; }
    public int ToolCallsTotal { get; set; }
    public Dictionary<string, int> ToolUsageBreakdown { get; set; } = new();
}
