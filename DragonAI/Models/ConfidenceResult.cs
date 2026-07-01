namespace DragonAI.Models;
public enum ConfidenceAction { Execute, Ask, Reject }
public record ConfidenceResult(double Score, ConfidenceAction Action, string Reason);
