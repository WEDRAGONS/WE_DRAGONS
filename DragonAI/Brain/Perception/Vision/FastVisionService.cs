using System.Drawing;
using System.Drawing.Imaging;

namespace DragonAI.Brain.Perception.Vision;
// ════════════════════════════════════════════════════════════════════════════
//  VISTA VELOCE — gli OCCHI: OpenCV (movimento/preprocessing) + RF-DETR
//  (riconoscimento, object detection in tempo reale, 30+ fps). OpenCV cattura
//  lo schermo, decide se la scena è cambiata abbastanza da meritare una nuova
//  inferenza, e migliora il contrasto del fotogramma; RF-DETR (ONNX Runtime,
//  dentro l'app) riconosce gli oggetti solo quando serve davvero. Il modello
//  Ollama resta SOPRA come CERVELLO: ragiona su cosa fare, ma "vede" grazie a
//  questi occhi a due stadi.
// ════════════════════════════════════════════════════════════════════════════
public class FastVisionService : IDisposable
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly YoloDetector _yolo;
    private readonly OpenCvCaptureEngine? _cv;

    private readonly object _cacheLock = new();
    private List<FastElement> _lastDetections = new();
    private MotionReport? _lastMotion;
    private OpticalFlowReport? _lastFlow;

    public FastVisionService(DragonConfig cfg, LoggingService log, OpenCvCaptureEngine? cv = null)
    {
        _cfg = cfg; _log = log; _cv = cv;
        _yolo = new YoloDetector(cfg, log);
    }

    public bool Available => _yolo.Available;
    public bool MotionGatingActive => _cv?.Available == true && _cfg.OpenCvSkipStaticFrames;
    public MotionReport? LastMotion { get { lock (_cacheLock) return _lastMotion; } }
    public OpticalFlowReport? LastOpticalFlow { get { lock (_cacheLock) return _lastFlow; } }

    // Cattura veloce dello schermo come Bitmap (input diretto per la pipeline di vista).
    private static Bitmap CaptureScreenBitmap()
    {
        var b = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        var bmp = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
            g.CopyFromScreen(b.X, b.Y, 0, 0, bmp.Size);
        return bmp;
    }

    // Cattura veloce dello schermo in PNG (per chi serve un buffer immagine).
    public byte[] CaptureScreenPng()
    {
        using var bmp = CaptureScreenBitmap();
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    // Oggetti rilevati a schermo. Con OpenCV attivo: analizza il movimento prima,
    // e se la scena è statica riusa l'ultima rilevazione invece di richiamare RF-DETR
    // (motion gating — vedi OpenCvCaptureEngine). Sempre coerente, mai bloccante.
    public List<FastElement> SnapshotElements()
    {
        if (!_yolo.Available) return new();
        try
        {
            using var bmp = CaptureScreenBitmap();

            if (_cv?.Available == true)
            {
                var motion = _cv.AnalyzeFrame(bmp);
                var flow = _cfg.OpenCvOpticalFlowMinMagnitude > 0 ? _cv.ComputeOpticalFlow(bmp) : OpticalFlowReport.Empty;
                lock (_cacheLock) { _lastMotion = motion; _lastFlow = flow; }

                if (!motion.ShouldRunDetection)
                {
                    lock (_cacheLock) return _lastDetections.ToList();
                }

                var enhanced = _cv.Enhance(bmp);
                try
                {
                    var dets = _yolo.Detect(enhanced);
                    lock (_cacheLock) _lastDetections = dets;
                    return dets;
                }
                finally { if (!ReferenceEquals(enhanced, bmp)) enhanced.Dispose(); }
            }

            var plain = _yolo.Detect(bmp);
            lock (_cacheLock) _lastDetections = plain;
            return plain;
        }
        catch (Exception ex) { _log.Warn($"[FastVision] snapshot: {ex.Message}"); return new(); }
    }

    // Trova le coordinate di un bersaglio per nome/etichetta (RF-DETR). Null se assente o occhi spenti.
    // Per il targeting (un clic preciso) la rilevazione gira sempre fresca: niente motion gating qui.
    public (int x, int y, string source)? FindTarget(string description)
    {
        if (!_yolo.Available || string.IsNullOrWhiteSpace(description)) return null;
        try
        {
            using var bmp = CaptureScreenBitmap();
            var frame = _cv?.Available == true ? _cv.Enhance(bmp) : bmp;
            try
            {
                var dets = _yolo.Detect(frame);
                var tokens = description.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var hit = dets.FirstOrDefault(d => tokens.Any(t => d.Name.ToLowerInvariant().Contains(t)));
                if (hit != null) return (hit.CenterX, hit.CenterY, "rfdetr");
            }
            finally { if (!ReferenceEquals(frame, bmp)) frame.Dispose(); }
        }
        catch (Exception ex) { _log.Warn($"[FastVision] findtarget: {ex.Message}"); }
        return null;
    }

    public void Dispose() { _yolo.Dispose(); _cv?.Dispose(); }
}
