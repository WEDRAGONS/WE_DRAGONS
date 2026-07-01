using System.Text.Json;

namespace DragonAI.Brain.Nexo.Learning;
// ════════════════════════════════════════════════════════════════════════════
//  Un EPISODIO di apprendimento: la traccia di un compito affrontato da Dragon,
//  con la strategia usata, l'esito, la qualità, la latenza e la ricompensa.
//  È il "ricordo operativo" da cui il cervello impara a migliorare nel tempo.
// ════════════════════════════════════════════════════════════════════════════
public sealed class LearningEpisode
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public string TaskType { get; set; } = "general";
    public string Strategy { get; set; } = "direct";
    public string ContextKey { get; set; } = "";
    public bool Success { get; set; }
    public double Quality { get; set; }        // 0..1
    public double LatencyMs { get; set; }
    public double Reward { get; set; }         // calcolata
    public string Notes { get; set; } = "";
    public Dictionary<string, double> Features { get; set; } = new();
}

// Statistiche aggregate per coppia (tipo-compito, strategia): la base del bandit.
public sealed class StrategyStat
{
    public string TaskType { get; set; } = "";
    public string Strategy { get; set; } = "";
    public int Count { get; set; }
    public double TotalReward { get; set; }
    public double AvgReward => Count == 0 ? 0 : TotalReward / Count;
    public int Successes { get; set; }
    public double SuccessRate => Count == 0 ? 0 : (double)Successes / Count;
    public double AvgLatencyMs { get; set; }
    public DateTime LastUsed { get; set; } = DateTime.MinValue;
}

// ════════════════════════════════════════════════════════════════════════════
//  ARCHIVIO PERSISTENTE degli episodi e delle statistiche di strategia.
//  Su file JSON, thread-safe. Sopravvive ai riavvii: l'apprendimento si accumula.
// ════════════════════════════════════════════════════════════════════════════
public sealed class EpisodeStore
{
    private readonly string _episodesPath;
    private readonly string _statsPath;
    private readonly object _gate = new();
    private readonly List<LearningEpisode> _episodes = new();
    private readonly Dictionary<string, StrategyStat> _stats = new();

    public EpisodeStore(string dataDir)
    {
        Directory.CreateDirectory(dataDir);
        _episodesPath = Path.Combine(dataDir, "learning_episodes.jsonl");
        _statsPath = Path.Combine(dataDir, "learning_stats.json");
        Load();
    }

    public IReadOnlyList<LearningEpisode> Episodes { get { lock (_gate) return _episodes.ToList(); } }
    public IReadOnlyCollection<StrategyStat> Stats { get { lock (_gate) return _stats.Values.ToList(); } }
    public int TotalEpisodes { get { lock (_gate) return _episodes.Count; } }

    private static string Key(string taskType, string strategy) => $"{taskType}::{strategy}";

    public void Add(LearningEpisode ep)
    {
        lock (_gate)
        {
            _episodes.Add(ep);
            if (_episodes.Count > 5000) _episodes.RemoveRange(0, _episodes.Count - 5000);

            var k = Key(ep.TaskType, ep.Strategy);
            if (!_stats.TryGetValue(k, out var st))
                _stats[k] = st = new StrategyStat { TaskType = ep.TaskType, Strategy = ep.Strategy };
            st.Count++;
            st.TotalReward += ep.Reward;
            if (ep.Success) st.Successes++;
            st.AvgLatencyMs = (st.AvgLatencyMs * (st.Count - 1) + ep.LatencyMs) / st.Count;
            st.LastUsed = ep.Timestamp;

            TryAppend(ep);
            TrySaveStats();
        }
    }

    public IReadOnlyList<StrategyStat> StatsFor(string taskType)
    {
        lock (_gate) return _stats.Values.Where(s => s.TaskType == taskType).ToList();
    }

    public int TotalCountFor(string taskType)
    {
        lock (_gate) return _stats.Values.Where(s => s.TaskType == taskType).Sum(s => s.Count);
    }

    private void TryAppend(LearningEpisode ep)
    {
        try { File.AppendAllText(_episodesPath, JsonSerializer.Serialize(ep) + "\n"); }
        catch { /* persistenza best-effort */ }
    }

    private void TrySaveStats()
    {
        try { File.WriteAllText(_statsPath, JsonSerializer.Serialize(_stats.Values, new JsonSerializerOptions { WriteIndented = true })); }
        catch { }
    }

    private void Load()
    {
        try
        {
            if (File.Exists(_episodesPath))
                foreach (var line in File.ReadLines(_episodesPath))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var ep = JsonSerializer.Deserialize<LearningEpisode>(line);
                    if (ep != null) _episodes.Add(ep);
                }
            if (File.Exists(_statsPath))
            {
                var list = JsonSerializer.Deserialize<List<StrategyStat>>(File.ReadAllText(_statsPath));
                if (list != null) foreach (var s in list) _stats[Key(s.TaskType, s.Strategy)] = s;
            }
        }
        catch { /* file assente o corrotto: si riparte puliti */ }
    }
}
