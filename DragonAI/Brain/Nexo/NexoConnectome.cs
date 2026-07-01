namespace DragonAI.Brain.Nexo;

public enum ConnectomeNodeKind { Episodic, Semantic, VaultNote, Procedural }
public enum ConnectomeEdgeKind { Association, SameEntity, WikiLink, Temporal }

// Un nodo del Connettoma: un ricordo episodico, un fatto strutturato o una nota del vault
// — tutti rappresentati nella STESSA forma, perché per il motore di ragionamento sono
// la STESSA cosa: un punto di significato nell'unica memoria del cervello.
public sealed class ConnectomeNode
{
    public string Id { get; set; } = "";
    public string Content { get; set; } = "";
    public ConnectomeNodeKind Kind { get; set; }
    public double Salience { get; set; }
    public string Source { get; set; } = "";
    public DateTime LastTouchedAt { get; set; } = DateTime.Now;
}

// Il risultato di un attraversamento: non tre elenchi separati (memoria, fatti, note) ma
// un solo elenco ordinato per attivazione, con la prova esplicita del percorso che ce l'ha
// portato in cima — così il cervello può sempre spiegare "perché" ha scelto proprio questo.
public sealed class ConnectomeAssociation
{
    public string Query { get; set; } = "";
    public List<ConnectomeNode> Nodes { get; set; } = new();
    public Dictionary<string, double> Activations { get; set; } = new();
    public int TotalNodesInGraph { get; set; }
    public int TotalEdgesInGraph { get; set; }

    // Traccia leggibile: collega la risposta a nodi specifici della memoria, con la loro provenienza.
    public string Explain()
    {
        if (Nodes.Count == 0) return "Nessun nodo del Connettoma attivato per questa richiesta.";
        return string.Join("\n", Nodes.Select(n =>
            $"- [{n.Kind}/{n.Source}] (attivazione {Activations.GetValueOrDefault(n.Id):F2}) {Truncate(n.Content, 140)}"));
    }

    private static string Truncate(string s, int n) => string.IsNullOrEmpty(s) || s.Length <= n ? s : s[..n] + "…";
}

// ════════════════════════════════════════════════════════════════════════════
//  NEXO CONNECTOME — il grafo unico del cervello.
//
//  Non è un modulo che "collega" memoria episodica, fatti strutturati e note del
//  vault: è la rappresentazione in cui quelle tre fonti smettono di essere fonti
//  distinte e diventano nodi dello stesso grafo, uniti da sinapsi pesate. Il
//  motore di ragionamento (DragonBrainOS) non interroga più CognitiveMemory, poi
//  KnowledgeGraphEngine, poi ObsidianVault in sequenza: interroga il Connettoma
//  una volta sola, e il Connettoma attraversa tutto da solo.
//
//  Meccanismo: propagazione dell'attivazione (spreading activation) — il modello
//  classico della memoria associativa umana (Collins & Loftus, 1975). L'attivazione
//  parte dai nodi che la query tocca direttamente (valore 1.0) e si diffonde ai
//  vicini attraverso le sinapsi, moltiplicata per il loro peso e attenuata ad ogni
//  passo. Il risultato non è "cosa contiene ogni fonte", è "cosa si accende nella
//  mente quando ci si pensa" — esattamente come funziona il richiamo umano.
//
//  Le sinapsi si rinforzano (plasticità hebbiana, la stessa logica già usata da
//  NeuralBus e SynapticNetwork): ogni volta che due nodi vengono attivati insieme
//  in una risposta che si è rivelata buona, il legame fra loro si rafforza. Il
//  grafo impara quali associazioni contano davvero, non resta statico.
//
//  Non introduce un nuovo formato di persistenza: legge e scrive attraverso le
//  fonti già esistenti (CognitiveMemory su SQLite, KnowledgeGraphEngine su SQLite,
//  ObsidianVault su file .md) — è la vista unificata su quei dati, non un quarto
//  archivio. Solo le sinapsi apprese (i pesi rinforzati) vengono persistite a
//  parte, perché sono l'unica cosa che il Connettoma stesso genera.
// ════════════════════════════════════════════════════════════════════════════
public sealed class NexoConnectome
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly CognitiveMemory _memory;
    private readonly KnowledgeGraphEngine _graph;
    private readonly ObsidianVault? _vault;
    private readonly NexoBrain? _nexo;

    private readonly ConcurrentDictionary<string, ConnectomeNode> _nodes = new();
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, double>> _adjacency = new();
    private readonly string _synapsesPath;

    private const double DecayPerStep = 0.55;
    private const double MinActivation = 0.03;
    private const double HebbianStep = 0.15;

    public NexoConnectome(DragonConfig cfg, LoggingService log, CognitiveMemory memory, KnowledgeGraphEngine graph,
        ObsidianVault? vault = null, NexoBrain? nexo = null)
    {
        _cfg = cfg; _log = log; _memory = memory; _graph = graph; _vault = vault; _nexo = nexo;
        _synapsesPath = Path.Combine(PathHelper.GetNexoDataDir(), "connectome_synapses.json");
        LoadSynapses();
    }

    public int NodeCount => _nodes.Count;
    public int EdgeCount => _adjacency.Sum(kv => kv.Value.Count) / 2;

    // Il punto di accesso unico alla memoria del cervello: un solo attraversamento del grafo,
    // mai tre ricerche separate presentate una dopo l'altra.
    public async Task<ConnectomeAssociation> AssociateAsync(string query, int limit = 8)
    {
        var seeds = new List<ConnectomeNode>();

        // Semi dalla memoria: Nexo (guardia metacognitiva + oblio + fiducia) se attivo,
        // altrimenti la memoria cognitiva diretta — mai due volte la stessa fonte.
        try
        {
            if (_nexo != null && _cfg.EnableNexoBrain)
            {
                var ranked = await _nexo.RecallAsync(query, 6);
                foreach (var r in ranked)
                    seeds.Add(UpsertNode(NodeId("mem", r.Memory.Id), r.Memory.Content, ConnectomeNodeKind.Episodic,
                        r.EffectiveSalience * 0.6 + r.TrustScore * 0.4, "nexo"));
            }
            else
            {
                var mem = await _memory.SearchAsync(query, 6);
                foreach (var m in mem)
                    seeds.Add(UpsertNode(NodeId("mem", m.Id), m.Content, ConnectomeNodeKind.Episodic, m.Importance, "memoria"));
            }
        }
        catch (Exception ex) { _log.Warn($"[Connectome] semina memoria fallita: {ex.Message}"); }

        // Semi dai fatti strutturati: fatti con lo stesso soggetto sono la stessa entità,
        // quindi collegati fra loro con un peso pieno (non è associazione, è identità condivisa).
        try
        {
            var facts = await _graph.QueryAsync(limit: 8);
            var bySubject = facts.GroupBy(f => f.Subject);
            foreach (var group in bySubject)
            {
                ConnectomeNode? prev = null;
                foreach (var f in group)
                {
                    var node = UpsertNode(NodeId("fact", f.Id), $"{f.Subject} {f.Predicate} {f.Object}", ConnectomeNodeKind.Semantic, f.Confidence, "grafo");
                    seeds.Add(node);
                    if (prev != null) Link(prev.Id, node.Id, 0.7, ConnectomeEdgeKind.SameEntity);
                    prev = node;
                }
            }
        }
        catch (Exception ex) { _log.Warn($"[Connectome] semina fatti fallita: {ex.Message}"); }

        // Semi dal vault: i [[wikilink]] SONO già sinapsi bidirezionali dichiarate dall'autore
        // (il cervello stesso, quando scrive una nota) — le trattiamo come tali, peso pieno.
        if (_vault != null && _cfg.EnableObsidianVault)
        {
            try
            {
                var notes = await _vault.SearchAsync(query, 4);
                foreach (var n in notes)
                {
                    var node = UpsertNode(NodeId("vault", n.Title), $"[[{n.Title}]] {n.Content}", ConnectomeNodeKind.VaultNote, 0.75, "vault");
                    seeds.Add(node);
                    foreach (var linkedTitle in n.Links.Take(6))
                    {
                        var linkedNote = await _vault.ReadNoteAsync(linkedTitle);
                        if (linkedNote == null) continue;
                        var linkedNode = UpsertNode(NodeId("vault", linkedNote.Title), $"[[{linkedNote.Title}]] {linkedNote.Content}", ConnectomeNodeKind.VaultNote, 0.6, "vault");
                        Link(node.Id, linkedNode.Id, 0.8, ConnectomeEdgeKind.WikiLink);
                    }
                }
            }
            catch (Exception ex) { _log.Warn($"[Connectome] semina vault fallita: {ex.Message}"); }
        }

        // I semi che condividono contenuto (anche fra fonti diverse) sono collegati per
        // associazione: è qui che la fusione avviene davvero — un fatto e un ricordo e una
        // nota che parlano della stessa cosa diventano vicini nello stesso grafo.
        CrossLinkBySimilarity(seeds);

        // Propagazione dell'attivazione dai semi, attraverso tutte le sinapsi del Connettoma
        // (non solo quelle appena create in questa richiesta: l'intero grafo accumulato nel tempo).
        var activation = SpreadActivation(seeds.Select(s => s.Id).Distinct());

        var top = activation.OrderByDescending(kv => kv.Value)
            .Where(kv => _nodes.ContainsKey(kv.Key))
            .Take(limit)
            .ToList();

        return new ConnectomeAssociation
        {
            Query = query,
            Nodes = top.Select(kv => _nodes[kv.Key]).ToList(),
            Activations = top.ToDictionary(kv => kv.Key, kv => kv.Value),
            TotalNodesInGraph = _nodes.Count,
            TotalEdgesInGraph = EdgeCount
        };
    }

    // Rinforzo hebbiano da un esito reale: i nodi che hanno contribuito a una risposta buona
    // vedono le proprie sinapsi reciproche rafforzate — la stessa plasticità già usata dal
    // NeuralBus e dalla SynapticNetwork, qui applicata al grafo associativo.
    public void Reinforce(IEnumerable<string> activatedNodeIds, double outcomeQuality)
    {
        var ids = activatedNodeIds.Where(_nodes.ContainsKey).ToList();
        if (ids.Count < 2) return;
        var delta = HebbianStep * (outcomeQuality - 0.5) * 2; // rinforza se buono, indebolisce se scarso
        for (int i = 0; i < ids.Count; i++)
            for (int j = i + 1; j < ids.Count; j++)
                Link(ids[i], ids[j], Math.Clamp(delta, -HebbianStep, HebbianStep), ConnectomeEdgeKind.Association);
        SaveSynapses();
    }

    private ConnectomeNode UpsertNode(string id, string content, ConnectomeNodeKind kind, double salience, string source)
    {
        return _nodes.AddOrUpdate(id,
            _ => new ConnectomeNode { Id = id, Content = Truncate(content, 500), Kind = kind, Salience = salience, Source = source, LastTouchedAt = DateTime.Now },
            (_, existing) => { existing.LastTouchedAt = DateTime.Now; existing.Salience = Math.Max(existing.Salience, salience); return existing; });
    }

    private void Link(string fromId, string toId, double weight, ConnectomeEdgeKind kind)
    {
        if (fromId == toId || string.IsNullOrEmpty(fromId) || string.IsNullOrEmpty(toId)) return;
        var a = _adjacency.GetOrAdd(fromId, _ => new ConcurrentDictionary<string, double>());
        var b = _adjacency.GetOrAdd(toId, _ => new ConcurrentDictionary<string, double>());
        a.AddOrUpdate(toId, Math.Clamp(weight, -1, 1), (_, w) => Math.Clamp(w + weight * 0.3, 0.01, 1.0));
        b.AddOrUpdate(fromId, Math.Clamp(weight, -1, 1), (_, w) => Math.Clamp(w + weight * 0.3, 0.01, 1.0));
    }

    // Propagazione dell'attivazione: dai nodi seme (attivazione 1.0) verso i vicini, moltiplicata
    // per il peso della sinapsi e attenuata ad ogni passo — il richiamo associativo, non una ricerca.
    private Dictionary<string, double> SpreadActivation(IEnumerable<string> seedIds)
    {
        var activation = new Dictionary<string, double>();
        foreach (var id in seedIds) activation[id] = 1.0;

        var frontier = new HashSet<string>(activation.Keys);
        for (int step = 0; step < Math.Max(1, _cfg.ConnectomeSpreadingDepth); step++)
        {
            var next = new Dictionary<string, double>();
            foreach (var nodeId in frontier)
            {
                if (!_adjacency.TryGetValue(nodeId, out var neighbors)) continue;
                var baseActivation = activation.GetValueOrDefault(nodeId);
                foreach (var kv in neighbors)
                {
                    if (kv.Value < _cfg.ConnectomeMinEdgeWeight) continue;
                    var incoming = baseActivation * kv.Value * DecayPerStep;
                    if (incoming < MinActivation) continue;
                    if (!next.TryGetValue(kv.Key, out var cur) || incoming > cur) next[kv.Key] = incoming;
                }
            }
            if (next.Count == 0) break;
            var newFrontier = new HashSet<string>();
            foreach (var kv in next)
            {
                var prior = activation.GetValueOrDefault(kv.Key);
                if (kv.Value > prior) { activation[kv.Key] = kv.Value; newFrontier.Add(kv.Key); }
            }
            if (newFrontier.Count == 0) break;
            frontier = newFrontier;
        }
        return activation;
    }

    private void CrossLinkBySimilarity(List<ConnectomeNode> seeds)
    {
        for (int i = 0; i < seeds.Count; i++)
            for (int j = i + 1; j < seeds.Count; j++)
            {
                var overlap = TokenOverlap(seeds[i].Content, seeds[j].Content);
                if (overlap >= 0.12) Link(seeds[i].Id, seeds[j].Id, overlap, ConnectomeEdgeKind.Association);
            }
    }

    private static double TokenOverlap(string a, string b)
    {
        var ta = Tokenize(a); var tb = Tokenize(b);
        if (ta.Count == 0 || tb.Count == 0) return 0;
        var inter = ta.Intersect(tb).Count();
        var union = ta.Union(tb).Count();
        return union == 0 ? 0 : (double)inter / union;
    }

    private static HashSet<string> Tokenize(string s)
        => new(Regex.Matches(s.ToLowerInvariant(), @"\w{4,}").Select(m => m.Value));

    private static string NodeId(string prefix, string key) => $"{prefix}:{key}";
    private static string Truncate(string s, int n) => string.IsNullOrEmpty(s) || s.Length <= n ? s : s[..n] + "…";

    // ── Persistenza delle sole sinapsi apprese: il grafo dei nodi si ricostruisce dalle fonti
    //    reali ad ogni avvio, ma i pesi che il Connettoma ha imparato non vanno persi. ──
    private sealed record SynapseRecord(string From, string To, double Weight);

    private void SaveSynapses()
    {
        try
        {
            var records = new List<SynapseRecord>();
            var seen = new HashSet<string>();
            foreach (var kv in _adjacency)
                foreach (var n in kv.Value)
                {
                    var key = string.CompareOrdinal(kv.Key, n.Key) < 0 ? $"{kv.Key}|{n.Key}" : $"{n.Key}|{kv.Key}";
                    if (!seen.Add(key)) continue;
                    records.Add(new SynapseRecord(kv.Key, n.Key, n.Value));
                }
            Directory.CreateDirectory(Path.GetDirectoryName(_synapsesPath)!);
            File.WriteAllText(_synapsesPath, JsonSerializer.Serialize(records));
        }
        catch (Exception ex) { _log.Warn($"[Connectome] salvataggio sinapsi fallito: {ex.Message}"); }
    }

    private void LoadSynapses()
    {
        try
        {
            if (!File.Exists(_synapsesPath)) return;
            var records = JsonSerializer.Deserialize<List<SynapseRecord>>(File.ReadAllText(_synapsesPath));
            if (records == null) return;
            foreach (var r in records)
            {
                var a = _adjacency.GetOrAdd(r.From, _ => new ConcurrentDictionary<string, double>());
                var b = _adjacency.GetOrAdd(r.To, _ => new ConcurrentDictionary<string, double>());
                a[r.To] = r.Weight;
                b[r.From] = r.Weight;
            }
            _log.Info($"[Connectome] sinapsi apprese ricaricate: {records.Count}");
        }
        catch (Exception ex) { _log.Warn($"[Connectome] caricamento sinapsi fallito: {ex.Message}"); }
    }

    // Istantanea del grafo per una vista a grafo reale (topologia navigabile, non un pannello estetico).
    public (List<ConnectomeNode> Nodes, List<(string From, string To, double Weight)> Edges) GetGraphSnapshot()
    {
        var edges = new List<(string, string, double)>();
        var seen = new HashSet<string>();
        foreach (var kv in _adjacency)
            foreach (var n in kv.Value)
            {
                var key = string.CompareOrdinal(kv.Key, n.Key) < 0 ? $"{kv.Key}|{n.Key}" : $"{n.Key}|{kv.Key}";
                if (!seen.Add(key)) continue;
                edges.Add((kv.Key, n.Key, n.Value));
            }
        return (_nodes.Values.ToList(), edges);
    }
}
