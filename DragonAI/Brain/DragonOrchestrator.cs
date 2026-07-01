// ════════════════════════════════════════════════════════════════════════════
namespace DragonAI.Brain;
/// <summary>
/// IL SISTEMA NERVOSO del Cervello Cognitivo Unificato.
///
/// Dragon Orchestrator non è il centro dell'architettura né il controllore del
/// progetto: è il sistema nervoso del Cervello, completamente integrato ad esso.
/// Come il sistema nervoso umano trasporta informazioni fra il cervello e il
/// resto del corpo senza prendere decisioni autonome, questa classe:
///
///   · TRASMETTE   — via afferente: ogni stimolo (messaggi, eventi) sale al Cervello;
///   · DISTRIBUISCE— via efferente: le direttive del Cervello raggiungono gli effettori
///                   (OpenClaw, Antigravity, autonomia 360, shell, codice, visione);
///   · SINCRONIZZA — il battito di supervisione attraversa tutto il corpo e riporta
///                   al Cervello lo stato reale di ogni componente;
///   · ESEGUE      — le direttive, riportando ogni esito al Cervello, che valuta
///                   e decide se proseguire l'escalation. Mai il contrario.
///
/// L'unico automatismo locale è il gate di attivazione (parola chiave / saluto):
/// un arco riflesso spinale, non una decisione cognitiva.
/// </summary>
public class DragonOrchestrator
{
    private readonly UnifiedCognitiveBrain _brain;      // IL centro: ogni decisione nasce qui
    private readonly DragonConversationGate _gate;      // riflesso spinale di attivazione
    private readonly OpenClawDispatcher _claw;          // effettore: skill esterne
    private readonly AntigravityCore? _antigravity;     // effettore: agenti/squadre/swarm
    private readonly AutonomyEngine _autonomy;          // effettore: task in background
    private readonly FullAutonomousAgent _full;         // effettore: autonomia 360
    private readonly AdvancedShell _shell;              // effettore: cmd/PowerShell
    private readonly CodeExecutor _code;                // effettore: esecuzione codice
    private readonly ParallelAIEngine _ai;              // usato SOLO nelle routine motorie di bypass
    private readonly RealtimeVisionService _vision;     // effettore sensoriale: occhi
    private readonly LoggingService _log;

    public DragonOrchestrator(
        UnifiedCognitiveBrain brain, DragonConversationGate gate, OpenClawDispatcher claw,
        AutonomyEngine autonomy, FullAutonomousAgent full, AdvancedShell shell, CodeExecutor code,
        ParallelAIEngine ai, RealtimeVisionService vision, LoggingService log,
        AntigravityCore? antigravity = null)
    {
        _brain = brain; _gate = gate; _claw = claw; _autonomy = autonomy; _full = full;
        _shell = shell; _code = code; _ai = ai; _vision = vision; _log = log;
        _antigravity = antigravity;

        // Il sistema nervoso si innesta sul Cervello: da questo momento le vie
        // afferenti ed efferenti sono operative e il Cervello può agire sul corpo.
        _brain.AttachNervousSystem(this);
    }

    public bool IsActive => _gate.IsActive;

    // Introspezione: inoltra la domanda al Cervello ("cosa sai/non sai/stai facendo
    // e perché") — il sistema nervoso non ha un proprio modello di sé.
    public Task<string> ExplainSelfAsync(string? about = null) => _brain.ExplainSelfAsync(about);

    /// <summary>Avvia un task in background con l'autonomia (per "full").</summary>
    public Task RunBackgroundAsync(string goal) => _autonomy.StartTaskAsync(goal, "");

    // ═══════════ VIA AFFERENTE + VIA EFFERENTE: il ciclo completo ═══════════
    // 1. Riflesso spinale (gate) — 2. lo stimolo SALE al Cervello, che percepisce,
    // comprende e genera la strategia — 3. le direttive SCENDONO agli effettori,
    // ogni esito risale al Cervello che decide se proseguire — 4. il Cervello
    // compone la risposta e consolida. Qui non si decide nulla: si trasporta.
    public async Task<DragonReply> HandleAsync(
        string userMessage, IReadOnlyList<Attachment>? attachments = null, CancellationToken ct = default)
    {
        userMessage ??= "";

        // 1) ARCO RIFLESSO DI ATTIVAZIONE (parola chiave / saluto)
        if (!_gate.IsActive)
        {
            if (!_gate.ContainsTrigger(userMessage))
                return new DragonReply { Handled = false };   // Dragon dorme: nessuna risposta
            _gate.Activate();
            _log.Info("[SistemaNervoso] Attivato per parola chiave.");
            userMessage = _gate.Strip(userMessage);
            if (string.IsNullOrWhiteSpace(userMessage))
                return new DragonReply { Handled = true, Text = "Ci sono. Dimmi pure." };
        }
        else if (_gate.IsFarewell(userMessage))
        {
            _gate.Deactivate();
            return new DragonReply { Handled = true, Text = "A dopo! Richiamami quando vuoi.", ConversationEnded = true };
        }

        var reply = new DragonReply { Handled = true, Mode = "chat" };

        // 2) VIA AFFERENTE: lo stimolo sale al Cervello, che decide.
        var stimulus = new BrainStimulus { Source = "user", Content = userMessage, Attachments = attachments };
        BrainDecision decision;
        try { decision = await _brain.DecideAsync(stimulus); }
        catch (Exception ex)
        {
            _log.Error($"[SistemaNervoso] Il Cervello non ha potuto decidere: {ex.Message}");
            reply.Text = "Ho avuto un intoppo momentaneo, riprova.";
            return reply;
        }

        // Riflesso mnemonico: risposta già consolidata, nessuna nuova cognizione.
        if (decision.Session.CachedAnswer != null)
        {
            reply.Text = decision.Session.CachedAnswer;
            return reply;
        }

        // 3) VIA EFFERENTE: le direttive del Cervello vengono distribuite agli
        //    effettori, in ordine di piano. Ogni esito risale al Cervello, che
        //    valuta e decide se proseguire l'escalation o fermarsi.
        string esecuzione = "";
        foreach (var directive in decision.Plan)
        {
            var result = await ExecuteDirectiveAsync(directive, decision, ct);
            var proceed = await _brain.EvaluateOutcomeAsync(decision, directive, result);
            if (result.Success && !directive.IsPreparatory)
            {
                esecuzione = result.Output;
                reply.Mode = ModeFor(directive.Type);
                reply.ToolsUsed.Add(result.ExecutedBy);
                break;
            }
            if (!proceed) break;
        }
        if (decision.RequiresAction && string.IsNullOrWhiteSpace(esecuzione) && decision.Outcomes.Any(o => !o.Success))
            esecuzione = decision.Outcomes.Last().Output;   // il Cervello vedrà comunque l'ultimo esito

        // 4) RISPOSTA E CONSOLIDAMENTO: di nuovo compiti del Cervello.
        try
        {
            var (text, quality) = await _brain.ComposeAnswerAsync(decision, esecuzione);
            reply.Text = string.IsNullOrWhiteSpace(text) ? "(nessuna risposta)" : text;
            await _brain.ConsolidateAsync(decision, reply.Text, esecuzione, quality);
        }
        catch (Exception ex)
        {
            _log.Error($"[SistemaNervoso] Composizione risposta fallita: {ex.Message}");
            reply.Text = string.IsNullOrWhiteSpace(esecuzione) ? "Ho avuto un intoppo momentaneo, riprova." : esecuzione;
        }
        return reply;
    }

    // ═══════════ ESECUZIONE DELLE DIRETTIVE (via efferente) ═══════════
    // Il sistema nervoso conosce gli effettori; il PERCHÉ e il QUANDO restano
    // scritti nella direttiva, decisi dal Cervello.
    public async Task<DirectiveResult> ExecuteDirectiveAsync(BrainDirective directive, BrainDecision? decision, CancellationToken ct)
    {
        var result = new DirectiveResult { DirectiveId = directive.Id };
        var sw = Stopwatch.StartNew();
        _log.Info($"[SistemaNervoso] Eseguo direttiva del Cervello: {directive}");
        try
        {
            switch (directive.Type)
            {
                case DirectiveType.OsservaVista:
                    await _vision.EnsureRunningAsync(ct);
                    result.Success = true; result.Output = "vista in tempo reale attiva"; result.ExecutedBy = "vision";
                    break;

                case DirectiveType.EseguiSkill:
                {
                    var cr = await _claw.DispatchAsync(directive.Payload, directive.Goal);
                    result.Success = cr.IsSuccess;
                    result.Output = string.IsNullOrWhiteSpace(cr.Output) ? (cr.IsSuccess ? "Fatto." : "") : cr.Output;
                    result.Error = cr.IsSuccess ? null : cr.Error;
                    result.ExecutedBy = $"openclaw:{directive.Payload}";
                    break;
                }

                case DirectiveType.EseguiAntigravity:
                {
                    if (_antigravity == null) { result.Success = false; result.Error = "Antigravity non disponibile"; break; }
                    var context = decision?.Session.Context ?? "";
                    var steps = decision?.Session.Intent.EstimatedSteps ?? 1;
                    var esito = await _antigravity.ExecuteAsync(directive.Goal, context, steps, directive.Payload);
                    result.Success = !string.IsNullOrWhiteSpace(esito) && !LooksBlocked(esito);
                    result.Output = esito ?? "";
                    result.ExecutedBy = "antigravity";
                    break;
                }

                case DirectiveType.SquadraMultiAgente:
                {
                    var team = await _brain.RunMultiAgentSquadAsync(directive.Goal, decision?.Session.Context ?? "", ct);
                    result.Success = !string.IsNullOrWhiteSpace(team);
                    result.Output = string.IsNullOrWhiteSpace(team) ? "" : $"[Squadra multi-agente] {team}";
                    result.ExecutedBy = "multiagent";
                    break;
                }

                case DirectiveType.EseguiAutonomia360:
                {
                    var esito = await _full.StartAutonomousWorkAsync(directive.Goal);
                    result.Success = !LooksBlocked(esito);
                    result.Output = string.IsNullOrWhiteSpace(esito) ? "Completato in autonomia." : esito;
                    result.ExecutedBy = "autonomy360";
                    break;
                }

                case DirectiveType.PienoControllo:
                    result.Output = await EscalateToFullControlAsync(directive.Goal, ct);
                    result.Success = !LooksBlocked(result.Output);
                    result.ExecutedBy = "fullcontrol";
                    break;

                case DirectiveType.ModificaPiattaforma:
                    result.Output = await _brain.GenerateSelfPatchAsync(directive.Goal, directive.Payload);
                    result.Success = !result.Output.Contains("non riuscita", StringComparison.OrdinalIgnoreCase);
                    result.ExecutedBy = "selfpatch";
                    break;

                case DirectiveType.AvviaSistema:
                    _brain.StartCoreSystems();
                    result.Success = true; result.Output = "sottosistemi di background avviati"; result.ExecutedBy = "startup";
                    break;

                case DirectiveType.Ottimizza:
                    _brain.ClearCognitiveCache();
                    GC.Collect(2, GCCollectionMode.Optimized, blocking: false);
                    result.Success = true; result.Output = "cache cognitiva liberata, memoria compattata"; result.ExecutedBy = "optimizer";
                    break;

                case DirectiveType.AutoRiparazione:
                    result.Output = await _brain.RunSelfRepairAsync(directive.Payload);
                    result.Success = !result.Output.Contains("Errore", StringComparison.OrdinalIgnoreCase)
                                     && !result.Output.Contains("non risolto", StringComparison.OrdinalIgnoreCase);
                    result.ExecutedBy = "selfrepair";
                    break;

                default:
                    result.Success = false; result.Error = $"direttiva sconosciuta: {directive.Type}";
                    break;
            }
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Error = ex.Message;
            _log.Warn($"[SistemaNervoso] Effettore {directive.Type} eccezione: {ex.Message}");
        }
        result.Duration = sw.Elapsed;
        return result;
    }

    // ═══════════ SINCRONIZZAZIONE: il battito attraversa il corpo ═══════════
    // Chiamata dal Cervello ad ogni battito di supervisione: il sistema nervoso
    // percorre la mappa dell'ecosistema, interroga la sonda di ogni componente e
    // riporta al Cervello l'istantanea aggiornata — informazione, non giudizio.
    public Task<EcosystemSnapshot> SynchronizeAsync()
    {
        return Task.Run(() =>
        {
            var failures = _brain.Ecosystem.HeartbeatAll();
            foreach (var f in failures)
                _log.Debug($"[SistemaNervoso] Componente non risponde: {f.Id} ({f.LastError})");
            return _brain.Ecosystem.Snapshot();
        });
    }

    private static bool LooksBlocked(string? r)
    {
        if (string.IsNullOrWhiteSpace(r)) return true;
        var t = r.ToLowerInvariant();
        return t.Contains("access denied") || t.Contains("accesso negato") || t.Contains("permission")
            || t.Contains("bloccat") || t.Contains("not allowed") || t.Contains("error") || t.Contains("fail");
    }

    // ROUTINE MOTORIA "pieno controllo": genera il comando adatto, lo esegue e in
    // caso di blocco crea un workaround. L'obiettivo e il momento in cui usarla li
    // ha decisi il Cervello (direttiva PienoControllo); qui c'è solo il movimento.
    private async Task<string> EscalateToFullControlAsync(string goal, CancellationToken ct)
    {
        // 1) genera il comando cmd per l'obiettivo
        var cmdPrompt = $"Genera SOLO il comando Windows (cmd) per: {goal}. Niente spiegazioni, solo il comando.";
        var command = (await _ai.AskAllAndSynthesizeAsync(cmdPrompt, "", 1)).Trim().Trim('`');

        var shell = await _shell.ExecuteCmdAsync(command);
        if (shell.Success && string.IsNullOrEmpty(shell.Error))
            return $"Eseguito via cmd:\n{Trunc(shell.Output)}";

        // 2) bloccato -> genera ed esegui codice di bypass
        _log.Info("[SistemaNervoso] cmd bloccato -> genero codice di bypass.");
        var fixPrompt =
            $"Il comando '{command}' ha dato errore:\n{shell.Error}\n{shell.ErrorOutput}\n" +
            $"Scrivi uno script Python autonomo che raggiunge l'obiettivo '{goal}' aggirando il blocco. SOLO codice.";
        var code = (await _ai.AskAllAndSynthesizeAsync(fixPrompt, "", 1)).Trim().Trim('`');
        if (code.StartsWith("python", StringComparison.OrdinalIgnoreCase)) code = code[6..].Trim();

        try
        {
            var output = await _code.ExecuteAsync("python", code);
            return $"Blocco superato scrivendo codice:\n{Trunc(output)}";
        }
        catch (Exception ex)
        {
            // 3) ultimo tentativo: PowerShell
            var ps = await _shell.ExecutePowerShellAsync(command);
            return ps.Success
                ? $"Eseguito via PowerShell:\n{Trunc(ps.Output)}"
                : $"Ho provato cmd, codice e PowerShell. Ultimo errore: {ex.Message}";
        }
    }

    private static string ModeFor(DirectiveType type) => type switch
    {
        DirectiveType.EseguiSkill => "openclaw",
        DirectiveType.EseguiAntigravity or DirectiveType.SquadraMultiAgente or DirectiveType.EseguiAutonomia360 => "autonomy",
        DirectiveType.PienoControllo => "fullcontrol",
        DirectiveType.ModificaPiattaforma => "selfpatch",
        _ => "chat"
    };

    private static string Trunc(string s, int n = 1200) =>
        string.IsNullOrEmpty(s) ? "" : (s.Length <= n ? s : s[..n] + "…");
}

public class DragonReply
{
    public bool Handled { get; set; }            // false = Dragon dormiente, non risponde
    public string Text { get; set; } = "";
    public string Mode { get; set; } = "chat";   // chat | openclaw | autonomy | fullcontrol | selfpatch
    public List<string> ToolsUsed { get; set; } = new();
    public bool ConversationEnded { get; set; }
}
