using System.Drawing;
using System.Drawing.Imaging;

namespace DragonAI.Brain.Perception.Vision;
// ════════════════════════════════════════════════════════════════════════════
//  VISTA VELOCE — gli OCCHI: RF-DETR (object detection in tempo reale, 30+ fps).
//  Cattura lo schermo e lo passa a RF-DETR (ONNX Runtime, dentro l'app). Restituisce
//  gli oggetti con posizione, pronti per click/azione. Il modello Ollama resta SOPRA
//  come CERVELLO: ragiona su cosa fare, ma "vede" grazie a questi occhi. La cattura
//  va direttamente in Bitmap verso RF-DETR (niente PNG encode/decode a ogni frame).
//  Attivazione del motore: vedi YoloDetector.
// ════════════════════════════════════════════════════════════════════════════
public class FastVisionService : IDisposable
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly YoloDetector _yolo;

    public FastVisionService(DragonConfig cfg, LoggingService log)
    {
        _cfg = cfg; _log = log;
        _yolo = new YoloDetector(cfg, log);
    }

    public bool Available => _yolo.Available;

    // Cattura veloce dello schermo come Bitmap (input diretto per RF-DETR).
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

    // Oggetti rilevati a schermo (RF-DETR), come elenco di elementi con posizione.
    public List<FastElement> SnapshotElements()
    {
        if (!_yolo.Available) return new();
        try { using var bmp = CaptureScreenBitmap(); return _yolo.Detect(bmp); }
        catch (Exception ex) { _log.Warn($"[FastVision] snapshot: {ex.Message}"); return new(); }
    }

    // Trova le coordinate di un bersaglio per nome/etichetta (RF-DETR). Null se assente o occhi spenti.
    public (int x, int y, string source)? FindTarget(string description)
    {
        if (!_yolo.Available || string.IsNullOrWhiteSpace(description)) return null;
        try
        {
            using var bmp = CaptureScreenBitmap();
            var dets = _yolo.Detect(bmp);
            var tokens = description.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var hit = dets.FirstOrDefault(d => tokens.Any(t => d.Name.ToLowerInvariant().Contains(t)));
            if (hit != null) return (hit.CenterX, hit.CenterY, "rfdetr");
        }
        catch (Exception ex) { _log.Warn($"[FastVision] findtarget: {ex.Message}"); }
        return null;
    }

    public void Dispose() => _yolo.Dispose();
}
