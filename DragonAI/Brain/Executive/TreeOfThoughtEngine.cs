// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Brain.Executive;
public class TreeOfThoughtEngine
{
    private readonly DragonConfig _cfg;
    private readonly HttpClient _ollama;
    private readonly MultiModelRouter _router;
    private readonly JsonRepairService _jsonRepair;
    private readonly LoggingService _log;

    public TreeOfThoughtEngine(DragonConfig cfg, MultiModelRouter router,
        JsonRepairService jsonRepair, LoggingService log)
    {
        _cfg = cfg; _router = router; _jsonRepair = jsonRepair; _log = log;
        _ollama = new HttpClient { BaseAddress = new Uri(cfg.OllamaUrl), Timeout = cfg.BrainTimeout };
    }

    public async Task<List<ThoughtBranch>> GenerateBranchesAsync(
        string goal, string context, int branchCount = 3)
    {
        if (!_cfg.EnableTreeOfThought) return new();

        var branches = new List<ThoughtBranch>();
        var generationTasks = new List<Task<ThoughtBranch?>>();

        for (int i = 0; i < branchCount; i++)
        {
            var idx = i;
            generationTasks.Add(GenerateSingleBranchAsync(goal, context, idx));
        }

        var results = await Task.WhenAll(generationTasks);
        branches.AddRange(results.Where(b => b != null).Select(b => b!));

        if (!branches.Any())
        {
            branches.Add(new ThoughtBranch
            {
                Strategy = "Approccio diretto",
                Rationale = "Risolve il problema in modo sequenziale",
                Score = 0.6,
                Steps = new List<string> { "Analizza", "Pianifica", "Esegui", "Verifica" }
            });
        }

        // Valuta i rami con Beam Search
        await EvaluateBranchesAsync(branches, goal);

        return branches.OrderByDescending(b => b.Score).ToList();
    }

    private async Task<ThoughtBranch?> GenerateSingleBranchAsync(
        string goal, string context, int variant)
    {
        var styles = new[] { "innovativo e creativo", "cauto e metodico", "rapido ed efficiente" };
        var style = styles[variant % styles.Length];

        var prompt = $"""
            Sei DRAGON. Genera UN approccio {style} per raggiungere questo obiettivo.
            OBIETTIVO: {goal}
            CONTESTO: {context[..Math.Min(300, context.Length)]}
            
            Rispondi SOLO con JSON:
            {{
              ""strategy"": ""nome breve strategia"",
              ""rationale"": ""perché questo approccio è buono"",
              ""steps"": [""step 1"", ""step 2"", ""step 3""],
              ""pros"": [""vantaggio 1""],
              ""cons"": [""svantaggio 1""],
              ""estimated_steps"": 5,
              ""confidence"": 0.8
            }}
            """;

        try
        {
            var model = _router.SelectModel(ModelPurpose.Planning);
            var payload = new { model = model.ModelName, prompt, stream = false, format = "json",
                options = new { temperature = 0.5 + variant * 0.1, num_predict = 512 } };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
                .RootElement.GetProperty("response").GetString() ?? "";

            var branch = _jsonRepair.DeserializeWithRepair<ThoughtBranch>(txt);
            return branch;
        }
        catch (Exception ex)
        {
            _log.Warn($"[ToT] Branch {variant} fallito: {ex.Message}");
            return null;
        }
    }

    private async Task EvaluateBranchesAsync(List<ThoughtBranch> branches, string goal)
    {
        var branchDesc = string.Join("\n", branches.Select((b, i) =>
            $"Strategia {i+1}: {b.Strategy} — {b.Rationale}"));

        var prompt = $"""
            Sei DRAGON. Valuta queste strategie per: {goal}
            
            {branchDesc}
            
            Per ogni strategia assegna un punteggio 0-1 basato su:
            - Fattibilità tecnica (0.4 peso)
            - Efficienza (0.3 peso)
            - Robustezza (0.3 peso)
            
            Rispondi SOLO con JSON: {{""scores"": [0.8, 0.6, 0.9]}}
            """;

        try
        {
            var model = _router.SelectModel(ModelPurpose.Verification);
            var payload = new { model = model.ModelName, prompt, stream = false, format = "json",
                options = new { temperature = 0.1, num_predict = 128 } };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
                .RootElement.GetProperty("response").GetString() ?? "";

            var scores = JsonDocument.Parse(txt).RootElement
                .GetProperty("scores").EnumerateArray()
                .Select(e => e.GetDouble()).ToArray();

            for (int i = 0; i < Math.Min(branches.Count, scores.Length); i++)
                branches[i] = branches[i] with { Score = scores[i] };
        }
        catch { /* Usa score di default */ }
    }
}

public class ThoughtBranch
{
    public string Strategy { get; set; } = "";
    public string Rationale { get; set; } = "";
    public double Score { get; set; } = 0.5;
    public List<string> Steps { get; set; } = new();
    public List<string> Pros { get; set; } = new();
    public List<string> Cons { get; set; } = new();
    public int EstimatedSteps { get; set; } = 3;
    public double Confidence { get; set; } = 0.7;
}
