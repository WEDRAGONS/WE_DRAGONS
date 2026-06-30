namespace DragonAI.Models;
public record AIMetrics
{
    public string Provider { get; set; } = "";
    public int TotalCalls { get; set; }
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public double AvgLatencyMs { get; set; }
    public double TotalCostUsd { get; set; }
    public long TotalTokens { get; set; }
    public DateTime LastCall { get; set; }
    public bool IsHealthy { get; set; } = true;
    public double SuccessRate => TotalCalls == 0 ? 0 : (double)SuccessCount / TotalCalls * 100;
}


public record SystemSnapshot
{
    public double MemoryMB { get; set; }
    public int Threads { get; set; }
    public double CpuUsage { get; set; }
    public DateTime Timestamp { get; set; }
}


public record Notification
{
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public NotificationType Type { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.Now;
}


// NotificationType rimosso (duplicato): definito in Services/NotificationService.cs
// LogLevel rimosso (duplicato): definito in Services/LoggingService.cs



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class SystemHealthStatus
{
    public bool IsHealthy { get; set; }
    public bool OllamaReachable { get; set; }
    public bool DatabaseOk { get; set; }
    public bool MemoryOk { get; set; }
    public bool DiskOk { get; set; }
    public double CpuPercent { get; set; }
    public long MemoryUsedMb { get; set; }
    public long DiskFreeMb { get; set; }
    public int ActiveSessions { get; set; }
    public double AvgResponseMs { get; set; }
    public string Version { get; set; } = App.AppVersion;
    public TimeSpan Uptime => DateTime.Now - App.StartTime;
    public List<string> Warnings { get; set; } = new();
    public List<string> Errors { get; set; } = new();
    public DateTime CheckedAt { get; set; } = DateTime.Now;
}

public class TelemetryMetric
{
    public string Name { get; set; } = "";
    public double AvgLatencyMs { get; set; }
    public double MinLatencyMs { get; set; } = double.MaxValue;
    public double MaxLatencyMs { get; set; }
    public double P50LatencyMs { get; set; }
    public double P95LatencyMs { get; set; }
    public double P99LatencyMs { get; set; }
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public int TotalCount => SuccessCount + FailureCount;
    public double SuccessRate => TotalCount > 0 ? (double)SuccessCount / TotalCount : 0;
    public int TotalTokens { get; set; }
    public double AvgConfidence { get; set; }
    public DateTime LastUpdated { get; set; } = DateTime.Now;
    public List<double> LatencyHistory { get; set; } = new();
}
