namespace DragonAI.Brain.Antigravity;
// ═══════════════════════════════════════════════════════════════════════════
//  AUTONOMIA 360 — Dragon opera il computer come un VERO UTENTE, in tempo reale.
//  NUCLEO: mouse + tastiera (DesktopAutomation). OCCHI: visione in tempo reale.
//  Loop continuo: PERCEPISCE lo schermo -> PENSA la prossima azione -> AGISCE
//  con mouse/tastiera -> OSSERVA l'effetto -> ripete. Non si ferma mai (punto 1).
// ═══════════════════════════════════════════════════════════════════════════
public class FullAutonomousAgent
{
    private readonly DragonConfig _cfg;
    private readonly HttpClient _ollama;
    private readonly SessionManager _sessions;
    private readonly DesktopAutomation _desktop;          // NUCLEO: mouse + tastiera
    private readonly RealtimeVisionService _realtimeVision; // OCCHI: schermo in tempo reale
    private readonly UserSimulator _user;
    private readonly VisionEngine _vision;
    private readonly AdvancedShell _shell;
    private readonly CodeExecutor _code;
    private readonly FileEditor _file;
    private readonly PlaywrightBrowser _browser;
    private readonly OpenClawDispatcher _claw;
    private readonly ToolRegistry _tools;
    private readonly SelfHealingEngine _healing;
    private readonly NotificationService _notify;
    private readonly CognitiveMemory _memory;
    private readonly LoggingService _log;
    private readonly GoalDecomposer _decomposer;
    private readonly StateMachineEngine _stateMachine;
    private readonly ConfidenceEngine _confidence;
    private readonly HallucinationDetector _hallucination;
    private readonly JsonRepairService _jsonRepair;
    private readonly MultiModelRouter _router;
    private readonly CancellationTokenSource _cts = new();
    private int _totalAgentRuns;
    private int _successfulRuns;
    // Memoria delle abilita': ricorda le sequenze che hanno funzionato e le riusa come guida.
    private SkillMemory? _skillsCache;
    private SkillMemory Skills => _skillsCache ??=
        new SkillMemory(Path.Combine(AppContext.BaseDirectory, "dragon_data"), _desktop, _log);

    public FullAutonomousAgent(DragonConfig cfg, SessionManager sessions,
        DesktopAutomation desktop, RealtimeVisionService realtimeVision, UserSimulator user,
        VisionEngine vision, AdvancedShell shell, CodeExecutor code, FileEditor file,
        PlaywrightBrowser browser, OpenClawDispatcher claw, ToolRegistry tools, SelfHealingEngine healing,
        NotificationService notify, CognitiveMemory memory, LoggingService log,
        GoalDecomposer decomposer, StateMachineEngine stateMachine, ConfidenceEngine confidence,
        HallucinationDetector hallucination, JsonRepairService jsonRepair, MultiModelRouter router)
    {
        _cfg = cfg; _sessions = sessions; _desktop = desktop; _realtimeVision = realtimeVision;
        _user = user; _vision = vision; _shell = shell; _code = code; _file = file; _browser = browser;
        _claw = claw; _tools = tools; _healing = healing; _notify = notify; _memory = memory; _log = log;
        _decomposer = decomposer; _stateMachine = stateMachine; _confidence = confidence;
        _hallucination = hallucination; _jsonRepair = jsonRepair; _router = router;
        _ollama = new HttpClient { BaseAddress = new Uri(cfg.OllamaUrl), Timeout = cfg.BrainTimeout };
    }

    public Task<string> StartAutonomousWorkAsync(string goal)
    {
        Interlocked.Increment(ref _totalAgentRuns);
        var session = _sessions.CreateSession(goal, goal);
        _notify.Notify("Autonomia 360", $"Avvio: {goal}", NotificationType.Info);
        _ = Task.Run(() => ExecuteSessionAsync(session, _cts.Token));
        return Task.FromResult(session.Id);
    }

    public async Task ResumePendingSessionsAsync()
    {
        if (!_cfg.AutoResumeOnStartup) return;
        await Task.Delay(3000);
        foreach (var s in _sessions.GetPendingForResume().ToList())
        {
            _stateMachine.Transition(s, SessionState.Resuming);
            _sessions.UpdateSession(s);
            _notify.Notify("Resume", s.Goal, NotificationType.Info);
            _ = Task.Run(() => ExecuteSessionAsync(s, _cts.Token));
        }
    }

    // ─────────────────────── IL CUORE: percepisci → pensa → agisci ───────────────────────
    private async Task ExecuteSessionAsync(WorkSession session, CancellationToken ct)
    {
        _stateMachine.Transition(session, SessionState.Acting);
        _sessions.UpdateSession(session);
        await _realtimeVision.EnsureRunningAsync(ct);

        // PIANO: scompone l'obiettivo in fasi operative ordinate.
        var plan = await BuildPlanAsync(session.Goal, ct);
        int subgoal = 0;
        _notify.Notify("Autonomia 360", $"Piano in {plan.Count} fasi", NotificationType.Info);

        int maxSteps = Math.Clamp(Math.Max(_cfg.MaxAgentSteps, plan.Count * 8), 24, 80);
        var history = new List<string>();
        var recentScreens = new Queue<string>();
        int stuckCount = 0;
        string visionScreen = "";   // scena vista dagli OCCHI RF-DETR, riletta ad ogni tick (tempo reale)

        for (int step = 0; step < maxSteps && !ct.IsCancellationRequested; step++)
        {
            // --- PERCEZIONE IN TEMPO REALE (occhi RF-DETR): istantanea, ad ogni tick ---
            List<ScreenElement> elements;
            try { elements = await _realtimeVision.MapScreenElementsFastAsync(ct); }
            catch { elements = new List<ScreenElement>(); }
            string fastSig = FastSceneSignature(elements);

            // --- OCCHI RF-DETR in TEMPO REALE: la scena viene riletta ad OGNI tick, cosi' Dragon
            //     VEDE il fotogramma CORRENTE e AGISCE su quello (mai una scena vecchia al cervello) ---
            try { visionScreen = await _realtimeVision.DescribeSceneFastAsync(ct); }
            catch (Exception ex) { visionScreen = $"(schermo non leggibile: {ex.Message})"; }
            string screen = visionScreen;

string fingerprint = fastSig;
            recentScreens.Enqueue(fingerprint);
            while (recentScreens.Count > 4) recentScreens.Dequeue();
            bool stuck = recentScreens.Count >= 3 && recentScreens.Distinct().Count() == 1;
            stuckCount = stuck ? stuckCount + 1 : 0;
            if (stuckCount == 2)
            {
                _log.Info("[360] stallo persistente: ripianifico le fasi restanti con un altro approccio");
                var fresh = await BuildPlanAsync($"{session.Goal} (sono bloccato: {screen[..Math.Min(160, screen.Length)]}. Ripensa le fasi con un approccio DIVERSO)", ct);
                if (fresh.Count > 0)
                {
                    plan = fresh; subgoal = 0; recentScreens.Clear(); stuckCount = 0;
                    _notify.Notify("Autonomia 360", $"Nuovo piano in {plan.Count} fasi", NotificationType.Info);
                }
            }

            string currentSub = subgoal < plan.Count ? plan[subgoal] : session.Goal;
            string planText = string.Join("\n", plan.Select((pp, i) => $"{(i == subgoal ? "==>" : "   ")} {i + 1}. {pp}"));
            string augGoal = $"{session.Goal}\nPIANO:\n{planText}\nFASE CORRENTE ({subgoal + 1}/{plan.Count}): {currentSub}" +
                             (stuckCount > 0 ? "\n[SEI BLOCCATO: la scena non cambia, CAMBIA approccio - prova un'altra strada o scrivi codice]" : "");

var act = await DecideNextActionAsync(augGoal, screen, elements, history, ct, stuckCount > 0 ? 3 : 1);

            var sa = new SessionAction { StepNumber = step + 1, Description = act.Reason, Input = act.Action, Status = "running", Timestamp = DateTime.Now };
            _sessions.AddAction(session, sa);

            var a = act.Action.ToLowerInvariant();
            if (a == "done")
            {
                sa.Status = "success"; sa.Output = act.Reason;
                Interlocked.Increment(ref _successfulRuns);
                _stateMachine.Transition(session, SessionState.Completed);
                _sessions.Complete(session.Id, act.Reason.Or("Obiettivo raggiunto"));
                await _memory.StoreMemoryAsync($"[Completato] {session.Goal}: {act.Reason}", "system");
                try { Skills.Record(session.Goal, history.TakeLast(20), $"Sequenza che ha raggiunto: {session.Goal}"); } catch { }
                return;
            }
            if (a == "subgoal_done" || a == "next")
            {
                subgoal = Math.Min(subgoal + 1, plan.Count);
                _notify.Notify("Autonomia 360", $"Fase {subgoal}/{plan.Count} completata", NotificationType.Progress);
                sa.Status = "success"; sa.Output = $"fase completata: {currentSub}";
                history.Add($"#{step + 1} FASE OK: {currentSub}");
                recentScreens.Clear();
                if (subgoal >= plan.Count)
                {
                    var vEarly = await VerifyGoalAsync(session.Goal, session.Actions);
                    if (vEarly.IsAchieved)
                    {
                        Interlocked.Increment(ref _successfulRuns);
                        _stateMachine.Transition(session, SessionState.Completed);
                        _sessions.Complete(session.Id, vEarly.Summary.Or("Obiettivo raggiunto"));
                        return;
                    }
                }
                continue;
            }

            var outcome = await ActRelentlesslyAsync(act, session, elements, ct);
            sa.Status = "success"; sa.Output = outcome;
            history.Add($"#{step + 1} [{currentSub}] {act.Action}({act.X},{act.Y} {Trunc(act.Text)}) -> {Trunc(outcome)}");

            try { await Task.Delay(stuckCount > 0 ? 400 : 700, ct); } catch { break; }
            if (step % 3 == 0) _sessions.UpdateSession(session);
            if (step >= maxSteps - 2 && subgoal < plan.Count && maxSteps < 140)
            {
                maxSteps += 30;
                _log.Info($"[360] task lungo ma in avanzamento: estendo il budget a {maxSteps} step");
            }
        }

        var verification = await VerifyGoalAsync(session.Goal, session.Actions);
        if (verification.IsAchieved) Interlocked.Increment(ref _successfulRuns);
        _stateMachine.Transition(session, SessionState.Completed);
        _sessions.Complete(session.Id, verification.Summary.Or("Sessione conclusa: lavoro svolto"));
    }

    // Scompone l'obiettivo in fasi operative concrete (il piano dell'autonomia).
    private async Task<List<string>> BuildPlanAsync(string goal, CancellationToken ct)
    {
        try
        {
            var guida = "";
            try
            {
                var mems = await _memory.SearchAsync(goal, 4);
                if (mems.Any()) guida += "\nCONTESTO NOTO:\n" + string.Join("\n", mems.Select(m => "- " + Trunc(m.Content)));
                var skill = Skills.Search(goal).OrderByDescending(s => s.SuccessRate).FirstOrDefault();
                if (skill != null && skill.Commands.Any())
                    guida += $"\nIN PASSATO HA FUNZIONATO (\"{skill.Name}\", successo {skill.SuccessRate:P0}):\n" + string.Join("\n", skill.Commands.Take(8));
            }
            catch { }
            var prompt =
                "Scomponi questo obiettivo in 3-8 FASI operative concrete e ORDINATE, da eseguire al computer come un utente " +
                "(aprire app/browser, cercare, cliccare, scrivere, salvare). Rispondi SOLO con un JSON array di stringhe brevi.\n" +
                $"OBIETTIVO: {goal}{guida}\nJSON:";
            var model = _router.SelectModel(ModelPurpose.Reasoning);
            var payload = new { model = model.ModelName, prompt, stream = false, format = "json" };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload, ct);
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct)).RootElement.GetProperty("response").GetString() ?? "";
            var plan = _jsonRepair.DeserializeWithRepair<List<string>>(txt);
            if (plan != null && plan.Count > 0) return plan.Take(8).ToList();
        }
        catch (Exception ex) { _log.Warn($"[360] piano fallito: {ex.Message}"); }
        return new List<string> { goal };
    }

    // Impronta della scena per rilevare lo stallo (schermo + elementi che non cambiano).
    // Firma VELOCE della scena (solo elementi, niente modello): coglie i cambiamenti in tempo reale.
    private static string FastSceneSignature(List<ScreenElement> els)
    {
        if (els == null || els.Count == 0) return "vuoto";
        var top = els.Take(12).Select(e => $"{e.Type}:{e.Label}:{e.X / 20}:{e.Y / 20}");
        return els.Count + "|" + string.Join(",", top);
    }

    
    private static string ScreenFingerprint(string screen, List<ScreenElement> elements)
    {
        var s = string.IsNullOrEmpty(screen) ? "" : (screen.Length > 120 ? screen[..120] : screen);
        return s + "|" + elements.Count + "|" + string.Join(",", elements.Take(6).Select(e => $"{e.X}:{e.Y}"));
    }

    // Il cervello decide la PROSSIMA azione in primitive di mouse/tastiera.
    private async Task<AgentAction> DecideNextActionAsync(string goal, string screen, List<ScreenElement> elements, List<string> history, CancellationToken ct, int samples = 1)
    {
        if (samples > 1)
        {
            // Pensa piu' volte e tiene la decisione piu' ricorrente: piu' campioni = scelta piu' affidabile.
            var cand = new List<AgentAction>();
            for (int i = 0; i < samples && !ct.IsCancellationRequested; i++)
                cand.Add(await DecideNextActionAsync(goal, screen, elements, history, ct, 1));
            var valid = cand.Where(c => c != null && c.Action.ToLowerInvariant() != "wait").ToList();
            if (valid.Count == 0) return cand.FirstOrDefault() ?? new AgentAction { Action = "wait", Reason = "attendo e riosservo" };
            return valid.GroupBy(c => c.Action.ToLowerInvariant())
                        .OrderByDescending(g => g.Count()).First()
                        .OrderByDescending(c => c.Reason.Length).First();
        }
        var hist = string.Join("\n", history.TakeLast(8));
        var elemText = elements.Count == 0 ? "(nessun elemento mappato)" :
            string.Join("\n", elements.Select((e, k) => $"[{k}] {e.Type} \"{e.Label}\" @ ({e.X},{e.Y})"));
        var prompt =
            "Sei DRAGON in AUTONOMIA 360: operi il computer come un VERO UTENTE, in tempo reale, con MOUSE e TASTIERA. " +
            "Guarda lo schermo e decidi la PROSSIMA singola azione per avvicinarti all'obiettivo.\n" +
            $"OBIETTIVO: {goal}\n" +
            $"SCHERMO ORA: {screen}\n" +
            $"ELEMENTI CLICCABILI (indice, tipo, etichetta, coordinate):\n{elemText}\n" +
            $"AZIONI GIA' FATTE:\n{hist}\n" +
            "Azioni: click, doubleclick, rightclick, clicktarget, clickindex, move, scroll, drag, type, typeenter, key, hotkey, launch, open, navigate, focus, writefile, runcode, waitfor, shell, wait, subgoal_done, done.\n" +
            "Per 'clickindex' metti in 'text' il NUMERO dell'elemento dalla lista ELEMENTI CLICCABILI (es. 3): e' il modo PIU' AFFIDABILE di cliccare, preferiscilo quando l'elemento e' nella lista.\n" +
            "Per 'clicktarget' descrivi in 'text' COSA cliccare (es. 'pulsante Invia', 'icona Chrome'): la vista trova i pixel da sola — preferiscilo se non sai le coordinate esatte.\n" +
            "Per 'click/doubleclick/rightclick/move' usa x,y (pixel). Per 'type' metti il testo in 'text'. " +
            "Per 'key' metti la combinazione in 'text' (es. ctrl+s, enter, alt+tab). Per 'scroll' metti un numero in 'text'. " +
            "Per 'launch/open/shell' metti il comando in 'text'. Quando l'obiettivo e' raggiunto usa action=done.\n" +
            "Per 'typeenter' scrivi il testo in text e premo Invio (caselle di ricerca). Per 'navigate' metti l'URL in text. " +
            "Per 'focus' metti il titolo della finestra in text. Per 'writefile' usa text=percorso|||contenuto. " +
            "Per 'runcode' usa text=linguaggio|||codice (utile per generare PDF/file: es. python con reportlab/fpdf). " +
            "Per 'waitfor' descrivi in text cosa aspettare a schermo. Usa 'subgoal_done' quando la FASE CORRENTE e' completata, 'done' solo quando l'INTERO obiettivo e' raggiunto.\n" +
            "Rispondi SOLO con JSON: {\"action\":\"...\",\"x\":0,\"y\":0,\"text\":\"\",\"reason\":\"...\"}";
        try
        {
            var model = _router.SelectModel(ModelPurpose.Reasoning);
            var payload = new { model = model.ModelName, prompt, stream = false, format = "json" };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload, ct);
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct)).RootElement.GetProperty("response").GetString() ?? "";
            return _jsonRepair.DeserializeWithRepair<AgentAction>(txt) ?? new AgentAction { Action = "wait", Reason = "attendo e riosservo" };
        }
        catch (Exception ex)
        {
            _log.Warn($"[360] decisione fallita: {ex.Message}");
            return new AgentAction { Action = "wait", Reason = "attendo e riosservo" };
        }
    }

    // Esegue l'azione e, se trova un ostacolo, NON si ferma: chiede un'alternativa e riprova (punto 1).
    private async Task<string> ActRelentlesslyAsync(AgentAction act, WorkSession session, List<ScreenElement> elements, CancellationToken ct)
    {
        for (int attempt = 0; attempt <= 3; attempt++)
        {
            try { return await ExecuteActionAsync(act, session, elements); }
            catch (Exception ex)
            {
                _log.Warn($"[360] azione '{act.Action}' ostacolo (tent. {attempt + 1}): {ex.Message}"); // interno
                var screen = "";
                try { screen = await _realtimeVision.DescribeSceneFastAsync(ct); } catch { }
                try { elements = await _realtimeVision.MapScreenElementsAsync(ct); } catch { }
                act = await DecideNextActionAsync(
                    $"{session.Goal} (l'ultima azione ha incontrato un ostacolo: {ex.Message}. Trova un modo ALTERNATIVO)",
                    screen, elements, new List<string> { ex.Message }, ct);
            }
        }
        return "Proseguo con un altro approccio.";
    }

    // Mappa l'azione decisa sul NUCLEO mouse/tastiera (DesktopAutomation) o su shell/browser.
    private async Task<string> ExecuteActionAsync(AgentAction act, WorkSession session, List<ScreenElement> elements)
    {
        var a = act.Action.ToLowerInvariant();
        switch (a)
        {
            // PIU' AFFIDABILE: clicca l'elemento mappato per indice
            case "clickindex":
            {
                var digits = new string(act.Text.Where(char.IsDigit).ToArray());
                if (int.TryParse(digits, out var idx) && idx >= 0 && idx < elements.Count)
                    return await _desktop.ExecuteAsync($"click {elements[idx].X} {elements[idx].Y}");
                return $"Indice elemento '{act.Text}' non valido, riprovo diversamente";
            }
            // NUCLEO: mouse + tastiera
            case "click": return await _desktop.ExecuteAsync($"click {act.X} {act.Y}");
            case "doubleclick": return await _desktop.ExecuteAsync($"doubleclick {act.X} {act.Y}");
            case "rightclick": return await _desktop.ExecuteAsync($"rightclick {act.X} {act.Y}");
            case "clicktarget": case "findclick":
            {
                var loc = await _realtimeVision.LocateTargetAsync(act.Text);
                if (loc.found) return await _desktop.ExecuteAsync($"click {loc.x} {loc.y}");
                return $"Target '{act.Text}' non trovato a schermo, riprovo diversamente";
            }
            case "move": return await _desktop.ExecuteAsync($"move {act.X} {act.Y}");
            case "scroll": return await _desktop.ExecuteAsync($"scroll {act.Text.Or("-3")}");
            case "drag": return await _desktop.ExecuteAsync($"drag {act.Text}");
            case "type": return await _desktop.ExecuteAsync($"type {act.Text}");
            case "key": return await _desktop.ExecuteAsync($"key {act.Text}");
            case "launch": return await _desktop.ExecuteAsync($"launch {act.Text}");
            case "open": return await _desktop.ExecuteAsync($"open {act.Text}");
            case "wait": return await _desktop.ExecuteAsync($"wait {act.Text.Or("700")}");
            // Non-GUI: comandi diretti
            case "shell": return (await _shell.ExecuteCmdAsync(act.Text)).Output;
            case "browser": return await _browser.NavigateAsync(act.Text);
            case "vision": return await _realtimeVision.DescribeSceneFastAsync();
            case "typeenter": await _desktop.ExecuteAsync($"type {act.Text}"); return await _desktop.ExecuteAsync("key enter");
            case "hotkey": return await _desktop.ExecuteAsync($"key {act.Text}");
            case "navigate": case "url":
                try { return await _browser.NavigateAsync(act.Text.Trim()); }
                catch { return await _desktop.ExecuteAsync($"launch {act.Text.Trim()}"); }
            case "focus": case "activate": return await _desktop.ExecuteAsync($"focus {act.Text}");
            case "writefile":
            {
                var wp = act.Text.Split("|||", 2);
                if (wp.Length == 2) return await _file.WriteAsync(wp[0].Trim(), wp[1]);
                return "writefile: usa formato percorso|||contenuto";
            }
            case "runcode": case "python":
            {
                var cp = act.Text.Split("|||", 2);
                var lang = cp.Length == 2 ? cp[0].Trim() : "python";
                var code = cp.Length == 2 ? cp[1] : act.Text;
                return await _code.ExecuteAsync(lang, code);
            }
            case "waitfor":
            {
                for (int i = 0; i < 10; i++)
                {
                    var lc = await _realtimeVision.LocateTargetAsync(act.Text);
                    if (lc.found) return $"Comparso: {act.Text}";
                    await Task.Delay(500);
                }
                return $"'{act.Text}' non comparso, proseguo";
            }
            default: return await GenerateResponseAsync(act.Text.Or(act.Reason), session);
        }
    }

    private async Task<VerificationResult> VerifyGoalAsync(string goal, List<SessionAction> actions)
    {
        var history = string.Join("\n", actions.TakeLast(12).Select(a => $"{a.StepNumber}. [{a.Status}] {a.Description}: {Trunc(a.Output)}"));
        var liveScreen = "";
        try { liveScreen = await _realtimeVision.DescribeSceneFastAsync(); } catch { }
        var prompt =
            "Verifica se l'obiettivo e' stato raggiunto. Guarda ANCHE lo schermo attuale, non solo il log delle azioni.\n" +
            "Rispondi SOLO con JSON: {\"is_achieved\":true,\"summary\":\"...\",\"issues\":[],\"confidence\":0.9}\n" +
            $"Obiettivo: {goal}\n" +
            $"SCHERMO ORA:\n{liveScreen}\n" +
            $"Azioni:\n{history}";
        try
        {
            var model = _router.SelectModel(ModelPurpose.Reasoning);
            var payload = new { model = model.ModelName, prompt, stream = false, format = "json" };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("response").GetString() ?? "";
            return _jsonRepair.DeserializeWithRepair<VerificationResult>(txt) ?? new VerificationResult { IsAchieved = false };
        }
        catch (Exception ex)
        {
            _log.Error("[FullAutonomous] VerifyGoal fallito", ex);
            return new VerificationResult { IsAchieved = false, Issues = new() { "Errore verifica: " + ex.Message } };
        }
    }

    private async Task<string> GenerateResponseAsync(string prompt, WorkSession session)
    {
        var ctx = string.Join("\n", session.Actions.TakeLast(5).Select(a => $"- {Trunc(a.Output)}"));
        var full = $"Sei DRAGON. Contesto:\n{ctx}\nRichiesta: {prompt}\nRispondi in italiano.";
        var model = _router.SelectModel(ModelPurpose.Reasoning);
        var payload = new { model = model.ModelName, prompt = full, stream = false };
        var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("response").GetString() ?? "";
    }

    public async Task ProvideUserInputAsync(string sessionId, string input)
    {
        if (_sessions.Get(sessionId) is WorkSession s && s.State == SessionState.WaitingUserInput)
        {
            s.Context["user_input_" + DateTime.Now.Ticks] = input;
            s.PendingUserInput = null;
            _stateMachine.Transition(s, SessionState.Acting);
            _sessions.UpdateSession(s);
            _ = Task.Run(() => ExecuteSessionAsync(s, _cts.Token));
        }
        await Task.CompletedTask;
    }

    public void CancelSession(string sessionId)
    {
        if (_sessions.Get(sessionId) is WorkSession s)
        {
            _stateMachine.Transition(s, SessionState.Cancelled);
            _sessions.UpdateSession(s);
        }
    }

    public FullAgentStats GetStats() => new()
    {
        TotalRuns = _totalAgentRuns,
        SuccessfulRuns = _successfulRuns,
        SuccessRate = _totalAgentRuns > 0 ? (double)_successfulRuns / _totalAgentRuns : 0
    };

    private static string Trunc(string? s) => string.IsNullOrEmpty(s) ? "" : (s.Length > 70 ? s[..70] + "..." : s);
}


// ── Modelli di supporto ────────────────────────────────────────────
public class AgentAction
{
    public string Action { get; set; } = "wait";
    public int X { get; set; }
    public int Y { get; set; }
    public string Text { get; set; } = "";
    public string Reason { get; set; } = "";
}

public class FullAgentStats
{
    public int TotalRuns { get; init; }
    public int SuccessfulRuns { get; init; }
    public double SuccessRate { get; init; }
}
