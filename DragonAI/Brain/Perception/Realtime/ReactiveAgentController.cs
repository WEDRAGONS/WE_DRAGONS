namespace DragonAI.Brain.Perception.Realtime;
// ════════════════════════════════════════════════════════════════════════════
//  CONTROLLER REATTIVO: l'interfaccia "alta" sopra il motore reattivo YOLO.
//  Traduce un obiettivo o una descrizione ("clicca sui nemici", "raccogli le
//  monete", "premi spazio quando appare il bonus") in POLICY concrete, fornisce
//  preset pronti, e avvia/ferma il riflesso. È così che il cervello mette Dragon
//  in modalità "bot in tempo reale" su un gioco o un'app, senza scrivere regole.
// ════════════════════════════════════════════════════════════════════════════
public sealed class ReactiveAgentController
{
    private readonly YoloReactiveEngine _engine;
    private readonly LoggingService _log;

    public ReactiveAgentController(YoloReactiveEngine engine, LoggingService log)
    {
        _engine = engine; _log = log;
    }

    public ReactiveStats Stats => _engine.Stats;
    public bool Running => _engine.Running;
    public IReadOnlyList<TrackedObject> Tracked => _engine.Tracked;

    // ── PRESET pronti all'uso ──

    // Mira e clicca sull'oggetto della classe indicata, anticipando il movimento.
    public ReactionPolicy PresetAimAndClick(string label, double leadSeconds = 0.05, double cooldownMs = 120)
        => new()
        {
            Name = $"aim:{label}",
            TargetLabel = label,
            Action = InputReactionType.AimAndClick,
            Selection = "nearest",
            LeadSeconds = leadSeconds,
            CooldownMs = cooldownMs,
            Priority = 10
        };

    // Premi un tasto quando compare un certo oggetto a schermo.
    public ReactionPolicy PresetKeyOnSight(string label, string key, double cooldownMs = 400)
        => new()
        {
            Name = $"key:{label}->{key}",
            TargetLabel = label,
            Action = InputReactionType.PressKey,
            Key = key,
            CooldownMs = cooldownMs,
            Priority = 8
        };

    // Insegui (sposta il mouse) l'oggetto più veloce in una zona.
    public ReactionPolicy PresetTrackFastest(string label, ScreenZone? zone = null)
        => new()
        {
            Name = $"track:{label}",
            TargetLabel = label,
            Action = InputReactionType.MoveMouse,
            Selection = "fastest",
            Zone = zone ?? ScreenZone.Full,
            CooldownMs = 30,
            Priority = 5
        };

    // ── Comandi ──

    public void Apply(params ReactionPolicy[] policies)
    {
        foreach (var p in policies) _engine.AddPolicy(p);
    }

    public void Start(params ReactionPolicy[] policies)
    {
        if (policies.Length > 0) Apply(policies);
        _engine.Start();
    }

    public void Stop() => _engine.Stop();
    public void ClearPolicies() => _engine.ClearPolicies();

    // Interpreta una descrizione semplice e costruisce le policy.
    // Esempi: "clicca nemici" -> aim&click su 'person'/'enemy'; "premi spazio su bonus".
    public int ConfigureFromText(string description)
    {
        if (string.IsNullOrWhiteSpace(description)) return 0;
        var d = description.ToLowerInvariant();
        int added = 0;

        // pattern "premi <tasto> su/quando <oggetto>"
        foreach (var (verbo, tasto) in new[] { ("spazio", "space"), ("invio", "enter"), ("clic", "") })
        {
            if (d.Contains("premi " + verbo) || d.Contains("press " + verbo))
            {
                var label = ExtractAfter(d, new[] { "su ", "quando ", "appare ", "compare ", "on ", "when " });
                if (!string.IsNullOrEmpty(label) && !string.IsNullOrEmpty(tasto))
                { _engine.AddPolicy(PresetKeyOnSight(label, tasto)); added++; }
            }
        }

        // pattern "clicca/mira <oggetto>"
        foreach (var kw in new[] { "clicca ", "click ", "mira ", "aim ", "spara ", "colpisci " })
            if (d.Contains(kw))
            {
                var label = ExtractAfter(d, new[] { kw });
                if (!string.IsNullOrEmpty(label)) { _engine.AddPolicy(PresetAimAndClick(label)); added++; }
            }

        // pattern "insegui/segui <oggetto>"
        foreach (var kw in new[] { "insegui ", "segui ", "track ", "follow " })
            if (d.Contains(kw))
            {
                var label = ExtractAfter(d, new[] { kw });
                if (!string.IsNullOrEmpty(label)) { _engine.AddPolicy(PresetTrackFastest(label)); added++; }
            }

        _log.Info($"[Reattivo] configurate {added} policy da: \"{description}\"");
        return added;
    }

    private static string ExtractAfter(string text, string[] markers)
    {
        foreach (var m in markers)
        {
            int i = text.IndexOf(m, StringComparison.Ordinal);
            if (i >= 0)
            {
                var rest = text[(i + m.Length)..].Trim();
                var word = rest.Split(new[] { ' ', ',', '.', ';' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(word)) return word;
            }
        }
        return "";
    }
}
