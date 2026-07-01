namespace DragonAI.Models;
public class IntentResult
{
    public string Intent { get; set; } = "";
    public double Confidence { get; set; }
    public string Reasoning { get; set; } = "";
    public string GoalSummary { get; set; } = "";
    public List<string> SuggestedSkills { get; set; } = new();
    public bool NeedsVision { get; set; }
    public int EstimatedSteps { get; set; } = 1;
    public string AutonomyLevel { get; set; } = "none"; // none | partial | full
    public Dictionary<string, string> ExtractedParams { get; set; } = new();
    public string Domain { get; set; } = "general";
    public string Sentiment { get; set; } = "neutral";
    public Dictionary<string, string> ExtractedEntities { get; set; } = new();
}
