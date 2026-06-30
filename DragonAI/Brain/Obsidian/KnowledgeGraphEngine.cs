// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.Brain.Obsidian;
public class KnowledgeGraphEngine
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly string _db;
    private readonly Dictionary<string, KnowledgeNode> _nodeCache = new();
    private readonly object _lock = new();

    public KnowledgeGraphEngine(DragonConfig cfg, LoggingService log)
    {
        _cfg = cfg; _log = log;
        _db = PathHelper.GetKnowledgeGraphPath();
        if (cfg.EnableKnowledgeGraph) InitDb();
    }

    private void InitDb()
    {
        using var c = new SqliteConnection($"Data Source={_db}");
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS nodes (
                id TEXT PRIMARY KEY,
                subject TEXT NOT NULL,
                predicate TEXT NOT NULL,
                object TEXT NOT NULL,
                confidence REAL DEFAULT 0.8,
                created_at TEXT NOT NULL,
                reinforcement_count INTEGER DEFAULT 1,
                source TEXT,
                is_verified INTEGER DEFAULT 0
            );
            CREATE INDEX IF NOT EXISTS idx_nodes_subject ON nodes(subject);
            CREATE INDEX IF NOT EXISTS idx_nodes_predicate ON nodes(predicate);
            """;
        cmd.ExecuteNonQuery();
    }

    public async Task AddNodeAsync(string subject, string predicate, string obj,
        double confidence = 0.8, string? source = null)
    {
        if (!_cfg.EnableKnowledgeGraph) return;
        using var c = new SqliteConnection($"Data Source={_db}");
        await c.OpenAsync();

        // Check esistenza
        using var check = c.CreateCommand();
        check.CommandText = "SELECT id FROM nodes WHERE subject=@s AND predicate=@p AND object=@o LIMIT 1";
        check.Parameters.AddWithValue("@s", subject.ToLower().Trim());
        check.Parameters.AddWithValue("@p", predicate.ToLower().Trim());
        check.Parameters.AddWithValue("@o", obj.ToLower().Trim());
        var exists = await check.ExecuteScalarAsync();

        if (exists != null)
        {
            using var upd = c.CreateCommand();
            upd.CommandText = "UPDATE nodes SET reinforcement_count = reinforcement_count + 1, confidence = MIN(0.99, confidence + 0.03) WHERE id = @id";
            upd.Parameters.AddWithValue("@id", exists.ToString());
            await upd.ExecuteNonQueryAsync();
            return;
        }

        using var ins = c.CreateCommand();
        ins.CommandText = "INSERT INTO nodes(id,subject,predicate,object,confidence,created_at,source) VALUES(@i,@s,@p,@o,@c,@t,@src)";
        ins.Parameters.AddWithValue("@i", Guid.NewGuid().ToString("N"));
        ins.Parameters.AddWithValue("@s", subject.ToLower().Trim());
        ins.Parameters.AddWithValue("@p", predicate.ToLower().Trim());
        ins.Parameters.AddWithValue("@o", obj.ToLower().Trim());
        ins.Parameters.AddWithValue("@c", confidence);
        ins.Parameters.AddWithValue("@t", DateTime.Now.ToString("O"));
        ins.Parameters.AddWithValue("@src", source ?? "");
        await ins.ExecuteNonQueryAsync();
    }

    public async Task<List<KnowledgeNode>> QueryAsync(
        string? subject = null, string? predicate = null, int limit = 20)
    {
        if (!_cfg.EnableKnowledgeGraph) return new();
        using var c = new SqliteConnection($"Data Source={_db}");
        await c.OpenAsync();
        using var cmd = c.CreateCommand();

        var conditions = new List<string>();
        if (!string.IsNullOrEmpty(subject)) { conditions.Add("subject LIKE @s"); cmd.Parameters.AddWithValue("@s", $"%{subject.ToLower()}%"); }
        if (!string.IsNullOrEmpty(predicate)) { conditions.Add("predicate = @p"); cmd.Parameters.AddWithValue("@p", predicate.ToLower()); }

        var where = conditions.Any() ? $"WHERE {string.Join(" AND ", conditions)}" : "";
        cmd.CommandText = $"SELECT * FROM nodes {where} ORDER BY confidence DESC, reinforcement_count DESC LIMIT {limit}";

        var nodes = new List<KnowledgeNode>();
        using var reader = await cmd.ExecuteReaderAsync();
        while (reader.Read())
        {
            nodes.Add(new KnowledgeNode
            {
                Id = reader.GetString(0),
                Subject = reader.GetString(1),
                Predicate = reader.GetString(2),
                Object = reader.GetString(3),
                Confidence = reader.GetDouble(4),
                CreatedAt = DateTime.Parse(reader.GetString(5)),
                ReinforcementCount = reader.GetInt32(6),
                Source = reader.GetString(7),
                IsVerified = reader.GetInt32(8) == 1
            });
        }
        return nodes;
    }

    public async Task<int> GetNodeCountAsync()
    {
        if (!_cfg.EnableKnowledgeGraph) return 0;
        using var c = new SqliteConnection($"Data Source={_db}");
        await c.OpenAsync();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM nodes";
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }
}
