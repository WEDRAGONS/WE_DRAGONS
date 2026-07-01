// ════════════════════════════════════════════════════════════════════════════
namespace DragonAI.UI;

public class ChatHistoryItemVM
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Summary { get; set; } = "";
    public string DateTimeLabel { get; set; } = "";
}

/// <summary>Costruisce la lista cronologia (titolo, riassunto, giorno/ora) dalle sessioni.</summary>
public static class DragonChatHistory
{
    public static List<ChatHistoryItemVM> Build(IEnumerable<DragonSession> sessions)
    {
        var list = new List<ChatHistoryItemVM>();
        foreach (var s in sessions.OrderByDescending(x => x.LastActivity))
        {
            var firstUser = s.Messages.FirstOrDefault(m => m.Role == "user")?.Content ?? "";
            var summary = s.Messages.FirstOrDefault(m => !string.IsNullOrWhiteSpace(m.Summary))?.Summary
                          ?? (firstUser.Length > 60 ? firstUser[..60] + "…" : firstUser);
            list.Add(new ChatHistoryItemVM
            {
                Id = s.Id,
                Title = string.IsNullOrWhiteSpace(s.Title) ? "Conversazione" : s.Title,
                Summary = summary,
                DateTimeLabel = FormatWhen(s.LastActivity)
            });
        }
        return list;
    }

    private static string FormatWhen(DateTime dt)
    {
        var d = dt.Date; var today = DateTime.Today;
        string day = d == today ? "Oggi" : d == today.AddDays(-1) ? "Ieri" : dt.ToString("dd/MM/yyyy");
        return $"{day} · {dt:HH:mm}";
    }
}

/// <summary>Dragon assegna automaticamente titolo + sottotitolo a una chat.</summary>
public class ChatTitler
{
    private readonly ParallelAIEngine _ai;
    public ChatTitler(ParallelAIEngine ai) { _ai = ai; }

    public async Task<(string title, string subtitle)> GenerateAsync(string firstUserMessage)
    {
        var p = $"Dato il messaggio: \"{firstUserMessage}\"\n" +
                "Rispondi SOLO in JSON: {\"titolo\":\"max 4 parole\",\"sottotitolo\":\"max 8 parole, di cosa parla la chat\"}";
        var raw = await _ai.AskAllAndSynthesizeAsync(p, "", 1);
        try
        {
            var i = raw.IndexOf('{'); var j = raw.LastIndexOf('}');
            if (i >= 0 && j > i)
            {
                using var doc = JsonDocument.Parse(raw[i..(j + 1)]);
                var r = doc.RootElement;
                var t = r.TryGetProperty("titolo", out var tv) ? tv.GetString() : null;
                var s = r.TryGetProperty("sottotitolo", out var sv) ? sv.GetString() : null;
                return (string.IsNullOrWhiteSpace(t) ? "Conversazione" : t!, s ?? "");
            }
        }
        catch { }
        return ("Conversazione", "");
    }
}


// ── v6: view-model dei messaggi per la chat avanzata data-bound ──
public class ChatMessageVM : System.ComponentModel.INotifyPropertyChanged
{
    public string Id { get; set; } = System.Guid.NewGuid().ToString("N");
    public string Role { get; set; } = "assistant"; // user | assistant | system
    private string _content = "";
    public string Content { get => _content; set { _content = value; OnChanged(nameof(Content)); } }
    public string Timestamp { get; set; } = System.DateTime.Now.ToString("HH:mm");
    public bool IsUser => Role == "user";
    public bool IsAssistant => Role == "assistant";
    public bool IsSystem => Role == "system";
    public bool IsTyping { get; set; }
    public string RoleLabel => IsUser ? "TU" : IsSystem ? "SISTEMA" : "DRAGON";
    private string _tools = "";
    public string ToolsText { get => _tools; set { _tools = value; OnChanged(nameof(ToolsText)); OnChanged(nameof(HasTools)); } }
    public bool HasTools => !string.IsNullOrEmpty(_tools);

    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    private void OnChanged(string n) => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(n));
}
