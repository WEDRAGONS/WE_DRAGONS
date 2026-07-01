namespace DragonAI.UI;

// View-model per le finestre avanzate (Memoria, Telemetria, Autonomia)
public class MemoryEntryVM
{
    public string Id { get; set; } = "";
    public string Content { get; set; } = "";
    public string Role { get; set; } = "";
    public string Type { get; set; } = "";
    public string Emotion { get; set; } = "";
    public double Importance { get; set; }
    public string ImportanceBar { get; set; } = "";
    public string Timestamp { get; set; } = "";
    public double DecayFactor { get; set; }
    public bool IsConsolidated { get; set; }
    public string Topics { get; set; } = "";
    public int AccessCount { get; set; }
}

public class InsightVM
{
    public string Type { get; set; } = "";
    public string TypeEmoji { get; set; } = "";
    public string Description { get; set; } = "";
    public string Confidence { get; set; } = "";
    public string Priority { get; set; } = "";
    public bool IsActionable { get; set; }
    public string CreatedAt { get; set; } = "";
    public string Tags { get; set; } = "";
}

public class MetricRowVM
{
    public string Name { get; set; } = "";
    public string AvgMs { get; set; } = "";
    public string SuccessRate { get; set; } = "";
    public string TotalCalls { get; set; } = "";
    public string Tokens { get; set; } = "";
    public System.Windows.Media.Brush SuccessColor { get; set; } = System.Windows.Media.Brushes.Gray;
}

public class ObjectiveVM
{
    public string Id { get; set; } = "";
    public string Description { get; set; } = "";
    public string Status { get; set; } = "";
    public int Priority { get; set; }
    public double Progress { get; set; }
    public string ProgressPercent { get; set; } = "";
}

public class TaskDashboardVM
{
    public string Id { get; set; } = "";
    public string GoalPreview { get; set; } = "";
    public string Status { get; set; } = "";
    public string StatusEmoji { get; set; } = "";
    public string StartedAt { get; set; } = "";
    public string Duration { get; set; } = "";
    public double Progress { get; set; }
    public int Priority { get; set; }
}
