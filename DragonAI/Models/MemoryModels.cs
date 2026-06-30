namespace DragonAI.Models;
public class MemoryAnalysis
{
    public double Importance { get; set; } = 0.5;
    public string Emotion { get; set; } = "neutro";
    public List<string> Topics { get; set; } = new();
}


public class CognitiveMemoryEntry
{
    public string Id { get; set; } = "";
    public string Content { get; set; } = "";
    public string Role { get; set; } = "";
    public DateTime Timestamp { get; set; }
    public double Importance { get; set; }
    public string Emotion { get; set; } = "";
    public List<string> Topics { get; set; } = new();
    public List<double> Embedding { get; set; } = new();
    // ── arricchimento v6: dati gia' tracciati dal DB, ora esposti ──
    public string Type { get; set; } = "episodic";
    public bool IsConsolidated { get; set; }
    public int AccessCount { get; set; }
    public double DecayFactor => Math.Max(0, Math.Exp(-(DateTime.Now - Timestamp).TotalDays / 30.0));
}


public class Objective
{
    public string Id { get; set; } = "";
    public string Description { get; set; } = "";
    public string Status { get; set; } = "active";
    public int Priority { get; set; } = 5;
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public double Progress { get; set; }
    public string StatusEmoji => Status switch { "completed" => "✅", "active" => "⚡", "failed" => "❌", "paused" => "⏸", _ => "•" };
}


public class ReflectionInsight
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public string Type { get; set; } = ""; // pattern, connection, anomaly, suggestion
    public string Description { get; set; } = "";
    public List<string> RelatedMemoryIds { get; set; } = new();
    public double Confidence { get; set; }
    public List<string> Tags { get; set; } = new();
    public InsightPriority Priority { get; set; } = InsightPriority.Medium;
    public bool IsActionable { get; set; }
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public enum InsightPriority { Low, Medium, High, Critical }

public class KnowledgeNode
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Subject { get; set; } = "";
    public string Predicate { get; set; } = "";
    public string Object { get; set; } = "";
    public double Confidence { get; set; } = 0.8;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public int ReinforcementCount { get; set; } = 1;
    public string Source { get; set; } = "";
    public List<string> EvidenceIds { get; set; } = new();
    public bool IsVerified { get; set; }
    public string? NegationOf { get; set; }
}

public enum MemoryType
{
    Episodic,       // Esperienze specifiche
    Semantic,       // Conoscenza generale
    Procedural,     // Come fare cose
    Working,        // Memoria di lavoro temporanea
    Associative,    // Connessioni tra concetti
    Emotional,      // Ricordi con forte valenza emotiva
    System          // Memorie generate dal sistema
}
