namespace DragonAI.Brain.Obsidian;

// ═══════════════════════════════════════════════════════════════════════════
//  BACKLINK INDEXER — il "collegamento associativo" del cervello: trova e
//  mantiene i link bidirezionali [[wikilink]] fra le note del vault, esattamente
//  come il pannello "Linked mentions" di Obsidian. È la base della memoria
//  associativa a lungo termine: una nota richiama automaticamente tutte
//  quelle che la citano, anche se scritte mesi prima.
// ═══════════════════════════════════════════════════════════════════════════
public class BacklinkIndexer
{
    private static readonly Regex WikiLinkRegex = new(@"\[\[([^\]\|]+)(?:\|[^\]]+)?\]\]", RegexOptions.Compiled);
    private static readonly Regex TagRegex = new(@"(?<![\w/])#([A-Za-z0-9_\-/]+)", RegexOptions.Compiled);

    private readonly Dictionary<string, HashSet<string>> _outgoing = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HashSet<string>> _incoming = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HashSet<string>> _tagsByNote = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();

    public static List<string> ExtractLinks(string markdown)
        => WikiLinkRegex.Matches(markdown).Select(m => m.Groups[1].Value.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public static List<string> ExtractTags(string markdown)
        => TagRegex.Matches(markdown).Select(m => m.Groups[1].Value.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    // Ricostruisce l'intero indice dei backlink a partire dal contenuto corrente di ogni nota del vault.
    public void Reindex(IEnumerable<(string Title, string Content)> notes)
    {
        lock (_lock)
        {
            _outgoing.Clear();
            _incoming.Clear();
            _tagsByNote.Clear();
            var snapshot = notes.ToList();

            foreach (var (title, content) in snapshot)
            {
                var links = ExtractLinks(content);
                _outgoing[title] = new HashSet<string>(links, StringComparer.OrdinalIgnoreCase);
                _tagsByNote[title] = new HashSet<string>(ExtractTags(content), StringComparer.OrdinalIgnoreCase);
                if (!_incoming.ContainsKey(title)) _incoming[title] = new(StringComparer.OrdinalIgnoreCase);
            }
            foreach (var (title, _) in snapshot)
            {
                foreach (var target in _outgoing[title])
                {
                    if (!_incoming.TryGetValue(target, out var set))
                        _incoming[target] = set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    set.Add(title);
                }
            }
        }
    }

    public List<string> GetBacklinks(string title)
    {
        lock (_lock) return _incoming.TryGetValue(title, out var set) ? set.ToList() : new();
    }

    public List<string> GetOutgoingLinks(string title)
    {
        lock (_lock) return _outgoing.TryGetValue(title, out var set) ? set.ToList() : new();
    }

    public List<string> GetTags(string title)
    {
        lock (_lock) return _tagsByNote.TryGetValue(title, out var set) ? set.ToList() : new();
    }

    public List<string> GetNotesByTag(string tag)
    {
        lock (_lock) return _tagsByNote.Where(kv => kv.Value.Contains(tag)).Select(kv => kv.Key).ToList();
    }

    // Note "orfane": esistono nel vault ma nessuna nota le cita — candidate a essere riconnesse.
    public List<string> GetOrphanNotes()
    {
        lock (_lock) return _incoming.Where(kv => kv.Value.Count == 0).Select(kv => kv.Key).ToList();
    }

    // Note più "centrali" del grafo (più citate) — utile per capire cosa il cervello considera importante.
    public List<(string Title, int Backlinks)> GetMostLinked(int top = 10)
    {
        lock (_lock) return _incoming.OrderByDescending(kv => kv.Value.Count).Take(top)
            .Select(kv => (kv.Key, kv.Value.Count)).ToList();
    }

    public List<(string From, string To)> GetGraphEdges()
    {
        lock (_lock) return _outgoing.SelectMany(kv => kv.Value.Select(to => (From: kv.Key, To: to))).ToList();
    }
}
