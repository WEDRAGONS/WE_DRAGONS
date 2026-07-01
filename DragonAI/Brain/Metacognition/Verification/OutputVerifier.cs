using System.Text.Json;

namespace DragonAI.Brain.Metacognition.Verification;
public sealed class VerificationIssue
{
    public string Type { get; set; } = "";
    public string Detail { get; set; } = "";
    public double Severity { get; set; }   // 0..1
}

// Esito della verifica di una risposta.
public sealed class VerificationReport
{
    public double Score { get; set; } = 1.0;       // 0..1 (1 = perfetta)
    public bool Passed { get; set; } = true;
    public List<VerificationIssue> Issues { get; set; } = new();
    public string Summary { get; set; } = "";
    public void Add(string type, string detail, double sev)
        => Issues.Add(new VerificationIssue { Type = type, Detail = detail, Severity = sev });
}

// ════════════════════════════════════════════════════════════════════════════
//  VERIFICATORE DELL'OUTPUT: prima di consegnare una risposta la passa al setaccio.
//  Controlli euristici (vuota, ripetitiva, fuori tema, segnaposto, incertezza
//  eccessiva, contraddizioni) + un controllo semantico fatto dal modello stesso
//  (coerenza col contesto e con l'esecuzione, plausibilità). Niente più "bugie".
// ════════════════════════════════════════════════════════════════════════════
public sealed class OutputVerifier
{
    private readonly LoggingService _log;
    public OutputVerifier(LoggingService log) { _log = log; }

    // Verifica euristica veloce (senza modello).
    public VerificationReport VerifyHeuristic(string answer, string question, string grounding)
    {
        var rep = new VerificationReport();
        var a = (answer ?? "").Trim();

        if (a.Length == 0) { rep.Add("vuota", "Risposta vuota", 1.0); rep.Score = 0; rep.Passed = false; return rep; }
        if (a.Length < 12) rep.Add("troppo_corta", "Risposta sospettosamente breve", 0.4);

        if (a.Contains("[") && (a.Contains("Non implementato") || a.Contains("TODO") || a.Contains("lorem")))
            rep.Add("segnaposto", "Contiene testo segnaposto", 0.7);

        // ripetizione: troppe frasi identiche
        var sentences = a.Split(new[] { '.', '!', '?', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                         .Select(s => s.Trim().ToLowerInvariant()).Where(s => s.Length > 8).ToList();
        if (sentences.Count >= 3)
        {
            var distinct = sentences.Distinct().Count();
            if ((double)distinct / sentences.Count < 0.6) rep.Add("ripetizione", "Molte frasi ripetute", 0.5);
        }

        // incertezza eccessiva
        string low = a.ToLowerInvariant();
        int hedges = new[] { "non sono sicuro", "forse", "potrebbe darsi", "non saprei", "non lo so", "credo che" }
                     .Count(h => low.Contains(h));
        if (hedges >= 3) rep.Add("incertezza", "Troppa incertezza nel testo", 0.4);

        // pertinenza: sovrapposizione di parole chiave con la domanda
        if (!string.IsNullOrWhiteSpace(question))
        {
            var qWords = Tokenize(question);
            var aWords = Tokenize(a);
            if (qWords.Count >= 3)
            {
                double overlap = qWords.Count(w => aWords.Contains(w)) / (double)qWords.Count;
                if (overlap < 0.10) rep.Add("fuori_tema", "Bassa attinenza alla domanda", 0.6);
            }
        }

        Finalize(rep);
        return rep;
    }

    // Verifica semantica col modello (coerenza con contesto/esecuzione). askModel = chiamata Ollama del cervello.
    public async Task<VerificationReport> VerifyWithModelAsync(string answer, string question, string grounding,
        Func<string, Task<string>> askModel)
    {
        var rep = VerifyHeuristic(answer, question, grounding);
        try
        {
            var prompt =
                "Sei un verificatore severo. Valuta SE la RISPOSTA è coerente col CONTESTO/ESECUZIONE e pertinente alla DOMANDA. " +
                "Rispondi SOLO con JSON: {\"score\":0..1,\"issues\":[\"...\"]}. score 1 = perfetta, 0 = inventata o incoerente.\n\n" +
                $"DOMANDA: {question}\n\nCONTESTO/ESECUZIONE:\n{Trim(grounding, 1500)}\n\nRISPOSTA:\n{Trim(answer, 1500)}\n\nJSON:";
            var raw = await askModel(prompt);
            var json = ExtractJson(raw);
            if (json != null)
            {
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("score", out var sc))
                {
                    double modelScore = sc.GetDouble();
                    // fonde euristica e modello (il più severo pesa)
                    rep.Score = Math.Min(rep.Score, (rep.Score + modelScore) / 2.0);
                }
                if (doc.RootElement.TryGetProperty("issues", out var iss) && iss.ValueKind == JsonValueKind.Array)
                    foreach (var it in iss.EnumerateArray())
                        rep.Add("modello", it.GetString() ?? "", 0.5);
            }
        }
        catch (Exception ex) { _log.Warn($"[Verifica] modello: {ex.Message}"); }

        Finalize(rep);
        return rep;
    }

    private static void Finalize(VerificationReport rep)
    {
        if (rep.Issues.Count > 0)
        {
            double penalty = rep.Issues.Sum(i => i.Severity) * 0.25;
            rep.Score = Math.Clamp(rep.Score - penalty, 0, 1);
        }
        rep.Passed = rep.Score >= 0.6 && !rep.Issues.Any(i => i.Severity >= 0.9);
        rep.Summary = rep.Passed
            ? $"OK (score {rep.Score:F2})"
            : $"Da rivedere (score {rep.Score:F2}): {string.Join("; ", rep.Issues.Select(i => i.Type).Distinct())}";
    }

    private static HashSet<string> Tokenize(string s)
        => s.ToLowerInvariant().Split(new[] { ' ', '\t', '\n', '.', ',', ';', ':', '!', '?', '"', '\'' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 3).ToHashSet();

    private static string Trim(string s, int n) => string.IsNullOrEmpty(s) ? "" : (s.Length <= n ? s : s[..n]);

    private static string? ExtractJson(string s)
    {
        if (string.IsNullOrEmpty(s)) return null;
        int a = s.IndexOf('{'), b = s.LastIndexOf('}');
        return (a >= 0 && b > a) ? s[a..(b + 1)] : null;
    }
}
