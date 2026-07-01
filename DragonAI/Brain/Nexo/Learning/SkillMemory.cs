using System.Text.Json;

namespace DragonAI.Brain.Nexo.Learning;
// Un'abilità appresa: una sequenza di comandi (mouse/tastiera/desktop) che ha
// portato a un risultato, riutilizzabile come un'unica mossa.
public sealed class Skill
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public List<string> Commands { get; set; } = new();
    public DateTime Created { get; set; } = DateTime.UtcNow;
    public int UseCount { get; set; }
    public int Successes { get; set; }
    public double SuccessRate => UseCount == 0 ? 0 : (double)Successes / UseCount;
}

// ════════════════════════════════════════════════════════════════════════════
//  SKILL MEMORY — la memoria delle ABILITÀ. Quando una sequenza di azioni porta
//  a buon fine un compito, Dragon la salva come "skill" e può RIESEGUIRLA tutta
//  in un colpo quando serve di nuovo, invece di ragionarci da capo. È così che
//  costruisce un repertorio di mosse efficaci e diventa più veloce nel tempo.
//  Persistente su file.
// ════════════════════════════════════════════════════════════════════════════
public sealed class SkillMemory
{
    private readonly string _path;
    private readonly DesktopAutomation _desktop;
    private readonly LoggingService _log;
    private readonly object _gate = new();
    private readonly Dictionary<string, Skill> _skills = new(StringComparer.OrdinalIgnoreCase);

    public SkillMemory(string dataDir, DesktopAutomation desktop, LoggingService log)
    {
        Directory.CreateDirectory(dataDir);
        _path = Path.Combine(dataDir, "skills.json");
        _desktop = desktop; _log = log;
        Load();
    }

    public IReadOnlyList<Skill> All { get { lock (_gate) return _skills.Values.ToList(); } }
    public int Count { get { lock (_gate) return _skills.Count; } }

    // Salva (o aggiorna) un'abilità da una sequenza di comandi desktop.
    public void Record(string name, IEnumerable<string> commands, string description = "")
    {
        lock (_gate)
        {
            _skills[name] = new Skill { Name = name, Description = description, Commands = commands.ToList() };
            Save();
        }
        _log.Info($"[Skill] registrata '{name}' ({_skills[name].Commands.Count} passi)");
    }

    public Skill? Find(string name)
    {
        lock (_gate) return _skills.GetValueOrDefault(name);
    }

    public IEnumerable<Skill> Search(string text)
    {
        lock (_gate)
            return _skills.Values.Where(s =>
                s.Name.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                s.Description.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    // Riesegue un'abilità: lancia in sequenza tutti i suoi comandi sul desktop.
    public async Task<string> ReplayAsync(string name, int stepDelayMs = 60)
    {
        Skill? sk; lock (_gate) sk = _skills.GetValueOrDefault(name);
        if (sk == null) return $"Abilità '{name}' non trovata.";

        var sb = new System.Text.StringBuilder();
        bool allOk = true;
        foreach (var cmd in sk.Commands)
        {
            try
            {
                var r = await _desktop.ExecuteAsync(cmd);
                sb.AppendLine($"{cmd} -> {r}");
            }
            catch (Exception ex) { allOk = false; sb.AppendLine($"{cmd} -> ERRORE {ex.Message}"); }
            if (stepDelayMs > 0) await Task.Delay(stepDelayMs);
        }

        lock (_gate) { sk.UseCount++; if (allOk) sk.Successes++; Save(); }
        return $"Abilità '{name}' eseguita ({sk.Commands.Count} passi).\n{sb}";
    }

    public void Remove(string name) { lock (_gate) { if (_skills.Remove(name)) Save(); } }

    private void Save()
    {
        try { File.WriteAllText(_path, JsonSerializer.Serialize(_skills.Values, new JsonSerializerOptions { WriteIndented = true })); }
        catch { }
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_path)) return;
            var list = JsonSerializer.Deserialize<List<Skill>>(File.ReadAllText(_path));
            if (list != null) foreach (var s in list) _skills[s.Name] = s;
        }
        catch { }
    }
}
