// ════════════════════════════════════════════════════════════════════════════
namespace DragonAI.Brain.Executive;
/// <summary>
/// Gate di attivazione di Dragon. Nessun tasto: Dragon si attiva quando il
/// messaggio contiene "dragon"/"drago" e resta attivo finché non viene salutato.
/// </summary>
public class DragonConversationGate
{
    private static readonly string[] Triggers  = { "dragon", "drago", "draghetto" };
    private static readonly string[] Farewells = { "ciao", "addio", "arrivederci", "a dopo",
        "ci vediamo", "a presto", "buonanotte", "ci sentiamo", "alla prossima", "stop dragon", "basta dragon" };

    public bool IsActive { get; private set; }

    public bool ContainsTrigger(string msg)
    {
        var t = (msg ?? "").ToLowerInvariant();
        return Triggers.Any(k => Regex.IsMatch(t, $@"\b{Regex.Escape(k)}\b"));
    }

    public bool IsFarewell(string msg)
    {
        var t = (msg ?? "").Trim().ToLowerInvariant();
        return Farewells.Any(f => t == f || t.StartsWith(f + " ") || t.EndsWith(" " + f) || t.Contains(" " + f + " "));
    }

    public void Activate()   => IsActive = true;
    public void Deactivate() => IsActive = false;

    /// <summary>Toglie il richiamo iniziale ("hey drago, ...") dal messaggio.</summary>
    public string Strip(string msg)
    {
        var cleaned = Regex.Replace(msg ?? "",
            @"\b(hey|ehi|ciao)?\s*(dragon|drago|draghetto)\b[,:\s]*", " ",
            RegexOptions.IgnoreCase);
        return cleaned.Trim();
    }
}
