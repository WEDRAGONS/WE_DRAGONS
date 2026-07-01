namespace DragonAI.Brain.Obsidian;

// ═══════════════════════════════════════════════════════════════════════════
//  OBSIDIAN VAULT — la corteccia associativa a lungo termine del cervello.
//
//  Ispirato all'app Obsidian: un "vault" è semplicemente una cartella di
//  file markdown (.md) con frontmatter YAML, collegamenti [[wikilink]]
//  bidirezionali e tag #cartello. Qui la differenza è che a scrivere e
//  rileggere le note è il cervello stesso: ogni concetto importante che
//  emerge da una conversazione, da un piano o da una riflessione diventa
//  una nota durevole, collegata alle altre, leggibile da un umano — e la
//  cartella generata è realmente apribile con la vera app Obsidian, perché
//  rispetta lo stesso formato di file.
//
//  Rispetto al KnowledgeGraphEngine (fatti soggetto-predicato-oggetto in
//  SQLite, ottimo per il ragionamento strutturato) e alla SemanticMemoryEngine
//  (embedding, ottima per la similarità semantica), il vault è la memoria
//  "narrativa" e ispezionabile: spiegazioni, decisioni, appunti di progetto.
// ═══════════════════════════════════════════════════════════════════════════
public class ObsidianVault
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly BacklinkIndexer _index = new();
    private readonly string _vaultDir;
    private readonly object _ioLock = new();
    private DateTime _lastReindex = DateTime.MinValue;

    public ObsidianVault(DragonConfig cfg, LoggingService log)
    {
        _cfg = cfg; _log = log;
        _vaultDir = string.IsNullOrWhiteSpace(cfg.ObsidianVaultPath) ? PathHelper.GetObsidianVaultDir() : cfg.ObsidianVaultPath;
        Directory.CreateDirectory(_vaultDir);
        Directory.CreateDirectory(Path.Combine(_vaultDir, "Daily"));
        ReindexFromDisk();
    }

    public string VaultPath => _vaultDir;
    public BacklinkIndexer Index => _index;

    // ── Scrittura ────────────────────────────────────────────────────────
    public async Task<string> WriteNoteAsync(string title, string content, IEnumerable<string>? tags = null, string? source = null)
    {
        var safeTitle = PathHelper.SanitizeFileName(title);
        var path = Path.Combine(_vaultDir, safeTitle + ".md");
        var existed = File.Exists(path);
        var createdAt = existed ? ExtractFrontmatterDate(await ReadAllTextSafeAsync(path), "created") ?? DateTime.Now : DateTime.Now;

        var tagList = (tags ?? Enumerable.Empty<string>()).Concat(BacklinkIndexer.ExtractTags(content)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var frontmatter =
            "---\n" +
            $"title: {title}\n" +
            $"created: {createdAt:yyyy-MM-dd HH:mm:ss}\n" +
            $"updated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n" +
            (string.IsNullOrWhiteSpace(source) ? "" : $"source: {source}\n") +
            (tagList.Count > 0 ? $"tags: [{string.Join(", ", tagList)}]\n" : "") +
            "---\n\n";

        lock (_ioLock) File.WriteAllText(path, frontmatter + content.TrimEnd() + "\n");
        await Task.CompletedTask;
        ReindexFromDisk();
        _log.Info($"[Obsidian] Nota {(existed ? "aggiornata" : "creata")}: {title}");
        return path;
    }

    // Annota in coda alla "daily note" di oggi, come l'omonima funzione di Obsidian:
    // un diario continuo di ciò che il cervello osserva/decide, giorno per giorno.
    public async Task AppendToDailyNoteAsync(string entry)
    {
        var dailyTitle = DateTime.Now.ToString("yyyy-MM-dd");
        var path = Path.Combine(_vaultDir, "Daily", dailyTitle + ".md");
        var line = $"- [{DateTime.Now:HH:mm}] {entry}\n";
        lock (_ioLock)
        {
            if (!File.Exists(path)) File.WriteAllText(path, $"---\ntitle: {dailyTitle}\ntype: daily\n---\n\n");
            File.AppendAllText(path, line);
        }
        await Task.CompletedTask;
    }

    public bool DeleteNote(string title)
    {
        var path = Path.Combine(_vaultDir, PathHelper.SanitizeFileName(title) + ".md");
        if (!File.Exists(path)) return false;
        lock (_ioLock) File.Delete(path);
        ReindexFromDisk();
        return true;
    }

    // ── Lettura ──────────────────────────────────────────────────────────
    public async Task<VaultNote?> ReadNoteAsync(string title)
    {
        var path = Path.Combine(_vaultDir, PathHelper.SanitizeFileName(title) + ".md");
        if (!File.Exists(path)) return null;
        var raw = await ReadAllTextSafeAsync(path);
        return ParseNote(title, raw, path);
    }

    public IEnumerable<string> ListNoteTitles()
        => Directory.Exists(_vaultDir)
            ? Directory.GetFiles(_vaultDir, "*.md", SearchOption.AllDirectories).Select(p => Path.GetFileNameWithoutExtension(p))
            : Enumerable.Empty<string>();

    // Ricerca testuale semplice su titolo/contenuto/tag — senza dipendenze esterne,
    // sempre disponibile anche quando la ricerca semantica non lo è.
    public async Task<List<VaultNote>> SearchAsync(string query, int limit = 20)
    {
        var results = new List<(VaultNote Note, int Score)>();
        var terms = query.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var path in Directory.EnumerateFiles(_vaultDir, "*.md", SearchOption.AllDirectories))
        {
            var title = Path.GetFileNameWithoutExtension(path);
            var raw = await ReadAllTextSafeAsync(path);
            var haystack = (title + "\n" + raw).ToLowerInvariant();
            var score = terms.Count(t => haystack.Contains(t));
            if (score > 0) results.Add((ParseNote(title, raw, path), score));
        }
        return results.OrderByDescending(r => r.Score).Take(limit).Select(r => r.Note).ToList();
    }

    public List<string> GetBacklinks(string title) => _index.GetBacklinks(title);
    public List<string> GetOutgoingLinks(string title) => _index.GetOutgoingLinks(title);
    public List<string> GetNotesByTag(string tag) => _index.GetNotesByTag(tag);
    public List<(string Title, int Backlinks)> GetMostCentralNotes(int top = 10) => _index.GetMostLinked(top);
    public List<(string From, string To)> GetGraphEdges() => _index.GetGraphEdges();

    public VaultStats GetStats() => new()
    {
        TotalNotes = ListNoteTitles().Count(),
        OrphanNotes = _index.GetOrphanNotes().Count,
        TotalLinks = _index.GetGraphEdges().Count,
        LastReindexAt = _lastReindex,
        VaultPath = _vaultDir
    };

    // ── Indicizzazione ──────────────────────────────────────────────────
    // Rilegge tutte le note dal disco e ricostruisce i backlink. Va richiamato dopo ogni
    // scrittura, ma anche periodicamente: il vault è una cartella reale, l'utente potrebbe
    // averla modificata a mano (o con la vera app Obsidian) fuori da Dragon.
    public void ReindexFromDisk()
    {
        if (!Directory.Exists(_vaultDir)) return;
        var notes = new List<(string Title, string Content)>();
        foreach (var path in Directory.EnumerateFiles(_vaultDir, "*.md", SearchOption.AllDirectories))
        {
            try { notes.Add((Path.GetFileNameWithoutExtension(path), File.ReadAllText(path))); }
            catch (Exception ex) { _log.Warn($"[Obsidian] Lettura fallita per {path}: {ex.Message}"); }
        }
        _index.Reindex(notes);
        _lastReindex = DateTime.Now;
    }

    private static VaultNote ParseNote(string title, string raw, string path)
    {
        var body = raw;
        var frontTags = new List<string>();
        if (raw.StartsWith("---"))
        {
            var end = raw.IndexOf("\n---", 3, StringComparison.Ordinal);
            if (end > 0)
            {
                var fm = raw[3..end];
                body = raw[(end + 4)..].TrimStart('\n');
                var tagsLine = fm.Split('\n').FirstOrDefault(l => l.TrimStart().StartsWith("tags:"));
                if (tagsLine != null)
                    frontTags = tagsLine.Split(':', 2)[1].Trim().Trim('[', ']')
                        .Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).ToList();
            }
        }
        return new VaultNote
        {
            Title = title,
            Path = path,
            Content = body,
            Tags = frontTags.Concat(BacklinkIndexer.ExtractTags(body)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            Links = BacklinkIndexer.ExtractLinks(body),
            ModifiedAt = File.Exists(path) ? File.GetLastWriteTime(path) : DateTime.Now
        };
    }

    private static DateTime? ExtractFrontmatterDate(string raw, string key)
    {
        var line = raw.Split('\n').FirstOrDefault(l => l.TrimStart().StartsWith($"{key}:"));
        if (line == null) return null;
        return DateTime.TryParse(line.Split(':', 2)[1].Trim(), out var dt) ? dt : null;
    }

    private static async Task<string> ReadAllTextSafeAsync(string path)
    {
        try { return await File.ReadAllTextAsync(path); }
        catch { return ""; }
    }
}

public class VaultNote
{
    public string Title { get; set; } = "";
    public string Path { get; set; } = "";
    public string Content { get; set; } = "";
    public List<string> Tags { get; set; } = new();
    public List<string> Links { get; set; } = new();
    public DateTime ModifiedAt { get; set; }
}

public class VaultStats
{
    public int TotalNotes { get; set; }
    public int OrphanNotes { get; set; }
    public int TotalLinks { get; set; }
    public DateTime LastReindexAt { get; set; }
    public string VaultPath { get; set; } = "";
}
