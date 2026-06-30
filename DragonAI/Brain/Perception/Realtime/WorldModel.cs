namespace DragonAI.Brain.Perception.Realtime;
// Un evento percepito a schermo nel tempo (comparsa, scomparsa, variazione).
public sealed class WorldEvent
{
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string Kind { get; set; } = "";      // appeared | disappeared | count_up | count_down | fast_motion
    public string Label { get; set; } = "";
    public int Count { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public override string ToString() => $"{At:HH:mm:ss.fff} {Kind} {Label} (x{Count}) @({X:F0},{Y:F0})";
}

// ════════════════════════════════════════════════════════════════════════════
//  WORLD MODEL — il modello VIVO di ciò che Dragon percepisce, mantenuto nel tempo.
//  Non è la singola detection: è lo "stato del mondo" che evolve fotogramma dopo
//  fotogramma (cosa c'è, quanti, dove, cosa è appena cambiato). È il ponte tra il
//  riflesso (vista reattiva veloce) e il cervello (che può interrogarlo per
//  ragionare su una scena dinamica). Cuore dell'architettura a doppio processo.
// ════════════════════════════════════════════════════════════════════════════
public sealed class WorldModel
{
    private readonly object _gate = new();
    private readonly Dictionary<string, int> _counts = new();
    private readonly List<WorldEvent> _events = new();
    private IReadOnlyList<TrackedObject> _objects = Array.Empty<TrackedObject>();
    private DateTime _lastUpdate = DateTime.MinValue;

    public int MaxEvents { get; set; } = 300;
    public double FastMotionThreshold { get; set; } = 400; // px/s

    // Consapevolezza di movimento "grezza" (OpenCV), aggiornata anche fra due rilevazioni
    // RF-DETR: il cervello sa che "qualcosa si muove" prima ancora di sapere cosa sia.
    public double RawMotionRatio { get; private set; }
    public double OpticalFlowMagnitude { get; private set; }
    public bool RawMotionActive { get; private set; }

    public DateTime LastUpdate { get { lock (_gate) return _lastUpdate; } }
    public int ObjectCount { get { lock (_gate) return _objects.Count(o => o.Confirmed); } }

    // Aggiornato ad ogni fotogramma dal motore reattivo con i segnali grezzi di OpenCV,
    // indipendentemente da quando gira l'ultima rilevazione RF-DETR (motion gating).
    public void UpdateRawMotion(MotionReport? motion, OpticalFlowReport? flow)
    {
        lock (_gate)
        {
            if (motion != null) { RawMotionRatio = motion.MotionRatio; RawMotionActive = motion.HasMotion; }
            if (flow != null) OpticalFlowMagnitude = flow.AverageMagnitude;
        }
    }

    // Aggiornato ad ogni fotogramma dal motore reattivo.
    public void Update(IReadOnlyList<TrackedObject> objects)
    {
        lock (_gate)
        {
            _objects = objects.ToList();
            _lastUpdate = DateTime.UtcNow;

            // ricalcola i conteggi per etichetta e genera eventi di variazione
            var newCounts = objects.Where(o => o.Confirmed)
                                   .GroupBy(o => o.Label.ToLowerInvariant())
                                   .ToDictionary(g => g.Key, g => g.Count());

            foreach (var kv in newCounts)
            {
                int prev = _counts.GetValueOrDefault(kv.Key, 0);
                if (prev == 0 && kv.Value > 0)
                    Emit("appeared", kv.Key, kv.Value, objects);
                else if (kv.Value > prev)
                    Emit("count_up", kv.Key, kv.Value, objects);
                else if (kv.Value < prev)
                    Emit("count_down", kv.Key, kv.Value, objects);
            }
            foreach (var key in _counts.Keys.ToList())
                if (!newCounts.ContainsKey(key))
                    Emit("disappeared", key, 0, objects);

            // movimenti rapidi
            foreach (var o in objects.Where(o => o.Confirmed && o.Speed > FastMotionThreshold))
                _events.Add(new WorldEvent { Kind = "fast_motion", Label = o.Label, Count = 1, X = o.CenterX, Y = o.CenterY });

            _counts.Clear();
            foreach (var kv in newCounts) _counts[kv.Key] = kv.Value;

            if (_events.Count > MaxEvents) _events.RemoveRange(0, _events.Count - MaxEvents);
        }
    }

    private void Emit(string kind, string label, int count, IReadOnlyList<TrackedObject> objs)
    {
        var o = objs.FirstOrDefault(x => x.Label.ToLowerInvariant() == label);
        _events.Add(new WorldEvent { Kind = kind, Label = label, Count = count, X = o?.CenterX ?? 0, Y = o?.CenterY ?? 0 });
    }

    // ── Interrogazioni per il cervello ──
    public int Count(string label)
    {
        lock (_gate) return _objects.Count(o => o.Confirmed && o.Label.Contains(label, StringComparison.OrdinalIgnoreCase));
    }

    public bool IsPresent(string label) => Count(label) > 0;

    public TrackedObject? Nearest(string label, double x, double y)
    {
        lock (_gate)
            return _objects.Where(o => o.Confirmed && o.Label.Contains(label, StringComparison.OrdinalIgnoreCase))
                           .OrderBy(o => o.DistanceTo(x, y)).FirstOrDefault();
    }

    public IReadOnlyList<WorldEvent> RecentEvents(int n = 20)
    {
        lock (_gate) return _events.AsEnumerable().Reverse().Take(n).ToList();
    }

    public IReadOnlyList<TrackedObject> Snapshot()
    {
        lock (_gate) return _objects.Where(o => o.Confirmed).ToList();
    }

    // Descrizione testuale della scena, pronta da dare al cervello come contesto.
    public string Describe()
    {
        lock (_gate)
        {
            var conf = _objects.Where(o => o.Confirmed).ToList();
            if (conf.Count == 0) return "Scena vuota (nessun oggetto riconosciuto).";
            var byLabel = conf.GroupBy(o => o.Label).Select(g => $"{g.Count()}x {g.Key}");
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Scena: {string.Join(", ", byLabel)}.");
            var ev = _events.AsEnumerable().Reverse().Take(5).ToList();
            if (ev.Count > 0) sb.AppendLine("Eventi recenti: " + string.Join("; ", ev.Select(e => $"{e.Kind} {e.Label}")));
            if (RawMotionActive) sb.AppendLine($"Movimento grezzo (OpenCV): {RawMotionRatio:P1} dello schermo cambiato, flusso ottico {OpticalFlowMagnitude:F1}px/frame.");
            return sb.ToString();
        }
    }

    public void Reset() { lock (_gate) { _counts.Clear(); _events.Clear(); _objects = Array.Empty<TrackedObject>(); } }
}
