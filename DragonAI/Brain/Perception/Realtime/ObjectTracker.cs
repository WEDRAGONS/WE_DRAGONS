
namespace DragonAI.Brain.Perception.Realtime;
// ════════════════════════════════════════════════════════════════════════════
//  TRACKER MULTI-OGGETTO: prende le detection grezze di YOLO ad ogni fotogramma
//  e le trasforma in entità con IDENTITÀ STABILE nel tempo (assegnazione greedy
//  per IoU + distanza). Gestisce nascita, conferma, perdita e morte degli oggetti.
//  È il cuore che rende la vista "continua" invece di una sequenza di scatti slegati.
// ════════════════════════════════════════════════════════════════════════════
public sealed class ObjectTracker
{
    private readonly List<TrackedObject> _objects = new();
    private int _nextId = 1;

    // Parametri di associazione
    public double MinIoU { get; set; } = 0.30;        // sovrapposizione minima per "stesso oggetto"
    public double MaxMatchDistance { get; set; } = 120; // distanza massima (px) in assenza di IoU
    public int MaxFramesMissing { get; set; } = 8;     // dopo quanti fotogrammi persi l'oggetto muore

    public IReadOnlyList<TrackedObject> Objects => _objects;
    public IEnumerable<TrackedObject> Confirmed => _objects.Where(o => o.Confirmed && !o.Stale);

    // Aggiorna il tracker con le detection di un nuovo fotogramma.
    public IReadOnlyList<TrackedObject> Update(IReadOnlyList<FastElement> detections)
    {
        var unmatchedDet = new List<FastElement>(detections);
        var matched = new HashSet<int>();

        // 1) prova ad associare ogni oggetto esistente alla detection migliore
        foreach (var obj in _objects.OrderByDescending(o => o.Confirmed))
        {
            FastElement? best = null;
            double bestScore = double.MinValue;
            foreach (var d in unmatchedDet)
            {
                if (!LabelsCompatible(obj.Label, d.Name)) continue;
                double iou = obj.IoU(d.X, d.Y, d.W, d.H);
                double dist = obj.DistanceTo(d.X + d.W / 2, d.Y + d.H / 2);
                // punteggio: IoU alto è ottimo; in alternativa vicinanza
                double score = iou >= MinIoU ? 1.0 + iou : (dist <= MaxMatchDistance ? 0.5 - dist / (MaxMatchDistance * 2) : double.MinValue);
                if (score > bestScore) { bestScore = score; best = d; }
            }
            if (best != null && bestScore > double.MinValue)
            {
                obj.Update(best.Name, ConfFromType(best), best.X, best.Y, best.W, best.H);
                unmatchedDet.Remove(best);
                matched.Add(obj.Id);
            }
        }

        // 2) gli oggetti non associati in questo frame: marcati come "mancanti"
        foreach (var obj in _objects)
            if (!matched.Contains(obj.Id)) obj.MarkMissing();

        // 3) detection rimaste senza padrone: nuovi oggetti
        foreach (var d in unmatchedDet)
        {
            var t = new TrackedObject(_nextId++);
            t.Update(d.Name, ConfFromType(d), d.X, d.Y, d.W, d.H);
            _objects.Add(t);
        }

        // 4) rimuovi gli oggetti morti
        _objects.RemoveAll(o => o.FramesMissing > MaxFramesMissing);
        return _objects;
    }

    public TrackedObject? Nearest(string label, double px, double py)
        => Confirmed.Where(o => LabelsCompatible(o.Label, label))
                    .OrderBy(o => o.DistanceTo(px, py))
                    .FirstOrDefault();

    public TrackedObject? ById(int id) => _objects.FirstOrDefault(o => o.Id == id);

    public IEnumerable<TrackedObject> OfLabel(string label)
        => Confirmed.Where(o => LabelsCompatible(o.Label, label));

    public void Reset() { _objects.Clear(); _nextId = 1; }

    private static double ConfFromType(FastElement e) => e.Source == "yolo" ? 0.9 : 0.7;

    private static bool LabelsCompatible(string a, string b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return true;
        a = a.ToLowerInvariant(); b = b.ToLowerInvariant();
        return a == b || a.Contains(b) || b.Contains(a);
    }
}
