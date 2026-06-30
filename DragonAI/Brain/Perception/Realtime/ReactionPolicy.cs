namespace DragonAI.Brain.Perception.Realtime;
// Tipo di azione che una reazione può scatenare.
public enum InputReactionType { None, Click, RightClick, DoubleClick, MoveMouse, AimAndClick, PressKey, HoldKey, ReleaseKey, Custom }

// Una zona dello schermo (frazioni 0..1) per condizioni posizionali.
public sealed class ScreenZone
{
    public double X0 { get; set; } = 0, Y0 { get; set; } = 0, X1 { get; set; } = 1, Y1 { get; set; } = 1;
    public bool Contains(double px, double py, int sw, int sh)
        => px >= X0 * sw && px <= X1 * sw && py >= Y0 * sh && py <= Y1 * sh;
    public static ScreenZone Full => new();
}

// L'azione concreta prodotta dalla valutazione di una policy.
public sealed class ReactionAction
{
    public InputReactionType Type { get; set; } = InputReactionType.None;
    public int X { get; set; }
    public int Y { get; set; }
    public string Key { get; set; } = "";
    public string PolicyName { get; set; } = "";
    public int? TargetId { get; set; }
    public override string ToString() => $"{Type} ({X},{Y}) key={Key} <- {PolicyName}";
}

// ════════════════════════════════════════════════════════════════════════════
//  POLICY DI REAZIONE: regola dichiarativa "SE vedo X in zona Y a velocità Z,
//  ALLORA fai l'azione A". Con priorità, cooldown e predizione del bersaglio.
//  Permette comportamenti tipo bot (mira al nemico più vicino, raccogli l'oggetto,
//  premi un tasto quando compare un evento) senza scrivere codice ogni volta.
// ════════════════════════════════════════════════════════════════════════════
public sealed class ReactionPolicy
{
    public string Name { get; set; } = "policy";
    public bool Enabled { get; set; } = true;
    public int Priority { get; set; } = 0;            // più alto = valutato prima

    // Condizioni
    public string TargetLabel { get; set; } = "";     // etichetta da cercare ("" = qualsiasi)
    public int MinCount { get; set; } = 1;            // quanti ne servono per scattare
    public double MinSpeed { get; set; } = 0;         // velocità minima del bersaglio
    public double MaxSpeed { get; set; } = double.MaxValue;
    public ScreenZone Zone { get; set; } = ScreenZone.Full;
    public bool RequireConfirmed { get; set; } = true;

    // Azione
    public InputReactionType Action { get; set; } = InputReactionType.AimAndClick;
    public string Key { get; set; } = "";
    public double LeadSeconds { get; set; } = 0.0;    // anticipo per bersagli mobili
    public string Selection { get; set; } = "nearest"; // nearest | fastest | largest | first

    // Cooldown
    public double CooldownMs { get; set; } = 150;
    private DateTime _lastFired = DateTime.MinValue;
    public bool OnCooldown => (DateTime.UtcNow - _lastFired).TotalMilliseconds < CooldownMs;

    // Valuta la policy sugli oggetti tracciati; ritorna l'azione o null.
    public ReactionAction? Evaluate(IEnumerable<TrackedObject> objects, int sw, int sh, double anchorX, double anchorY)
    {
        if (!Enabled || OnCooldown) return null;

        var candidates = objects.Where(o =>
            (!RequireConfirmed || o.Confirmed) &&
            (string.IsNullOrEmpty(TargetLabel) || LabelMatch(o.Label, TargetLabel)) &&
            o.Speed >= MinSpeed && o.Speed <= MaxSpeed &&
            Zone.Contains(o.CenterX, o.CenterY, sw, sh)).ToList();

        if (candidates.Count < MinCount) return null;

        var target = Selection switch
        {
            "fastest" => candidates.OrderByDescending(o => o.Speed).First(),
            "largest" => candidates.OrderByDescending(o => o.Area).First(),
            "first" => candidates.First(),
            _ => candidates.OrderBy(o => o.DistanceTo(anchorX, anchorY)).First()
        };

        var (px, py) = LeadSeconds > 0 ? target.Predict(LeadSeconds) : (target.CenterX, target.CenterY);
        _lastFired = DateTime.UtcNow;

        return new ReactionAction
        {
            Type = Action,
            X = (int)px,
            Y = (int)py,
            Key = Key,
            PolicyName = Name,
            TargetId = target.Id
        };
    }

    private static bool LabelMatch(string a, string b)
    {
        a = a.ToLowerInvariant(); b = b.ToLowerInvariant();
        return a == b || a.Contains(b) || b.Contains(a);
    }
}
