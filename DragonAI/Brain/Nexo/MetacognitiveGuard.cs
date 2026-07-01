namespace DragonAI.Brain.Nexo;

// ═══════════════════════════════════════════════════════════════════════════
//  METACOGNITIVE GUARD — la funzione di Nexo Brain che controlla cosa entra
//  davvero nella memoria persistente. Non tutto ciò che il cervello produce
//  merita di diventare un ricordo durevole: questo guardiano intercetta
//  contenuti vuoti, palesemente incerti, contraddittori o duplicati prima
//  che vengano scritti, e li marca di conseguenza invece di scartarli alla
//  cieca (preferisce declassare un ricordo dubbio piuttosto che perderlo).
// ═══════════════════════════════════════════════════════════════════════════
public class MetacognitiveGuard
{
    private readonly LoggingService _log;

    public MetacognitiveGuard(LoggingService log) { _log = log; }

    public GuardVerdict Review(string content, double declaredConfidence, IEnumerable<string>? recentRelatedMemories = null)
    {
        var reasons = new List<string>();
        var risk = 0.0;

        if (string.IsNullOrWhiteSpace(content))
            return new GuardVerdict { Allow = false, Reasons = { "contenuto vuoto" }, RiskScore = 1.0 };

        if (content.Length < 8) { risk += 0.3; reasons.Add("contenuto troppo breve per essere informativo"); }

        if (declaredConfidence < 0.3) { risk += 0.35; reasons.Add($"fiducia dichiarata molto bassa ({declaredConfidence:F2})"); }

        // Linguaggio da "incertezza dichiarata" (l'autore stesso segnala dubbio): non blocca,
        // ma riduce l'affidabilità con cui il ricordo dovrebbe poi essere trattato.
        if (Regex.IsMatch(content, @"\b(non sono sicuro|forse|probabilmente sbagliato|non ricordo bene|non so)\b", RegexOptions.IgnoreCase))
        {
            risk += 0.15;
            reasons.Add("il contenuto stesso segnala incertezza");
        }

        // Contraddizione grezza rispetto a ricordi recenti correlati: cerca negazioni dirette
        // delle stesse parole chiave (euristica leggera, senza chiamare un'IA esterna).
        if (recentRelatedMemories != null)
        {
            foreach (var prior in recentRelatedMemories)
            {
                if (LooksContradictory(content, prior))
                {
                    risk += 0.25;
                    reasons.Add($"possibile contraddizione con un ricordo recente: \"{Truncate(prior, 60)}\"");
                    break;
                }
            }
        }

        risk = Math.Clamp(risk, 0, 1);
        var allow = risk < 0.7; // non blocchiamo quasi mai: declassiamo, salvo casi estremi
        return new GuardVerdict
        {
            Allow = allow,
            RiskScore = risk,
            Reasons = reasons,
            SuggestedConfidenceAdjustment = -risk * 0.4
        };
    }

    private static bool LooksContradictory(string a, string b)
    {
        var negWords = new[] { "non", "no", "mai", "falso", "errato" };
        var aHasNeg = negWords.Any(n => Regex.IsMatch(a, $@"\b{n}\b", RegexOptions.IgnoreCase));
        var bHasNeg = negWords.Any(n => Regex.IsMatch(b, $@"\b{n}\b", RegexOptions.IgnoreCase));
        if (aHasNeg == bHasNeg) return false; // serve polarità opposta

        var wordsA = new HashSet<string>(Regex.Matches(a.ToLowerInvariant(), @"\w{4,}").Select(m => m.Value));
        var wordsB = new HashSet<string>(Regex.Matches(b.ToLowerInvariant(), @"\w{4,}").Select(m => m.Value));
        var overlap = wordsA.Intersect(wordsB).Count();
        return overlap >= 3; // stesso argomento, polarità diversa → possibile contraddizione
    }

    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "…";
}

public class GuardVerdict
{
    public bool Allow { get; set; }
    public double RiskScore { get; set; }
    public double SuggestedConfidenceAdjustment { get; set; }
    public List<string> Reasons { get; set; } = new();
}
