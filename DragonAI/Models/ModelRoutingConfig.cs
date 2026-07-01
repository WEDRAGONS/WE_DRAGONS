namespace DragonAI.Models;
public enum ModelPurpose { Intent, Reasoning, Vision, Coding, Embedding, Summary, Default }
public record ModelRoutingConfig(
    ModelPurpose Purpose,
    string ModelName,
    float Temperature,
    int MaxTokens,
    TimeSpan Timeout,
    double CostPerToken
);
