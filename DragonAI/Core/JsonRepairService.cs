namespace DragonAI.Core;
public class JsonRepairService
{
    private readonly LoggingService _log;
    public JsonRepairService(LoggingService log) { _log = log; }


    public string TryRepairJson(string broken)
    {
        if (string.IsNullOrWhiteSpace(broken)) return "";
        var original = broken;
        try
        {
            // 1. Estrai blocco JSON
            broken = ExtractJsonBlock(broken);
            // 2. Rimuovi trailing commas
            broken = Regex.Replace(broken, @",(\s*[}\]])", "$1");
            // 3. Sostituisci single quotes con double (semplificato)
            broken = FixQuotes(broken);
            // 4. Correggi proprietà senza virgolette
            broken = Regex.Replace(broken, @"([{,]\s*)([a-zA-Z_][a-zA-Z0-9_]*)\s*:", "$1\"$2\":");
            // 5. Verifica
            using var doc = JsonDocument.Parse(broken);
            return broken;
        }
        catch (Exception ex)
        {
            _log.Warn($"[JsonRepair] Riparazione fallita: {ex.Message}. Input: {original[..Math.Min(200, original.Length)]}");
            return "";
        }
    }


    public T? DeserializeWithRepair<T>(string raw)
    {
        var json = TryRepairJson(raw);
        if (string.IsNullOrWhiteSpace(json)) return default;
        try
        {
            return JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (Exception ex)
        {
            _log.Error($"[JsonRepair] Deserializzazione fallita: {ex.Message}", ex);
            return default;
        }
    }


    private static string ExtractJsonBlock(string raw)
    {
        raw = raw.Trim();
        var m = Regex.Match(raw, @"```(?:json)?\s*([\s\S]*?)```");
        if (m.Success) raw = m.Groups[1].Value.Trim();
        int start = raw.IndexOf('{');
        int arr = raw.IndexOf('[');
        int s = start >= 0 && (arr < 0 || start < arr) ? start : arr;
        if (s < 0) return raw;
        char open = raw[s];
        char close = open == '{' ? '}' : ']';
        int d = 0, e = -1;
        for (int i = s; i < raw.Length; i++)
        {
            if (raw[i] == open) d++;
            else if (raw[i] == close) { d--; if (d == 0) { e = i; break; } }
        }
        if (e < 0) e = raw.Length - 1;
        return raw.Substring(s, e - s + 1);
    }


    private static string FixQuotes(string s)
    {
        // Sostituzione semplificata: se non ci sono doppie apici chiave-valore, prova singole
        // Altrimenti lascia stare per evitare danni
        if (!s.Contains('"') && s.Contains('\''))
        {
            var sb = new System.Text.StringBuilder();
            bool inString = false;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\'' && (i == 0 || s[i - 1] != '\\'))
                {
                    inString = !inString;
                    sb.Append('"');
                }
                else sb.Append(s[i]);
            }
            return sb.ToString();
        }
        return s;
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    public bool IsValidJson(string json)
    {
        try { JsonDocument.Parse(json); return true; }
        catch { return false; }
    }
}