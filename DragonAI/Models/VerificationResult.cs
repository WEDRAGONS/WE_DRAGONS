namespace DragonAI.Models;
public class VerificationResult
{
    public bool IsAchieved { get; set; }
    public string Summary { get; set; } = "";
    public List<string> Issues { get; set; } = new();
    public double Confidence { get; set; }
    public string? SuggestedFix { get; set; }
}
