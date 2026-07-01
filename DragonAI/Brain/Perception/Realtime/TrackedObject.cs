using System.Drawing;

namespace DragonAI.Brain.Perception.Realtime;
// ════════════════════════════════════════════════════════════════════════════
//  Un oggetto SEGUITO nel tempo dalla vista YOLO: non è una singola detection,
//  è un'entità con identità stabile, storia di posizioni, velocità e predizione.
//  È ciò che permette all'agente di "inseguire" un bersaglio in movimento a 30 fps.
// ════════════════════════════════════════════════════════════════════════════
public sealed class TrackedObject
{
    public int Id { get; init; }
    public string Label { get; set; } = "";
    public double Confidence { get; set; }

    // Box corrente (coordinate schermo)
    public double X { get; set; }
    public double Y { get; set; }
    public double W { get; set; }
    public double H { get; set; }

    public double CenterX => X + W / 2;
    public double CenterY => Y + H / 2;
    public double Area => W * H;

    // Velocità stimata (pixel/secondo) dai fotogrammi precedenti
    public double VelocityX { get; private set; }
    public double VelocityY { get; private set; }
    public double Speed => Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);

    // Stato di tracking
    public int FramesSeen { get; private set; }
    public int FramesMissing { get; private set; }
    public DateTime FirstSeen { get; } = DateTime.UtcNow;
    public DateTime LastSeen { get; private set; } = DateTime.UtcNow;
    public bool Confirmed => FramesSeen >= 3;       // visto abbastanza da essere affidabile
    public bool Stale => FramesMissing > 0;

    private readonly Queue<(double x, double y, DateTime t)> _history = new();
    private const int MaxHistory = 12;

    public TrackedObject(int id) { Id = id; }

    // Aggiorna l'oggetto con una nuova detection (stesso oggetto, nuovo fotogramma).
    public void Update(string label, double conf, double x, double y, double w, double h)
    {
        var now = DateTime.UtcNow;
        Label = label; Confidence = conf;

        // smoothing leggero della posizione per ridurre il jitter di YOLO
        const double a = 0.6;
        if (FramesSeen > 0)
        {
            x = a * x + (1 - a) * X;
            y = a * y + (1 - a) * Y;
            w = a * w + (1 - a) * W;
            h = a * h + (1 - a) * H;
        }

        double prevCx = CenterX, prevCy = CenterY;
        X = x; Y = y; W = w; H = h;

        _history.Enqueue((CenterX, CenterY, now));
        while (_history.Count > MaxHistory) _history.Dequeue();
        RecomputeVelocity();

        FramesSeen++;
        FramesMissing = 0;
        LastSeen = now;
    }

    // Chiamato quando in questo fotogramma l'oggetto NON è stato rilevato.
    public void MarkMissing() => FramesMissing++;

    // Posizione prevista fra 'seconds' secondi, utile per "anticipare" un bersaglio mobile.
    public (double x, double y) Predict(double seconds)
        => (CenterX + VelocityX * seconds, CenterY + VelocityY * seconds);

    private void RecomputeVelocity()
    {
        if (_history.Count < 2) { VelocityX = VelocityY = 0; return; }
        var pts = _history.ToArray();
        var first = pts[0];
        var last = pts[^1];
        double dt = (last.t - first.t).TotalSeconds;
        if (dt <= 0.0001) { VelocityX = VelocityY = 0; return; }
        VelocityX = (last.x - first.x) / dt;
        VelocityY = (last.y - first.y) / dt;
    }

    public double DistanceTo(double px, double py)
        => Math.Sqrt(Math.Pow(CenterX - px, 2) + Math.Pow(CenterY - py, 2));

    public double IoU(double x, double y, double w, double h)
    {
        double xa = Math.Max(X, x), ya = Math.Max(Y, y);
        double xb = Math.Min(X + W, x + w), yb = Math.Min(Y + H, y + h);
        double inter = Math.Max(0, xb - xa) * Math.Max(0, yb - ya);
        double uni = Area + w * h - inter;
        return uni <= 0 ? 0 : inter / uni;
    }

    public override string ToString()
        => $"#{Id} {Label} ({Confidence:P0}) @({CenterX:F0},{CenterY:F0}) v=({VelocityX:F0},{VelocityY:F0}) seen={FramesSeen}";
}
