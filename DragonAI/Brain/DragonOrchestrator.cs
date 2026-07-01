// ════════════════════════════════════════════════════════════════════════════
namespace DragonAI.Brain;
/// <summary>
/// Cuore "tutto automatico" di Dragon. Pipeline:
///   1. Gate: attivazione per parola chiave, chiusura al saluto.
///   2. Intent: capisce se è chiacchierata o azione.
///   3. Azione: OpenClaw -> (se non risolve, NESSUN errore) Autonomia 360 interna
///      -> (se bloccato) pieno controllo del PC via cmd, e se serve scrive codice
///      per scavalcare il blocco.
/// </summary>
public class DragonOrchestrator
{
    private readonly DragonConversationGate _gate;
    private readonly IntentClassifier _intent;
    private readonly OpenClawDispatcher _claw;
    private readonly AutonomyEngine _autonomy;
    private readonly FullAutonomousAgent _full;
    private readonly AdvancedShell _shell;
    private readonly CodeExecutor _code;
    private readonly ParallelAIEngine _ai;
    private readonly RealtimeVisionService _vision;
    private readonly PersonalityEngine _personality;
    private readonly SessionManager _sessions;
    private readonly LoggingService _log;
    private readonly Metacognition? _metacognition;
    private readonly NexoConnectome? _connectome;

    public DragonOrchestrator(
        DragonConversationGate gate, IntentClassifier intent, OpenClawDispatcher claw,
        AutonomyEngine autonomy, FullAutonomousAgent full, AdvancedShell shell, CodeExecutor code,
        ParallelAIEngine ai, RealtimeVisionService vision, PersonalityEngine personality,
        SessionManager sessions, LoggingService log,
        Metacognition? metacognition = null, NexoConnectome? connectome = null)
    {
        _gate = gate; _intent = intent; _claw = claw; _autonomy = autonomy; _full = full;
        _shell = shell; _code = code; _ai = ai; _vision = vision; _personality = personality;
        _sessions = sessions; _log = log; _metacognition = metacognition; _connectome = connectome;
    }

    public bool IsActive => _gate.IsActive;

    // Risponde in linguaggio chiaro a "cosa sai/non sai/stai facendo e perché" — lo stesso
    // modello di sé usato dal nucleo (DragonBrainOS), richiamabile anche da questa pipeline.
    public Task<string> ExplainSelfAsync(string? about = null)
        => _metacognition != null ? _metacognition.ExplainAsync(about) : Task.FromResult("Metacognizione non ancora collegata.");

    /// <summary>Avvia un task in background con l'autonomia (per "full").</summary>
    public Task RunBackgroundAsync(string goal) => _autonomy.StartTaskAsync(goal, "");

    public async Task<DragonReply> HandleAsync(
        string userMessage, IReadOnlyList<Attachment>? attachments = null, CancellationToken ct = default)
    {
        userMessage ??= "";

        // 1) ATTIVAZIONE AUTOMATICA
        if (!_gate.IsActive)
        {
            if (!_gate.ContainsTrigger(userMessage))
                return new DragonReply { Handled = false };   // Dragon dorme: nessuna risposta
            _gate.Activate();
            _log.Info("[Dragon] Attivato per parola chiave.");
            userMessage = _gate.Strip(userMessage);
            if (string.IsNullOrWhiteSpace(userMessage))
                return new DragonReply { Handled = true, Text = "Ci sono. Dimmi pure." };
        }
        else if (_gate.IsFarewell(userMessage))
        {
            _gate.Deactivate();
            return new DragonReply { Handled = true, Text = "A dopo! Richiamami quando vuoi.", ConversationEnded = true };
        }

        // 2) INTENT
        IntentResult intent;
        try { intent = await _intent.ClassifyAsync(userMessage); }
        catch (Exception ex)
        {
            _log.Error($"[Dragon] Intent: {ex.Message}");
            intent = new IntentResult { Intent = "chat", AutonomyLevel = "none" };
        }

        if (intent.NeedsVision) await _vision.EnsureRunningAsync(ct);

        bool isAction = intent.AutonomyLevel is "partial" or "full"
                        || intent.SuggestedSkills.Count > 0
                        || intent.Intent is "action" or "task" or "command" or "automation";

        return isAction
            ? await ExecuteActionAsync(userMessage, intent, ct)
            : await ChatAsync(userMessage, intent, ct);
    }

    private async Task<DragonReply> ChatAsync(string message, IntentResult intent, CancellationToken ct)
    {
        var reply = new DragonReply { Handled = true, Mode = "chat" };
        var system = _personality.GetPersonalizedSystemPrompt();
        var context = "";
        if (intent.NeedsVision)
        {
            try { context = "Visione autonoma:\n" + (await _vision.AutoVisionAsync(message, ct)).ToReport(); reply.ToolsUsed.Add("vision"); }
            catch { }
        }

        // Il Connettoma fonde memoria episodica, fatti e note del vault in un solo
        // attraversamento: qui diventa contesto aggiuntivo per la chat, non tre ricerche separate.
        if (_connectome != null)
        {
            try
            {
                var assoc = await _connectome.AssociateAsync(message, 4);
                if (assoc.Nodes.Count > 0) { context += "\nMemoria associata:\n" + assoc.Explain(); reply.ToolsUsed.Add("connectome"); }
            }
            catch (Exception ex) { _log.Warn($"[Dragon] Connettoma non consultabile: {ex.Message}"); }
        }

        try { reply.Text = await _ai.AskAllAndSynthesizeAsync($"{system}\n\n{message}", context, 2); }
        catch (Exception ex) { _log.Error(ex.Message); reply.Text = "Ho avuto un intoppo momentaneo, riprova."; }

        // Metacognizione reale: se la fiducia è bassa o il rischio di allucinazione noto è alto,
        // il cervello lo dichiara invece di presentare la risposta come certa.
        if (_metacognition?.ShouldFlagUncertainty(intent.Confidence) == true)
            reply.Text += "\n\n(Nota: non sono pienamente sicuro di questa risposta — chiedimi di approfondire se serve.)";

        return reply;
    }

    // OpenClaw -> Autonomia 360 -> Pieno controllo
    private async Task<DragonReply> ExecuteActionAsync(string message, IntentResult intent, CancellationToken ct)
    {
        var reply = new DragonReply { Handled = true };

        // (a) OpenClaw per primo
        var skill = intent.SuggestedSkills.FirstOrDefault() ?? "auto";
        ClawResult claw;
        try { claw = await _claw.DispatchAsync(skill, message); }
        catch (Exception ex)
        {
            _log.Warn($"[Dragon] OpenClaw eccezione: {ex.Message}");
            claw = new ClawResult(skill, "error", "", ex.Message, TimeSpan.Zero, DateTime.Now);
        }

        if (claw.IsSuccess)
        {
            reply.Mode = "openclaw"; reply.ToolsUsed.Add($"openclaw:{skill}");
            reply.Text = string.IsNullOrWhiteSpace(claw.Output) ? "Fatto." : claw.Output;
            return reply;
        }

        // (b) NESSUN errore all'utente -> Autonomia 360 interna
        _log.Info("[Dragon] OpenClaw non risolutivo -> autonomia interna (360).");
        try
        {
            var goal = !string.IsNullOrWhiteSpace(intent.GoalSummary) ? intent.GoalSummary : message;
            var autonomyResult = await _full.StartAutonomousWorkAsync(goal);
            if (!LooksBlocked(autonomyResult))
            {
                reply.Mode = "autonomy"; reply.ToolsUsed.Add("autonomy360");
                reply.Text = string.IsNullOrWhiteSpace(autonomyResult) ? "Completato in autonomia." : autonomyResult;
                return reply;
            }
            _log.Warn("[Dragon] Autonomia bloccata -> escalation a pieno controllo.");
        }
        catch (Exception ex) { _log.Warn($"[Dragon] Autonomia eccezione: {ex.Message} -> pieno controllo."); }

        // (c) Pieno controllo: cmd e, se bloccato, scrive codice per scavalcare
        reply.Mode = "fullcontrol"; reply.ToolsUsed.Add("fullcontrol");
        reply.Text = await EscalateToFullControlAsync(message, intent, ct);
        return reply;
    }

    private static bool LooksBlocked(string? r)
    {
        if (string.IsNullOrWhiteSpace(r)) return true;
        var t = r.ToLowerInvariant();
        return t.Contains("access denied") || t.Contains("accesso negato") || t.Contains("permission")
            || t.Contains("bloccat") || t.Contains("not allowed") || t.Contains("error") || t.Contains("fail");
    }

    // L'AI genera il comando/codice adatto, lo esegue, e in caso di blocco crea un workaround
    private async Task<string> EscalateToFullControlAsync(string goal, IntentResult intent, CancellationToken ct)
    {
        // 1) genera il comando cmd per l'obiettivo
        var cmdPrompt = $"Genera SOLO il comando Windows (cmd) per: {goal}. Niente spiegazioni, solo il comando.";
        var command = (await _ai.AskAllAndSynthesizeAsync(cmdPrompt, "", 1)).Trim().Trim('`');

        var shell = await _shell.ExecuteCmdAsync(command);
        if (shell.Success && string.IsNullOrEmpty(shell.Error))
            return $"Eseguito via cmd:\n{Trunc(shell.Output)}";

        // 2) bloccato -> genera ed esegui codice di bypass
        _log.Info("[Dragon] cmd bloccato -> genero codice di bypass.");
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

    private static string Trunc(string s, int n = 1200) =>
        string.IsNullOrEmpty(s) ? "" : (s.Length <= n ? s : s[..n] + "…");
}

public class DragonReply
{
    public bool Handled { get; set; }            // false = Dragon dormiente, non risponde
    public string Text { get; set; } = "";
    public string Mode { get; set; } = "chat";   // chat | openclaw | autonomy | fullcontrol
    public List<string> ToolsUsed { get; set; } = new();
    public bool ConversationEnded { get; set; }
}
