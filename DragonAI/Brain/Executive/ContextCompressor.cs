namespace DragonAI.Brain.Executive;
public class ContextCompressor
{
    private readonly DragonConfig _cfg;
    private readonly HttpClient _ollama;
    private readonly LoggingService _log;
    private readonly MultiModelRouter _router;
    public ContextCompressor(DragonConfig cfg, LoggingService log, MultiModelRouter router)
    {
        _cfg = cfg; _log = log; _router = router;
        _ollama = new HttpClient { BaseAddress = new Uri(cfg.OllamaUrl), Timeout = cfg.BrainTimeout };
    }


    public async Task<string> CompressAsync(List<ChatMessage> messages, int maxTokens = 4000)
    {
        var total = messages.Sum(m => m.Tokens);
        if (total <= maxTokens) return string.Join("\n", messages.Select(m => $"{m.Role}: {m.Content}"));
        _log.Info($"[ContextCompressor] Compressione necessaria: {total} token > {maxTokens}");
        // Mantieni system + ultimi N messaggi, summarizza il resto
        var systemMsgs = messages.Where(m => m.Role == "system").ToList();
        var recent = messages.Where(m => m.Role != "system").TakeLast(_cfg.ContextWindowSize).ToList();
        var toSummarize = messages.Where(m => m.Role != "system").SkipLast(_cfg.ContextWindowSize).ToList();
        if (toSummarize.Any())
        {
            var summary = await SummarizeAsync(toSummarize);
            var result = $"[SUMMARY] {summary}\n" + string.Join("\n", systemMsgs.Select(m => $"{m.Role}: {m.Content}"))
                + "\n" + string.Join("\n", recent.Select(m => $"{m.Role}: {m.Content}"));
            return result;
        }
        return string.Join("\n", messages.Select(m => $"{m.Role}: {m.Content}"));
    }


    private async Task<string> SummarizeAsync(List<ChatMessage> msgs)
    {
        var text = string.Join("\n", msgs.Select(m => $"{m.Role}: {m.Content}"));
        var prompt = $"Summarizza in 3-5 frasi italiano i seguenti messaggi, mantenendo fatti e decisioni chiave:\n{text}";
        try
        {
            var model = _router.SelectModel(ModelPurpose.Summary);
            var payload = new { model = model.ModelName, prompt, stream = false };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("response").GetString() ?? "";
            return txt.Trim();
        }
        catch (Exception ex)
        {
            _log.Error("[ContextCompressor] Summarize fallito", ex);
            return "[Riassunto non disponibile - errore LLM]";
        }
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    private static double ComputeSentenceScore(string sentence)
    {
        double score = 0;
        var lower = sentence.ToLower();

        // Frasi con risultati concreti valgono di più
        if (lower.Contains("completato") || lower.Contains("success")) score += 2;
        if (lower.Contains("errore") || lower.Contains("fallito")) score += 1.5;
        if (lower.Contains("output") || lower.Contains("risultato")) score += 1.5;
        if (lower.Contains("step") || lower.Contains("passo")) score += 1;

        // Penalizza frasi molto corte o molto lunghe
        if (sentence.Length < 20) score -= 1;
        if (sentence.Length > 500) score -= 0.5;

        // Frasi con numeri tendono a essere più informative
        if (System.Text.RegularExpressions.Regex.IsMatch(sentence, @"\d+")) score += 0.5;

        return score;
    }

    private static string ExtractiveCompress(string text, int maxLength)
    {
        // Algoritmo: tieni le frasi più informative
        var sentences = text.Split(new[] { ". ", ".\n", "\n\n" },
            StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => s.Length > 10)
            .ToList();

        if (!sentences.Any()) return text[..Math.Min(maxLength, text.Length)];

        // Score ogni frase
        var scored = sentences.Select(s => new
        {
            Sentence = s,
            Score = ComputeSentenceScore(s)
        })
        .OrderByDescending(x => x.Score)
        .ToList();

        var sb = new StringBuilder();
        foreach (var item in scored)
        {
            if (sb.Length + item.Sentence.Length > maxLength) break;
            sb.AppendLine(item.Sentence);
        }

        return sb.ToString().Trim();
    }

    public string TruncateIfNeeded(string text, int maxLength)
        => text.Length <= maxLength ? text
            : text[..maxLength / 2] + "\n[...COMPRESSO...]\n" + text[^(maxLength / 4)..];
}
