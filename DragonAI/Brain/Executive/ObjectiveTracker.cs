namespace DragonAI.Brain.Executive;
public class ObjectiveTracker
{
    private readonly string _db;
    private readonly LoggingService _log;
    public ObjectiveTracker(DragonConfig cfg, LoggingService log)
    {
        _log = log;
        _db = string.IsNullOrWhiteSpace(cfg.MemoryDbPath) ? PathHelper.GetMemoryDbPath() : cfg.MemoryDbPath;
        InitDb();
    }
    private void InitDb()
    {
        using var c = new SqliteConnection($"Data Source={_db}");
        c.Open();
        var cmd = c.CreateCommand();
        cmd.CommandText = "CREATE TABLE IF NOT EXISTS objectives(id TEXT PRIMARY KEY, description TEXT, status TEXT, created TEXT, priority INTEGER, completed TEXT);";
        cmd.ExecuteNonQuery();
    }
    public async Task AddAsync(string description, int priority = 5)
    {
        using var c = new SqliteConnection($"Data Source={_db}");
        await c.OpenAsync();
        var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO objectives(id,description,status,created,priority) VALUES(@i,@d,'active',@c,@p)";
        cmd.Parameters.AddWithValue("@i", Guid.NewGuid().ToString("N"));
        cmd.Parameters.AddWithValue("@d", description);
        cmd.Parameters.AddWithValue("@c", DateTime.Now.ToString("O"));
        cmd.Parameters.AddWithValue("@p", priority);
        await cmd.ExecuteNonQueryAsync();
    }
    public async Task<List<Objective>> GetActiveAsync()
    {
        var list = new List<Objective>();
        using var c = new SqliteConnection($"Data Source={_db}");
        await c.OpenAsync();
        var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id,description,priority,created FROM objectives WHERE status='active' ORDER BY priority DESC";
        using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new Objective { Id = r.GetString(0), Description = r.GetString(1), Priority = r.GetInt32(2), CreatedAt = DateTime.Parse(r.GetString(3)) });
        }
        return list;
    }
    public async Task CompleteAsync(string id)
    {
        using var c = new SqliteConnection($"Data Source={_db}");
        await c.OpenAsync();
        var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE objectives SET status='completed', completed=@n WHERE id=@i";
        cmd.Parameters.AddWithValue("@i", id);
        cmd.Parameters.AddWithValue("@n", DateTime.Now.ToString("O"));
        await cmd.ExecuteNonQueryAsync();
    }
    public string GetSummary(List<Objective> objs)
    {
        if (objs.Count == 0) return "Nessun obiettivo attivo.";
        return "Obiettivi attivi:\n" + string.Join("\n", objs.Select(o => $"  [P{o.Priority}] {o.Description}"));
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    public async Task<ObjectiveStats> GetStatsAsync()
    {
        using var c = new SqliteConnection($"Data Source={_db}");
        await c.OpenAsync();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            SELECT
              SUM(CASE WHEN status='active' THEN 1 ELSE 0 END),
              SUM(CASE WHEN status='completed' THEN 1 ELSE 0 END),
              SUM(CASE WHEN status='failed' THEN 1 ELSE 0 END),
              AVG(CASE WHEN status='completed' THEN progress ELSE NULL END)
            FROM objectives
            """;
        using var r = await cmd.ExecuteReaderAsync();
        if (r.Read())
            return new ObjectiveStats
            {
                Active = r.IsDBNull(0) ? 0 : r.GetInt32(0),
                Completed = r.IsDBNull(1) ? 0 : r.GetInt32(1),
                Failed = r.IsDBNull(2) ? 0 : r.GetInt32(2),
                AvgCompletionRate = r.IsDBNull(3) ? 0 : r.GetDouble(3)
            };
        return new ObjectiveStats();
    }

    private static async Task<List<ObjectiveEntry>> ReadObjectivesAsync(SqliteCommand cmd)
    {
        var list = new List<ObjectiveEntry>();
        using var r = await cmd.ExecuteReaderAsync();
        while (r.Read())
            list.Add(new ObjectiveEntry
            {
                Id = r.GetString(0),
                Description = r.GetString(1),
                Status = r.GetString(2),
                Created = DateTime.Parse(r.GetString(3)),
                Priority = r.GetInt32(4),
                Progress = r.GetDouble(5)
            });
        return list;
    }

    public async Task UpdateProgressAsync(string id, double progress)
    {
        using var c = new SqliteConnection($"Data Source={_db}");
        await c.OpenAsync();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE objectives SET progress=@p WHERE id=@id";
        cmd.Parameters.AddWithValue("@p", Math.Clamp(progress, 0, 1));
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync();
    }
}



// ── Classi aggiuntive v5 ──────────────────────────────────────────
public class ObjectiveEntry
{
    public string Id { get; set; } = "";
    public string Description { get; set; } = "";
    public string Status { get; set; } = "active";
    public DateTime Created { get; set; }
    public int Priority { get; set; }
    public double Progress { get; set; }
    public string StatusEmoji => Status switch
    {
        "completed" => "✅", "failed" => "❌", "active" => "🔄", _ => "•"
    };
}

public class ObjectiveStats
{
    public int Active { get; set; }
    public int Completed { get; set; }
    public int Failed { get; set; }
    public double AvgCompletionRate { get; set; }
    public int Total => Active + Completed + Failed;
    public double CompletionRate => Total > 0 ? (double)Completed / Total : 0;
}
