namespace DragonAI.Helpers;
public static class JsonHelper
{
    public static T? ExtractJson<T>(string raw)
    {
        var json = ExtractJsonBlock(raw);
        if (string.IsNullOrWhiteSpace(json)) return default;
        try { return JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }); }
        catch { return default; }
    }


    public static string ExtractJsonBlock(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        raw = raw.Trim();
        // Rimuovi markdown fences
        var fence = Regex.Match(raw, @"```(?:json)?\s*([\s\S]*?)```");
        if (fence.Success) raw = fence.Groups[1].Value.Trim();
        // Trova primo { o [
        int startObj = raw.IndexOf('{');
        int startArr = raw.IndexOf('[');
        int start = startObj >= 0 && (startArr < 0 || startObj < startArr) ? startObj : startArr;
        if (start < 0) return "";
        // Trova chiusura bilanciata
        char open = raw[start];
        char close = open == '{' ? '}' : ']';
        int depth = 0;
        int end = -1;
        for (int i = start; i < raw.Length; i++)
        {
            if (raw[i] == open) depth++;
            else if (raw[i] == close) { depth--; if (depth == 0) { end = i; break; } }
        }
        if (end < 0) end = raw.Length - 1;
        return raw.Substring(start, end - start + 1);
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    public static bool TryGetProperty(string json, string key, out string value)
    {
        value = "";
        try
        {
            var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty(key, out var prop))
            {
                value = prop.GetString() ?? prop.GetRawText();
                return true;
            }
        }
        catch { }
        return false;
    }
}
