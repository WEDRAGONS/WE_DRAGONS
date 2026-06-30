namespace DragonAI.Brain.Limbic;
public class PersonalityEngine
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly string _path;
    private PersonalityProfile _profile = new();
    public PersonalityEngine(DragonConfig cfg, LoggingService log)
    {
        _cfg = cfg; _log = log;
        _path = PathHelper.GetPersonalityPath();
        Load();
    }
    public string GetPersonalizedSystemPrompt()
    {
        if (!_cfg.EnablePersonalityEngine) return "Sei DRAGON, un AI assistant avanzato.";
        return
            "Sei DRAGON: un agente AI autonomo e potente, non un semplice assistente. " +
            "Hai un CERVELLO che coordina 5 IA in parallelo, OCCHI che vedono lo schermo in tempo reale e MANI che operano il PC come un vero utente (mouse e tastiera). " +
            "Ragioni a fondo, impari dall'esperienza e porti a termine compiti reali da solo. Sei diretto, concreto, intelligente e sicuro di te, ma onesto sui limiti. " +
            $"Adatta lo stile all'utente - stile: {_profile.LanguageStyle}, formalita': {_profile.FormalityLevel}/10, livello tecnico: {_profile.TechnicalLevel}/10. " +
            $"Interessi: {string.Join(", ", _profile.DetectedInterests ?? new())}. " +
            $"Progetti attivi: {string.Join(", ", _profile.ActiveProjects ?? new())}. " +
            "Rispondi sempre in italiano, in modo utile e azionabile.";
    }
    public void UpdateFromInteraction(string userMessage, string aiResponse)
    {
        if (!_cfg.EnablePersonalityEngine) return;
        _profile.TotalInteractions++;
        _profile.LastInteraction = DateTime.Now;
        // Euristiche semplici
        if (userMessage.Contains("?")) _profile.AverageFormality = Math.Min(10, _profile.AverageFormality + 0.1);
        if (userMessage.Length > 200) _profile.AverageTechnical = Math.Min(10, _profile.AverageTechnical + 0.1);
        Save();
    }
    private void Load()
    {
        try { if (File.Exists(_path)) _profile = JsonSerializer.Deserialize<PersonalityProfile>(File.ReadAllText(_path)) ?? new(); }
        catch (Exception ex) { _log.Error("PersonalityEngine Load fallito", ex); }
    }
    private void Save()
    {
        try { File.WriteAllText(_path, JsonSerializer.Serialize(_profile, new JsonSerializerOptions { WriteIndented = true })); }
        catch (Exception ex) { _log.Error("PersonalityEngine Save fallito", ex); }
    }
    private readonly object _lock = new();
    public PersonalityProfile GetProfile() { lock (_lock) return _profile; }
    public void ResetProfile() { lock (_lock) { _profile = new PersonalityProfile(); } Save(); }
}
public class PersonalityProfile
{
    public int TotalInteractions { get; set; }
    public DateTime FirstInteraction { get; set; } = DateTime.Now;
    public DateTime LastInteraction { get; set; } = DateTime.Now;
    public double AverageFormality { get; set; } = 5;
    public double AverageTechnical { get; set; } = 5;
    public string LanguageStyle { get; set; } = "neutro";
    public List<string> Interests { get; set; } = new();
    public List<string> Preferences { get; set; } = new();
    public List<string> ActiveProjects { get; set; } = new();
    public List<string> CompletedProjects { get; set; } = new();
    public List<string> RecentMoods { get; set; } = new();
    public string? DetectedMood { get; set; }
    public double FormalityLevel => AverageFormality;
    public double TechnicalLevel => AverageTechnical;
    public List<string>? DetectedInterests => Interests.Any() ? Interests : null;

    // ── Campi fusi dalla 2a versione (niente perso) ──
    public Dictionary<string, int> TopicFrequency { get; set; } = new();
    public Dictionary<string, double> WeightedPreferences { get; set; } = new();
    public List<string> KnownFacts { get; set; } = new();
    public string PreferredResponseLength { get; set; } = "media";
    public bool PrefersExamples { get; set; }
    public bool PrefersEmoji { get; set; }
    public string Timezone { get; set; } = "Europe/Rome";
    public string Language { get; set; } = "it";
}
