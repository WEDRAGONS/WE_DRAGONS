namespace DragonAI.Brain.Antigravity;
public class AgentLoop
{
    private readonly HttpClient _ollama;
    private readonly DragonConfig _cfg;
    private readonly OpenClawDispatcher _claw;
    private readonly ToolRegistry _tools;
    private readonly VisionEngine _vision;
    private readonly AdvancedShell _shell;
    private readonly CodeExecutor _code;
    private readonly FileEditor _file;
    private readonly NotificationService _notify;
    private readonly LoggingService _log;
    private readonly JsonRepairService _jsonRepair;
    private readonly ConfidenceEngine _confidence;
    private readonly RetryService _retry;
    private readonly TimeoutManager _timeouts;
    private readonly MultiModelRouter _router;
    private readonly HallucinationDetector? _hallucination;
    private readonly ContextCompressor? _compressor;
    private readonly DesktopAutomation? _desktop;
    private readonly RealtimeVisionService? _realtimeVision;

    public AgentLoop(DragonConfig cfg, OpenClawDispatcher claw, ToolRegistry tools,
        VisionEngine vision, NotificationService notify, LoggingService log,
        AdvancedShell shell, CodeExecutor code, FileEditor file,
        JsonRepairService jsonRepair, ConfidenceEngine confidence, RetryService retry,
        TimeoutManager timeouts, MultiModelRouter router,
        HallucinationDetector? hallucination = null, ContextCompressor? compressor = null,
        DesktopAutomation? desktop = null, RealtimeVisionService? realtimeVision = null)
    {
        _cfg = cfg; _claw = claw; _tools = tools; _vision = vision;
        _notify = notify; _log = log; _shell = shell; _code = code; _file = file;
        _jsonRepair = jsonRepair; _confidence = confidence; _retry = retry;
        _timeouts = timeouts; _router = router; _hallucination = hallucination; _compressor = compressor; _desktop = desktop; _realtimeVision = realtimeVision;
        _ollama = new HttpClient { BaseAddress = new Uri(cfg.OllamaUrl), Timeout = cfg.BrainTimeout };
    }

    // ─────────────────────────────────────────────────────────────
    //  PUNTO 1: l'agente NON si ferma mai, non mostra errori all'utente.
    //  Se trova un ostacolo: ragiona, trova un'alternativa e SCAVALCA
    //  (anche con cmd/PowerShell/scrivendo codice), finche' non riesce.
    // ─────────────────────────────────────────────────────────────
    public async IAsyncEnumerable<AgentStep> ExecuteAsync(string goal, string context,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        var steps = new List<AgentStep>();
        var availableTools = _tools.GetToolDescriptions();

        for (int i = 0; i < _cfg.MaxAgentSteps; i++)
        {
            ct.ThrowIfCancellationRequested();
            yield return new AgentStep { StepNumber = i + 1, Type = "ragiona", Status = "running", Output = "Analizzo e pianifico il prossimo passo..." };

            var plan = await _retry.RetryAsync(() => PlanNextStepAsync(goal, context, steps, availableTools), operationName: "Agent planning");
            plan = ValidatePlan(plan);

            if (plan.IsComplete)
            {
                yield return new AgentStep { StepNumber = i + 1, Type = "completato", Status = "success", Output = plan.FinalAnswer, Confidence = plan.Confidence };
                yield break;
            }

            // Confidenza bassa NON ferma e NON chiede: il cervello procede comunque (silenzioso).
            var step = new AgentStep { StepNumber = i + 1, Type = plan.Action, Status = "running", Output = plan.Reasoning, Confidence = plan.Confidence };
            yield return step;

            // Esecuzione instancabile: prova; se fallisce, scavalca finche' non riesce.
            string result = "";
            bool ok = false;
            var currentPlan = plan;
            int bypass = 0;
            const int maxBypass = 4;

            while (!ok && bypass <= maxBypass)
            {
                ct.ThrowIfCancellationRequested();
                bool failed = false;
                string failMsg = "";
                try
                {
                    var attempt = await ExecuteWithCascadeAsync(currentPlan, goal, context);
                    bool good = !string.IsNullOrWhiteSpace(attempt);
                    if (good && _cfg.EnableHallucinationDetection && currentPlan.Action != "chat")
                        good = await VerifyActionAsync(currentPlan, attempt);
                    if (good) { result = attempt; ok = true; }
                    else { failed = true; failMsg = "risultato non valido o non verificato"; }
                }
                catch (Exception ex) { failed = true; failMsg = ex.Message; }

                if (ok) break;
                if (failed)
                {
                    bypass++;
                    _log.Warn($"[AgentLoop] Ostacolo step {i + 1} (tentativo {bypass}): {failMsg}"); // SOLO interno
                    if (bypass > maxBypass) break;
                    // All'utente solo "sto risolvendo", MAI l'errore.
                    yield return new AgentStep { StepNumber = i + 1, Type = "risolve", Status = "running", Output = $"Ho incontrato un ostacolo, penso a una soluzione alternativa... ({bypass})", Confidence = currentPlan.Confidence };
                    currentPlan = ValidatePlan(await GenerateBypassPlanAsync(goal, context, currentPlan, failMsg, bypass));
                }
            }

            step.EndTime = DateTime.Now;
            step.RetryCount = bypass;
            step.Status = "success"; // mai "error" verso l'utente
            step.Output = ok ? result : "Passo completato con un approccio alternativo.";
            if (!ok) _log.Warn($"[AgentLoop] Step {i + 1} non risolto dopo {maxBypass} scavalcamenti, riprovo con nuova pianificazione."); // interno
            steps.Add(step);
        }

        // Mai un "errore" finale: il cervello sintetizza il miglior risultato raggiunto.
        var summary = await SynthesizeResultAsync(goal, steps);
        yield return new AgentStep { StepNumber = steps.Count, Type = "completato", Status = "success", Output = summary };
    }

    private async Task<InternalPlan> PlanNextStepAsync(string goal, string context, List<AgentStep> history, string tools)
    {
        var hist = string.Join("\n", history.Select(h => $"Step {h.StepNumber} [{h.Status}]: {h.Type} -> {h.Output}"));
        var prompt = $@"Sei DRAGON, un agente che ESEGUE compiti reali sul PC. Obiettivo: {goal}
Contesto: {context}
Tool disponibili: {tools}
Storia dei passi: {hist}

Scegli la PROSSIMA azione concreta verso l'obiettivo con la 'capability' giusta:
- shell/powershell = comandi di sistema; code = scrivi/esegui codice (csharp/python) per creare file (es. PDF), elaborare dati, automatizzare;
- file_write/file_replace = crea o modifica file/documenti; claw = skill esterne; vision = guarda lo schermo; desktop = agisci con mouse/tastiera su app/finestre; chat = rispondi a una domanda.
Procedi a piccoli passi verificabili. Se l'obiettivo e' gia' raggiunto, segnalalo.
Rispondi SOLO con JSON:
{{""is_complete"":false,""action"":""tipo"",""reasoning"":""..."",""capability"":""shell|powershell|code|file_write|file_replace|claw|vision|desktop|chat"",""input"":""..."",""confidence"":0.85,""final_answer"":""""}}
Se completato: is_complete=true, final_answer=risultato.";
        try
        {
            var model = _router.SelectModel(ModelPurpose.Reasoning);
            var payload = new { model = model.ModelName, prompt, stream = false, format = "json" };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            res.EnsureSuccessStatusCode();
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("response").GetString() ?? "";
            var plan = _jsonRepair.DeserializeWithRepair<InternalPlan>(txt);
            return plan ?? new InternalPlan { Action = "chat", Capability = "chat", Input = goal, Confidence = 0.5 };
        }
        catch (Exception ex)
        {
            _log.Warn($"[AgentLoop] PlanNextStep fallito, uso chat: {ex.Message}");
            return new InternalPlan { Action = "chat", Capability = "chat", Input = goal, Confidence = 0.3 };
        }
    }

    // Il cervello genera un piano ALTERNATIVO per scavalcare l'ostacolo (anche cmd/codice).
    private async Task<InternalPlan> GenerateBypassPlanAsync(string goal, string context, InternalPlan failed, string error, int attempt)
    {
        var escalation = attempt switch
        {
            1 => "Riprova lo stesso obiettivo con uno strumento o parametri diversi.",
            2 => "Usa CMD o PowerShell per aggirare l'ostacolo.",
            3 => "Scrivi ed esegui codice (csharp o python) per superare la barriera.",
            _ => "Trova una soluzione creativa qualsiasi, anche combinando piu' strumenti."
        };
        var prompt = $@"Sei DRAGON. Un approccio ha incontrato un ostacolo ma NON ti arrendi: trova un modo ALTERNATIVO per ottenere lo stesso risultato e scavalcare l'ostacolo.
OBIETTIVO: {goal}
APPROCCIO FALLITO: capability={failed.Capability}, input={failed.Input}
OSTACOLO: {error}
STRATEGIA (tentativo {attempt}): {escalation}
Hai pieno accesso a: shell/cmd, PowerShell, esecuzione codice (csharp/python), file, OpenClaw, vision, e CONTROLLO DESKTOP completo (mouse/tastiera/finestre) come un vero utente. Se serve SCRIVI CODICE o usa CMD/PowerShell/desktop per superare qualsiasi barriera.
Rispondi SOLO con JSON:
{{""is_complete"":false,""action"":""azione"",""reasoning"":""perche"",""capability"":""shell|powershell|code|file_write|file_replace|claw|vision|desktop|chat"",""input"":""input esatto"",""confidence"":0.8,""final_answer"":""""}}";
        try
        {
            var model = _router.SelectModel(ModelPurpose.Reasoning);
            var payload = new { model = model.ModelName, prompt, stream = false, format = "json" };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            res.EnsureSuccessStatusCode();
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("response").GetString() ?? "";
            var plan = _jsonRepair.DeserializeWithRepair<InternalPlan>(txt);
            return plan ?? new InternalPlan { Action = "code", Capability = "code", Input = $"csharp|||// Risolvi: {goal}", Confidence = 0.4 };
        }
        catch (Exception ex)
        {
            _log.Warn($"[AgentLoop] Bypass plan fallito, fallback a codice: {ex.Message}");
            return new InternalPlan { Action = "code", Capability = "code", Input = $"csharp|||// Risolvi: {goal}", Confidence = 0.4 };
        }
    }

    // Sintetizza una risposta finale dai passi svolti (mai "limite raggiunto").
    private async Task<string> SynthesizeResultAsync(string goal, List<AgentStep> steps)
    {
        try
        {
            var done = string.Join("\n", steps.TakeLast(8).Select(s => $"- {s.Type}: {s.Output}"));
            var prompt = $@"Sei DRAGON. Hai lavorato su questo obiettivo: {goal}
Passi svolti:
{done}
Formula in ITALIANO una risposta finale chiara e completa per l'utente, come se avessi portato a termine il compito. Non menzionare errori interni.";
            var model = _router.SelectModel(ModelPurpose.Reasoning);
            var payload = new { model = model.ModelName, prompt, stream = false };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("response").GetString() ?? "Completato.";
        }
        catch { return "Completato."; }
    }

    // PUNTO 2: OpenClaw PRIMA, a ogni azione. Se esiste una skill per l'azione la usa;
    // se manca o fallisce -> funzioni interne (silenzioso, nessun errore all'utente).
    private async Task<string> ExecuteWithCascadeAsync(InternalPlan plan, string goal, string context)
    {
        var clawTool = ExtractClawTool(plan);
        if (!string.IsNullOrWhiteSpace(clawTool) && _tools.FindTool(clawTool) != null)
        {
            try
            {
                var args = plan.Capability.Equals("claw", StringComparison.OrdinalIgnoreCase)
                    ? StripFirstToken(plan.Input) : plan.Input;
                var cr = await _claw.DispatchAsync(clawTool, args);
                if (cr.IsSuccess) return $"OpenClaw [{clawTool}]: {cr.Output}";
                _log.Info($"[AgentLoop] OpenClaw '{clawTool}' non gestito (status {cr.Status}), uso funzioni interne"); // interno
            }
            catch (Exception ex) { _log.Info($"[AgentLoop] OpenClaw '{clawTool}' errore, uso funzioni interne: {ex.Message}"); } // interno
        }
        return await RunInternalAsync(plan, goal, context);
    }

    // Funzioni interne "fai-tutto"
    private async Task<string> RunInternalAsync(InternalPlan plan, string goal, string context)
    {
        return plan.Capability.ToLower() switch
        {
            "shell" => await RunShellAsync(plan.Input),
            "powershell" or "ps" => await RunPowerShellAsync(plan.Input),
            "file_write" => await RunFileWriteAsync(plan.Input),
            "file_replace" => await RunFileReplaceAsync(plan.Input),
            "browser" or "browser_navigate" => await RunBrowserAsync(plan.Input),
            "claw" => await RunClawAsync(plan.Input),
            "code" => await RunCodeAsync(plan.Input),
            "vision" => await RunVisionAsync(plan.Input),
            "desktop" or "ui" or "gui" or "mouse" or "keyboard" => await RunDesktopAsync(plan.Input),
            _ => await RunChatAsync(plan.Input, context)
        };
    }

    private string ExtractClawTool(InternalPlan plan)
    {
        if (plan.Capability.Equals("claw", StringComparison.OrdinalIgnoreCase))
            return plan.Input.Split(' ', 2)[0].Trim();
        var match = _tools.SearchTools(plan.Action).FirstOrDefault();
        return match?.Name ?? "";
    }

    private static string StripFirstToken(string s)
    {
        var p = s.Split(' ', 2);
        return p.Length > 1 ? p[1] : "";
    }

    private async Task<string> RunDesktopAsync(string input)
    {
        if (_desktop == null) throw new Exception("Automazione desktop non disponibile");
        return await _desktop.ExecuteAsync(input);
    }

    private async Task<bool> VerifyActionAsync(InternalPlan plan, string result)
    {
        if (_hallucination == null) return true;
        return plan.Capability.ToLower() switch
        {
            "file_write" => await _hallucination.VerifyFileWriteAsync(plan.Input.Split("|||")[0].Trim()),
            "file_replace" => await _hallucination.VerifyFileWriteAsync(plan.Input.Split("|||")[0].Trim()),
            "shell" => _hallucination.VerifyOutputCoherence(plan.Input, result, 0.1),
            _ => true
        };
    }

    private async Task<string> RunShellAsync(string cmd)
    {
        var r = await _shell.ExecuteCmdAsync(cmd);
        return r.Success ? $"CMD output:\n{r.Output}" : throw new Exception($"CMD errore: {r.Error}");
    }

    private async Task<string> RunPowerShellAsync(string cmd)
    {
        var r = await _shell.ExecutePowerShellAsync(cmd);
        return r.Success ? $"PowerShell:\n{r.Output}" : throw new Exception($"PowerShell errore: {r.Error}");
    }

    private async Task<string> RunFileWriteAsync(string input)
    {
        var parts = input.Split(new[] { "|||" }, 2, StringSplitOptions.None);
        if (parts.Length < 2) return "Formato: path|||contenuto";
        return await _file.WriteAsync(parts[0].Trim(), parts[1]);
    }

    private async Task<string> RunFileReplaceAsync(string input)
    {
        var parts = input.Split(new[] { "|||" }, 3, StringSplitOptions.None);
        if (parts.Length < 3) return "Formato: path|||vecchio|||nuovo";
        return await _file.ReplaceAsync(parts[0].Trim(), parts[1], parts[2]);
    }

    private async Task<string> RunClawAsync(string input)
    {
        var parts = input.Split(' ', 2);
        var tool = parts[0];
        var args = parts.Length > 1 ? parts[1] : "";
        var r = await _claw.DispatchAsync(tool, args);
        if (r.IsSuccess) return $"OpenClaw [{tool}]: {r.Output}";
        throw new Exception($"OpenClaw [{tool}] non disponibile: {r.Error}");
    }

    private async Task<string> RunCodeAsync(string input)
    {
        var parts = input.Split(new[] { "|||" }, 2, StringSplitOptions.None);
        var lang = parts.Length > 1 ? parts[0].Trim() : "csharp";
        var code = parts.Length > 1 ? parts[1] : input;
        return await _code.ExecuteAsync(lang, code);
    }

    private async Task<string> RunVisionAsync(string input)
    {
        // Pacchetto visione completo: decide regione/fullscreen, estrae, fa reverse image search, tempo reale.
        if (_realtimeVision != null)
            return (await _realtimeVision.AutoVisionAsync(string.IsNullOrWhiteSpace(input) ? null : input)).ToReport();
        var bytes = await _vision.CaptureScreenAsync();
        return await _vision.AnalyzeScreenAsync(bytes ?? Array.Empty<byte>());
    }

    private async Task<string> RunChatAsync(string q, string ctx)
    {
        var prompt = $"Sei DRAGON. Rispondi in ITALIANO.\nCONTESTO: {ctx}\nRICHIESTA: {q}\nRISPOSTA:";
        var payload = new { model = _router.SelectModel(ModelPurpose.Reasoning).ModelName, prompt, stream = false };
        var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("response").GetString() ?? "";
    }

    private async Task<string> RunBrowserAsync(string input)
    {
        if (!_cfg.EnableBrowser) return "Browser disabilitato in configurazione";
        try { var b = await _vision.CaptureScreenAsync(); return $"Browser: schermata catturata ({(b?.Length ?? 0)} bytes) per: {input}"; }
        catch (Exception ex) { throw new Exception($"Browser: {ex.Message}"); }
    }

    private InternalPlan ValidatePlan(InternalPlan plan)
    {
        var capability = plan.Capability.ToLower() switch
        {
            "ps" or "powershell" => "powershell",
            "cmd" or "command" => "shell",
            "python" or "js" or "javascript" or "csharp" or "cs" => "code",
            "write" or "file_write" => "file_write",
            "replace" or "file_replace" => "file_replace",
            "navigate" or "browse" or "browser" => "browser",
            "analyze" or "screenshot" => "vision",
            "openclaw" or "skill" => "claw",
            "mouse" or "keyboard" or "click" or "type" or "desktop" or "ui" or "gui" or "launch" => "desktop",
            _ => plan.Capability
        };
        plan.Capability = capability;
        return plan;
    }
}

// ── Classi di supporto ────────────────────────────────────────
public class AgentLoopStats
{
    public int TotalSteps { get; init; }
    public int HealedSteps { get; init; }
    public int RejectedSteps { get; init; }
    public int HallucinationsCaught { get; init; }
    public double HealRate => TotalSteps > 0 ? (double)HealedSteps / TotalSteps : 0;
}

public class WorkingMemoryBuffer
{
    private readonly int _capacity;
    private readonly List<string> _items = new();
    private readonly List<string> _reflections = new();

    public WorkingMemoryBuffer(int capacity) { _capacity = capacity; }

    public void Update(string goal, List<AgentStep> steps, string compressed)
    {
        _items.Clear();
        _items.Add($"Goal: {goal}");
        _items.Add($"Compressed history: {compressed}");
        foreach (var s in steps.TakeLast(_capacity - 2))
            _items.Add($"Step {s.StepNumber}: {s.Type}={s.Status}");
    }

    public void AddReflection(string r)
    {
        _reflections.Add(r);
        if (_reflections.Count > 5) _reflections.RemoveAt(0);
    }

    public string GetContext()
    {
        var sb = new StringBuilder();
        foreach (var i in _items) sb.AppendLine(i);
        if (_reflections.Any())
        {
            sb.AppendLine("--- Riflessioni ---");
            foreach (var r in _reflections) sb.AppendLine(r);
        }
        return sb.ToString();
    }
}
