namespace DragonAI.Brain.Executive;
public class GoalDecomposer
{
    private readonly DragonConfig _cfg;
    private readonly HttpClient _ollama;
    private readonly JsonRepairService _jsonRepair;
    private readonly LoggingService _log;
    private readonly MultiModelRouter _router;
    public GoalDecomposer(DragonConfig cfg, JsonRepairService jsonRepair, LoggingService log, MultiModelRouter router)
    {
        _cfg = cfg; _jsonRepair = jsonRepair; _log = log; _router = router;
        _ollama = new HttpClient { BaseAddress = new Uri(cfg.OllamaUrl), Timeout = cfg.BrainTimeout };
    }


    public async Task<DecomposedGoal> DecomposeAsync(string goal)
    {
        var dg = new DecomposedGoal { OriginalGoal = goal };
        var prompt = $@"Decomponi l'obiettivo in step numerati. Per ogni step fornisci: descrizione, capability richiesta, output atteso.
Rispondi in JSON: {{""steps"":[{{""order"":1,""description"":""..."",""capability"":""shell|code|file|browser|ask|complete"",""expected_output"":""..."",""dependencies"":[],""requires_verification"":true}}]}}
Obiettivo: {goal}";
        try
        {
            var model = _router.SelectModel(ModelPurpose.Reasoning);
            var payload = new { model = model.ModelName, prompt, stream = false, format = "json" };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            res.EnsureSuccessStatusCode();
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("response").GetString() ?? "";
            var repaired = _jsonRepair.TryRepairJson(txt);
            if (string.IsNullOrWhiteSpace(repaired))
            {
                _log.Warn("[GoalDecomposer] LLM non ha restituito JSON valido. Uso fallback deterministico.");
                return FallbackDecompose(goal);
            }
            using var doc = JsonDocument.Parse(repaired);
            var arr = doc.RootElement.GetProperty("steps");
            foreach (var el in arr.EnumerateArray())
            {
                dg.Steps.Add(new PlanStep
                {
                    Order = el.GetProperty("order").GetInt32(),
                    Description = el.GetProperty("description").GetString() ?? "",
                    Capability = el.GetProperty("capability").GetString() ?? "auto",
                    ExpectedOutput = el.TryGetProperty("expected_output", out var eo) ? eo.GetString() ?? "" : "",
                    Dependencies = el.TryGetProperty("dependencies", out var dep)
                        ? dep.EnumerateArray().Select(x => x.GetString() ?? "").ToList()
                        : new(),
                    RequiresVerification = el.TryGetProperty("requires_verification", out var rv) && rv.GetBoolean()
                });
            }
            // Calcola dipendenze
            for (int i = 0; i < dg.Steps.Count; i++)
            {
                var deps = dg.Steps[i].Dependencies;
                if (deps.Any()) dg.Dependencies[dg.Steps[i].Description] = deps;
            }
            dg.IsParallelizable = !dg.Dependencies.Any();
            return dg;
        }
        catch (Exception ex)
        {
            _log.Error("[GoalDecomposer] Errore decomposizione", ex);
            return FallbackDecompose(goal);
        }
    }


    private DecomposedGoal FallbackDecompose(string goal)
    {
        var dg = new DecomposedGoal { OriginalGoal = goal };
        // Euristiche semplici
        if (goal.Contains("file") || goal.Contains("scrivi") || goal.Contains("leggi"))
            dg.Steps.Add(new PlanStep { Order = 1, Description = "Operazione file", Capability = "file", ExpectedOutput = "File modificato/letto" });
        if (goal.Contains("browser") || goal.Contains("web") || goal.Contains("naviga"))
            dg.Steps.Add(new PlanStep { Order = 2, Description = "Operazione browser", Capability = "browser", ExpectedOutput = "Pagina navigata" });
        if (goal.Contains("codice") || goal.Contains("script") || goal.Contains("programma"))
            dg.Steps.Add(new PlanStep { Order = 3, Description = "Scrittura/esecuzione codice", Capability = "code", ExpectedOutput = "Codice eseguito" });
        if (goal.Contains("comando") || goal.Contains("shell") || goal.Contains("terminal"))
            dg.Steps.Add(new PlanStep { Order = 4, Description = "Esecuzione shell", Capability = "shell", ExpectedOutput = "Output comando" });
        if (dg.Steps.Count == 0)
            dg.Steps.Add(new PlanStep { Order = 1, Description = goal, Capability = "auto", ExpectedOutput = "Risposta generata" });
        return dg;
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    private static DecomposedGoal CreateFallbackDecomposition(string goal)
    {
        return new DecomposedGoal
        {
            OriginalGoal = goal,
            Summary = $"Esecuzione diretta: {goal}",
            ConfidenceScore = 0.5,
            Steps = new List<GoalStep>
            {
                new() { Order = 1, Description = goal, Capability = "chat",
                    ExpectedOutput = "Risposta all'obiettivo", RequiresVerification = false }
            }
        };
    }
}
