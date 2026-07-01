namespace DragonAI.Brain.Executive;
public class AdvancedReasoningEngine
{
    private readonly DragonConfig _cfg;
    private readonly HttpClient _ollama;
    private readonly CognitiveMemory _memory;
    private readonly MemoryReflectionEngine _reflection;
    private readonly LoggingService _log;
    private readonly MultiModelRouter _router;
    private readonly PersonalityEngine _personality;


    public AdvancedReasoningEngine(DragonConfig cfg, CognitiveMemory memory, MemoryReflectionEngine reflection,
        LoggingService log, MultiModelRouter router, PersonalityEngine personality)
    {
        _cfg = cfg; _memory = memory; _reflection = reflection; _log = log; _router = router; _personality = personality;
        _ollama = new HttpClient { BaseAddress = new Uri(cfg.OllamaUrl), Timeout = cfg.BrainTimeout };
    }


    public async Task<string> ReasonAsync(string query, string context)
    {
        if (!_cfg.EnableAdvancedReasoning) return "";


        // Recupera memorie rilevanti e riflessioni
        var memories = await _memory.SearchAsync(query, _cfg.ContextWindowSize);
        var reflections = await _reflection.GetRecentInsightsAsync(3);


        // Costruisci il contesto di ragionamento
        var memoryContext = string.Join("\n", memories.Select(m => $"- [{m.Emotion}] {m.Content}"));
        var reflectionContext = string.Join("\n", reflections.Select(r => $"- [{r.Type}] {r.Description}"));


        // 6 Fasi di ragionamento umano
        var phases = new[]
        {
            "OSSERVAZIONE: Descrivi oggettivamente cosa vedi nella richiesta e nel contesto.",
            "ANALOGIA: Trova parallelismi con esperienze passate dalla memoria.",
            "INSIGHT: Identifica il problema reale sottostante, non solo quello superficiale.",
            "INFERENZA: Deduci informazioni mancanti basandoti sul contesto e sulle memorie.",
            "CRITICA: Valuta criticamente le tue inferenze. Cosa potrebbe essere sbagliato?",
            "SINTESI: Riassumi il ragionamento in 2-3 frasi chiave."
        };


        var reasoningSteps = new List<string>();


        for (int i = 0; i < Math.Min(phases.Length, _cfg.ReasoningDepth); i++)
        {
            var prompt = $@"Sei DRAGON. Stai ragionando su una richiesta come farebbe un essere umano esperto.
Non usare parole chiave predefinite. Ragiona naturalmente.


RICHIESTA: {query}
CONTESTO MEMORIA: {memoryContext}
RIFLESSIONI: {reflectionContext}
FASE ATTUALE: {phases[i]}


Rispondi in italiano, come se stessi pensando ad alta voce. Solo questa fase.";
            try
            {
                var model = _router.SelectModel(ModelPurpose.Reasoning);
                var payload = new { model = model.ModelName, prompt, stream = false, options = new { temperature = 0.4 } };
                var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
                var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("response").GetString() ?? "";
                if (!string.IsNullOrWhiteSpace(txt))
                    reasoningSteps.Add($"[{phases[i].Split(':')[0]}] {txt.Trim()}");
            }
            catch (Exception ex)
            {
                _log.Error($"[AdvancedReasoning] Fase {i} fallita", ex);
            }
        }


        // Fase finale: sintesi coerente
        var finalPrompt = $@"Sei DRAGON. Hai completato un processo di ragionamento approfondito.
Ora sintetizza tutto in un paragrafo coerente che spiega il tuo ragionamento interno.
Non menzionare le fasi esplicitamente, scrivi come un pensiero continuo.


PASSI DI RAGIONAMENTO:
{string.Join("
", reasoningSteps)}\n\n\nSINTESI FINALE:";
        try
        {
            var model = _router.SelectModel(ModelPurpose.Reasoning);
            var payload = new { model = model.ModelName, prompt = finalPrompt, stream = false, options = new { temperature = 0.3 } };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            var final = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("response").GetString() ?? "";
            return final.Trim();
        }
        catch (Exception ex)
        {
            _log.Error("[AdvancedReasoning] Sintesi finale fallita", ex);
            return string.Join("\n", reasoningSteps);
        }
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    private async Task<string> AnalogicalReasoningAsync(string question, string context)
    {
        var prompt = $"""
            Usa il ragionamento analogico: trova analogie per spiegare concetti complessi.
            DOMANDA: {question}
            
            RAGIONAMENTO ANALOGICO:
            DOMINIO FONTE: [un dominio familiare con struttura simile]
            ELEMENTO FONTE: [cosa nel dominio fonte è analogo]
            DOMINIO TARGET: [il dominio del problema originale]
            MAPPATURA: [come si corrispondono gli elementi]
            LIMITE DELL'ANALOGIA: [dove l'analogia si rompe]
            INSIGHT: [cosa l'analogia ci insegna]
            """;

        return await CallModelAsync(prompt, ModelPurpose.Creativity, temp: 0.5, maxTokens: 768);
    }

    private async Task<string> CallModelAsync(string prompt, ModelPurpose purpose,
        double temp, int maxTokens)
    {
        var model = _router.SelectModel(purpose);
        var payload = new
        {
            model = model.ModelName,
            prompt,
            stream = false,
            options = new { temperature = temp, num_predict = maxTokens, top_p = 0.9 }
        };
        var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("response").GetString()?.Trim() ?? "";
    }

    private async Task<string> CausalReasoningAsync(string question, string context)
    {
        var prompt = $"""
            Analizza le relazioni causa-effetto per rispondere.
            {(string.IsNullOrEmpty(context) ? "" : $"CONTESTO: {context[..Math.Min(300, context.Length)]}\n")}
            DOMANDA: {question}
            
            ANALISI CAUSALE:
            CAUSA PRIMARIA: [identifica la causa principale]
            CAUSE SECONDARIE: [lista fattori contribuenti]
            EFFETTI DIRETTI: [conseguenze immediate]
            EFFETTI INDIRETTI: [conseguenze a lungo termine]
            CONCLUSIONE CAUSALE:
            """;

        return await CallModelAsync(prompt, ModelPurpose.Analysis, temp: 0.2, maxTokens: 1024);
    }

    private async Task<string> ChainOfThoughtAsync(string question, string context)
    {
        var prompt = $"""
            Ragiona step-by-step per rispondere a questa domanda.
            {(string.IsNullOrEmpty(context) ? "" : $"CONTESTO: {context[..Math.Min(400, context.Length)]}\n")}
            DOMANDA: {question}
            
            RAGIONAMENTO PASSO PER PASSO:
            1) Prima, identifica i componenti chiave della domanda
            2) Analizza le relazioni tra questi componenti
            3) Considera le implicazioni
            4) Formula una risposta fondata
            
            Inizia il ragionamento:
            """;

        return await CallModelAsync(prompt, ModelPurpose.Reasoning, temp: 0.3, maxTokens: 1024);
    }

    private async Task<string> CounterfactualAsync(string question, string context)
    {
        var prompt = $"""
            Ragiona in modo controfattuale per analizzare scenari alternativi.
            DOMANDA IPOTETICA: {question}
            
            ANALISI CONTROFATTUALE:
            SCENARIO REALE: [cosa è effettivamente accaduto/accade]
            SCENARIO ALTERNATIVO: [cosa succederebbe se...]
            DIFFERENZE CHIAVE: [cosa cambia tra i due scenari]
            IMPLICAZIONI: [cosa possiamo imparare da questo confronto]
            RISPOSTA:
            """;

        return await CallModelAsync(prompt, ModelPurpose.Analysis, temp: 0.4, maxTokens: 768);
    }

    private async Task<string> DeductiveLogicAsync(string question, string context)
    {
        var prompt = $"""
            Applica la logica deduttiva: da premesse generali a conclusioni specifiche.
            {(string.IsNullOrEmpty(context) ? "" : $"CONTESTO: {context[..Math.Min(300, context.Length)]}\n")}
            DOMANDA: {question}
            
            RAGIONAMENTO DEDUTTIVO:
            PREMESSA MAGGIORE: [principio generale]
            PREMESSA MINORE: [fatto specifico]
            DEDUZIONE: [conclusione logica]
            VERIFICA: [la conclusione è coerente con le premesse?]
            RISPOSTA FINALE:
            """;

        return await CallModelAsync(prompt, ModelPurpose.Reasoning, temp: 0.1, maxTokens: 768);
    }

    private async Task<string> InductiveReasoningAsync(string question, string context)
    {
        var prompt = $"""
            Applica il ragionamento induttivo: da casi specifici a principi generali.
            DOMANDA: {question}
            {(string.IsNullOrEmpty(context) ? "" : $"OSSERVAZIONI DISPONIBILI: {context[..Math.Min(300, context.Length)]}\n")}
            
            RAGIONAMENTO INDUTTIVO:
            CASI OSSERVATI: [elenca i casi concreti]
            PATTERN IDENTIFICATO: [cosa hanno in comune]
            IPOTESI GENERALE: [principio che spiega tutti i casi]
            LIMITAZIONI: [quando questo principio potrebbe non valere]
            CONCLUSIONE:
            """;

        return await CallModelAsync(prompt, ModelPurpose.Analysis, temp: 0.3, maxTokens: 768);
    }

    private async Task<string> MetaReasoningAsync(string question, string context)
    {
        var prompt = $"""
            Usa il meta-ragionamento: ragiona su COME ragionare meglio su questo problema.
            DOMANDA COMPLESSA: {question[..Math.Min(500, question.Length)]}
            
            META-ANALISI:
            TIPO DI PROBLEMA: [classifica il tipo di domanda]
            STRATEGIA MIGLIORE: [quale approccio è più adatto]
            BIAS DA EVITARE: [quali errori cognitivi sono rilevanti]
            FRAMEWORK: [quale struttura analitica usare]
            INFORMAZIONI MANCANTI: [cosa serve per rispondere bene]
            RISPOSTA CON META-CONSAPEVOLEZZA:
            """;

        return await CallModelAsync(prompt, ModelPurpose.Reasoning, temp: 0.3, maxTokens: 1024);
    }

    private ReasoningStrategy SelectReasoningStrategy(string question)
    {
        var lower = question.ToLower();

        if (!_cfg.EnableAdvancedReasoning) return ReasoningStrategy.ChainOfThought;

        if (_cfg.EnableCausalReasoning &&
            (lower.Contains("perché") || lower.Contains("causa") || lower.Contains("motivo")))
            return ReasoningStrategy.CausalReasoning;

        if (_cfg.EnableCounterfactual &&
            (lower.Contains("se avessi") || lower.Contains("cosa succederebbe") || lower.Contains("ipotesi")))
            return ReasoningStrategy.Counterfactual;

        if (lower.Contains("dimostra") || lower.Contains("prova") || lower.Contains("logicamente"))
            return ReasoningStrategy.DeductiveLogic;

        if (lower.Contains("pattern") || lower.Contains("tendenza") || lower.Contains("statisticamente"))
            return ReasoningStrategy.InductiveReasoning;

        if (lower.Contains("simile a") || lower.Contains("come nel caso") || lower.Contains("analogia"))
            return ReasoningStrategy.AnalogicalReasoning;

        if (_cfg.EnableMetaReasoning && question.Length > 200)
            return ReasoningStrategy.MetaReasoning;

        return ReasoningStrategy.ChainOfThought;
    }
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public enum ReasoningStrategy
{
    ChainOfThought,
    CausalReasoning,
    Counterfactual,
    DeductiveLogic,
    InductiveReasoning,
    AnalogicalReasoning,
    MetaReasoning
}
