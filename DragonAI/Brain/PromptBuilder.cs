// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Brain;
/// <summary>
/// PromptBuilder v5 — Costruttore fluent di prompt ottimizzati per Ollama.
/// Supporta: system prompts dinamici, few-shot examples, COT triggers,
/// injection di contesto, template specializzati per ogni task type.
/// </summary>
public class PromptBuilder
{
    private readonly DragonConfig _cfg;
    private readonly PersonalityEngine _personality;

    private string _system = "";
    private string _context = "";
    private string _instruction = "";
    private string _examples = "";
    private string _format = "";
    private bool _useChainOfThought;
    private bool _requireJson;
    private string _outputLanguage = "it";
    private int _maxLength = 2048;
    private ModelPurpose _purpose = ModelPurpose.Default;

    public PromptBuilder(DragonConfig cfg, PersonalityEngine personality)
    {
        _cfg = cfg; _personality = personality;
    }

    public PromptBuilder WithSystem(string system) { _system = system; return this; }

    public PromptBuilder WithPersonality()
    {
        _system = _personality.GetPersonalizedSystemPrompt();
        return this;
    }

    public PromptBuilder WithContext(string context)
    {
        _context = context;
        return this;
    }

    public PromptBuilder WithInstruction(string instruction)
    {
        _instruction = instruction;
        return this;
    }

    public PromptBuilder WithExamples(params (string Input, string Output)[] examples)
    {
        var sb = new System.Text.StringBuilder("ESEMPI:\n");
        foreach (var (input, output) in examples)
            sb.AppendLine($"Input: {input}\nOutput: {output}\n---");
        _examples = sb.ToString();
        return this;
    }

    public PromptBuilder WithOutputFormat(string format) { _format = format; return this; }

    public PromptBuilder RequireJson(string schema = "")
    {
        _requireJson = true;
        if (!string.IsNullOrEmpty(schema))
            _format = $"Rispondi SOLO con JSON valido seguendo questo schema:\n{schema}";
        else
            _format = "Rispondi SOLO con JSON valido, senza testo aggiuntivo.";
        return this;
    }

    public PromptBuilder WithChainOfThought(bool enabled = true)
    {
        _useChainOfThought = enabled;
        return this;
    }

    public PromptBuilder WithLanguage(string lang) { _outputLanguage = lang; return this; }
    public PromptBuilder WithMaxLength(int tokens) { _maxLength = tokens; return this; }
    public PromptBuilder ForPurpose(ModelPurpose purpose) { _purpose = purpose; return this; }

    public string Build()
    {
        var sb = new System.Text.StringBuilder();

        // System
        if (!string.IsNullOrEmpty(_system)) sb.AppendLine(_system).AppendLine();

        // Language instruction
        if (_outputLanguage != "en")
            sb.AppendLine($"Rispondi sempre in {GetLanguageName(_outputLanguage)}.").AppendLine();

        // Context
        if (!string.IsNullOrEmpty(_context))
        {
            sb.AppendLine("CONTESTO:").AppendLine(_context).AppendLine();
        }

        // Examples
        if (!string.IsNullOrEmpty(_examples))
        {
            sb.AppendLine(_examples).AppendLine();
        }

        // Chain of thought
        if (_useChainOfThought)
        {
            sb.AppendLine("Ragiona passo per passo prima di rispondere.").AppendLine();
        }

        // Format
        if (!string.IsNullOrEmpty(_format))
        {
            sb.AppendLine(_format).AppendLine();
        }

        // Instruction
        if (!string.IsNullOrEmpty(_instruction))
        {
            sb.AppendLine(_requireJson ? _instruction : $"DOMANDA: {_instruction}");
        }

        // JSON footer
        if (_requireJson)
        {
            sb.AppendLine("\nRISPOSTA JSON:");
        }
        else if (!string.IsNullOrEmpty(_instruction))
        {
            sb.AppendLine("\nRISPOSTA:");
        }

        return sb.ToString().Trim();
    }

    public (object Model, string Prompt) BuildWithModel(MultiModelRouter router)
    {
        var model = router.SelectModel(_purpose);
        return (model, Build());
    }

    // Template predefiniti
    public static PromptBuilder ForCodeGeneration(DragonConfig cfg, PersonalityEngine pe, string task) =>
        new PromptBuilder(cfg, pe)
            .WithSystem("Sei DRAGON, un esperto di programmazione. Genera codice pulito, commentato e production-ready.")
            .WithInstruction(task)
            .WithOutputFormat("Fornisci il codice completo in un blocco ```csharp ... ``` o nel linguaggio appropriato.")
            .WithLanguage("it")
            .ForPurpose(ModelPurpose.Coding);

    public static PromptBuilder ForAnalysis(DragonConfig cfg, PersonalityEngine pe, string subject) =>
        new PromptBuilder(cfg, pe)
            .WithSystem("Sei DRAGON, un analista esperto. Fornisci analisi approfondite, obiettive e strutturate.")
            .WithInstruction($"Analizza: {subject}")
            .WithChainOfThought(true)
            .WithLanguage("it")
            .ForPurpose(ModelPurpose.Analysis);

    public static PromptBuilder ForSummary(DragonConfig cfg, PersonalityEngine pe, string text) =>
        new PromptBuilder(cfg, pe)
            .WithSystem("Sei DRAGON. Riassumi il testo mantenendo tutte le informazioni chiave.")
            .WithInstruction($"Riassumi questo testo:\n{text}")
            .WithOutputFormat("Massimo 3 paragrafi, struttura in punti se appropriato.")
            .WithLanguage("it")
            .ForPurpose(ModelPurpose.Summary);

    private static string GetLanguageName(string code) => code switch
    {
        "it" => "italiano", "en" => "inglese", "fr" => "francese",
        "de" => "tedesco", "es" => "spagnolo", "pt" => "portoghese",
        _ => "italiano"
    };
}
