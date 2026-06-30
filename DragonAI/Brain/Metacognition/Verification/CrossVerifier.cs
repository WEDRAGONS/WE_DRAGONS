using System.Text.Json;

namespace DragonAI.Brain.Metacognition.Verification;
public sealed class CrossVerdict
{
    public string Source { get; set; } = "";
    public bool Ok { get; set; }
    public double Score { get; set; }
    public string Issue { get; set; } = "";
}

public sealed class CrossResult
{
    public double Agreement { get; set; }       // 0..1: quanto i modelli concordano sulla correttezza
    public double MeanScore { get; set; }        // 0..1: punteggio medio
    public int Voters { get; set; }
    public List<CrossVerdict> Verdicts { get; set; } = new();
    public List<string> Issues { get; set; } = new();
    public bool Trustworthy => Voters > 0 && Agreement >= 0.6 && MeanScore >= 0.6;
}

// ════════════════════════════════════════════════════════════════════════════
//  CROSS-VERIFIER — la verifica più forte possibile: NON è il cervello che
//  controlla sé stesso, sono i 5 IA che, in modo INDIPENDENTE e in parallelo,
//  giudicano se la risposta è corretta e coerente. Si misura il loro accordo:
//  se più modelli diversi concordano, la fiducia è alta; se discordano o trovano
//  problemi, la risposta va corretta. Verità per consenso multi-modello.
// ════════════════════════════════════════════════════════════════════════════
public sealed class CrossVerifier
{
    private readonly ParallelAIEngine _parallel;
    private readonly LoggingService _log;

    public CrossVerifier(ParallelAIEngine parallel, LoggingService log)
    {
        _parallel = parallel; _log = log;
    }

    public async Task<CrossResult> CrossCheckAsync(string answer, string question, string grounding)
    {
        var result = new CrossResult();
        try
        {
            var prompt =
                "Sei un revisore indipendente e severo. Valuta SOLO se la RISPOSTA è corretta, coerente col CONTESTO e " +
                "pertinente alla DOMANDA. Rispondi ESCLUSIVAMENTE con JSON: " +
                "{\"ok\":true/false,\"score\":0..1,\"issue\":\"problema principale o vuoto\"}.\n\n" +
                $"DOMANDA: {question}\n\nCONTESTO:\n{Trim(grounding, 1200)}\n\nRISPOSTA:\n{Trim(answer, 1200)}\n\nJSON:";

            var responses = await _parallel.QueryAllAsync(prompt);
            foreach (var r in responses)
            {
                if (!r.Success || string.IsNullOrWhiteSpace(r.Content) || r.Content.StartsWith("[")) continue;
                var json = ExtractJson(r.Content);
                if (json == null) continue;
                try
                {
                    using var doc = JsonDocument.Parse(json);
                    var root = doc.RootElement;
                    var v = new CrossVerdict
                    {
                        Source = r.Name,
                        Ok = root.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True,
                        Score = root.TryGetProperty("score", out var sc) ? sc.GetDouble() : (root.TryGetProperty("ok", out var o2) && o2.ValueKind == JsonValueKind.True ? 1 : 0),
                        Issue = root.TryGetProperty("issue", out var iss) ? (iss.GetString() ?? "") : ""
                    };
                    result.Verdicts.Add(v);
                    if (!string.IsNullOrWhiteSpace(v.Issue)) result.Issues.Add($"{v.Source}: {v.Issue}");
                }
                catch { /* JSON non valido da quel modello: ignora */ }
            }

            result.Voters = result.Verdicts.Count;
            if (result.Voters > 0)
            {
                result.Agreement = result.Verdicts.Count(v => v.Ok) / (double)result.Voters;
                result.MeanScore = result.Verdicts.Average(v => v.Score);
            }
            _log.Info($"[CrossVerify] votanti={result.Voters} accordo={result.Agreement:P0} score={result.MeanScore:F2}");
        }
        catch (Exception ex) { _log.Warn($"[CrossVerify] {ex.Message}"); }
        return result;
    }

    private static string Trim(string s, int n) => string.IsNullOrEmpty(s) ? "" : (s.Length <= n ? s : s[..n]);

    private static string? ExtractJson(string s)
    {
        int a = s.IndexOf('{'), b = s.LastIndexOf('}');
        return (a >= 0 && b > a) ? s[a..(b + 1)] : null;
    }
}
