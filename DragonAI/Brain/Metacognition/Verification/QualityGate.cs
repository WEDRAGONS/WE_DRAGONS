namespace DragonAI.Brain.Metacognition.Verification;
public sealed class GateResult
{
    public string Answer { get; set; } = "";
    public VerificationReport Report { get; set; } = new();
    public int Iterations { get; set; }
    public bool Refined { get; set; }
}

// ════════════════════════════════════════════════════════════════════════════
//  QUALITY GATE: l'ultimo cancello prima di consegnare una risposta all'utente.
//  Verifica la risposta; se non è solida, chiede al cervello di RAFFINARLA usando
//  i problemi trovati, poi ri-verifica. Ripete finché è buona o finché esaurisce i
//  tentativi, restituendo comunque la versione migliore. Così l'output è sempre il
//  più accurato e coerente possibile: niente allucinazioni in uscita.
// ════════════════════════════════════════════════════════════════════════════
public sealed class QualityGate
{
    private readonly OutputVerifier _verifier;
    private readonly LoggingService _log;

    public bool Enabled { get; set; } = true;
    public int MaxIterations { get; set; } = 2;
    public double PassThreshold { get; set; } = 0.6;

    public QualityGate(OutputVerifier verifier, LoggingService log)
    {
        _verifier = verifier; _log = log;
    }

    // Verifica e, se serve, raffina la risposta. askModel = chiamata al modello del cervello.
    public async Task<GateResult> RefineUntilGoodAsync(string answer, string question, string grounding,
        Func<string, Task<string>> askModel)
    {
        var result = new GateResult { Answer = answer };
        if (!Enabled || string.IsNullOrWhiteSpace(answer)) { result.Report = new VerificationReport(); return result; }

        string current = answer;
        VerificationReport best = await _verifier.VerifyWithModelAsync(current, question, grounding, askModel);
        string bestAnswer = current;

        int iter = 0;
        while (!best.Passed && iter < MaxIterations)
        {
            iter++;
            var issues = string.Join("; ", best.Issues.Select(i => $"{i.Type}: {i.Detail}").Distinct());
            var refinePrompt =
                "Sei DRAGON. La tua risposta ha questi problemi rilevati dal verificatore: " + issues + ". " +
                "Riscrivila CORREGGENDO i problemi: resta fedele al contesto/esecuzione, togli ciò che non è supportato, " +
                "rendila accurata, pertinente e completa, in italiano.\n\n" +
                $"DOMANDA: {question}\n\nCONTESTO/ESECUZIONE:\n{grounding}\n\nRISPOSTA DA CORREGGERE:\n{current}\n\nRISPOSTA CORRETTA:";
            string refined;
            try { refined = await askModel(refinePrompt); }
            catch (Exception ex) { _log.Warn($"[Gate] raffinamento fallito: {ex.Message}"); break; }
            if (string.IsNullOrWhiteSpace(refined)) break;

            var rep = await _verifier.VerifyWithModelAsync(refined, question, grounding, askModel);
            current = refined;
            if (rep.Score > best.Score) { best = rep; bestAnswer = refined; result.Refined = true; }
            if (rep.Passed) { bestAnswer = refined; best = rep; break; }
        }

        result.Answer = bestAnswer;
        result.Report = best;
        result.Iterations = iter;
        _log.Info($"[Gate] {best.Summary} (iterazioni {iter}, raffinata: {result.Refined})");
        return result;
    }
}
