namespace DragonAI.Models;
public record AIResponse(
    string Name,
    string Content,
    double Confidence,
    TimeSpan Latency,
    double CostUsd = 0,
    long Tokens = 0,
    bool Success = true,
    string? ErrorMessage = null
);



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class Citation
{
    public string Source    { get; set; } = "";
    public string Content   { get; set; } = "";
    public double Relevance { get; set; }
    public string Url       { get; set; } = "";
}
