namespace DragonAI.Brain.Nexo;

// ═══════════════════════════════════════════════════════════════════════════
//  TRUST SCORER — "trust scoring" di Nexo Brain: quanto il cervello può
//  fidarsi di un dato ricordo/fatto prima di usarlo per agire o rispondere.
//  Combina fonte, corroborazione (quante volte è stato confermato), coerenza
//  interna del testo, e fiducia dichiarata da chi lo ha prodotto. Un ricordo
//  con trust basso resta in memoria (Nexo non cancella) ma viene escluso
//  dalle decisioni operative finché non si rafforza o viene riverificato.
// ═══════════════════════════════════════════════════════════════════════════
public class TrustScorer
{
    // Peso per fonte: una IA cloud affidabile pesa diversamente da un'osservazione visiva
    // incerta o da un'estrazione automatica di fatti. Allineato concettualmente ai pesi
    // già usati per i 5 IA esterni (DragonConfig.ApiWeights), ma per l'origine del ricordo.
    private static readonly Dictionary<string, double> SourceWeight = new(StringComparer.OrdinalIgnoreCase)
    {
        ["user"] = 1.0,
        ["system"] = 0.95,
        ["assistant"] = 0.8,
        ["tool"] = 0.85,
        ["vision"] = 0.6,
        ["fact_extraction"] = 0.55,
        ["reflection"] = 0.65,
        ["web"] = 0.5,
        ["unknown"] = 0.4,
    };

    public double Score(TrustInput input)
    {
        var sourceW = SourceWeight.TryGetValue(input.Source ?? "unknown", out var w) ? w : 0.5;

        // Corroborazione: ogni conferma indipendente aumenta la fiducia con rendimenti decrescenti.
        var corroboration = 1.0 - Math.Pow(0.6, Math.Max(0, input.ReinforcementCount));

        // Coerenza interna grezza: testi estremi (troppo corti o con linguaggio assolutista
        // non supportato) sono meno affidabili.
        var coherence = 1.0;
        if (input.Content.Length < 15) coherence -= 0.25;
        if (Regex.IsMatch(input.Content, @"\b(sempre|mai|impossibile|certamente|sicuramente al 100%)\b", RegexOptions.IgnoreCase))
            coherence -= 0.1;
        coherence = Math.Clamp(coherence, 0.3, 1.0);

        // Penalità per contraddizioni note (es. rilevate dal CrossVerifier o dal MetacognitiveGuard).
        var contradictionPenalty = Math.Clamp(input.ContradictionSignals * 0.2, 0, 0.8);

        // Fiducia auto-dichiarata da chi ha generato il contenuto (es. confidence di un'IA), se presente.
        var declared = input.DeclaredConfidence ?? 0.6;

        var score = (sourceW * 0.35) + (corroboration * 0.2) + (coherence * 0.15) + (declared * 0.3) - contradictionPenalty;
        return Math.Clamp(score, 0, 1);
    }

    public bool IsActionable(TrustInput input, double threshold) => Score(input) >= threshold;
}

public class TrustInput
{
    public string Content { get; set; } = "";
    public string? Source { get; set; }
    public int ReinforcementCount { get; set; }
    public double? DeclaredConfidence { get; set; }
    public int ContradictionSignals { get; set; }
}
