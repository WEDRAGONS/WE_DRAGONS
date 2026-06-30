using System.Drawing;
using System.Drawing.Imaging;
#if OPENCV
using OpenCvSharp;
using OpenCvSharp.Extensions;
#endif

namespace DragonAI.Brain.Perception.Vision;

// ════════════════════════════════════════════════════════════════════════════
//  OPENCV CAPTURE ENGINE — gli occhi "grezzi" di Dragon, davanti a RF-DETR.
//
//  Divisione del lavoro fra i due motori di vista:
//   • OpenCV (qui)  = cattura, preprocessing, e percezione di BASSO livello a
//     bassissimo costo: c'è movimento? dove? quanto? quale direzione? — tutto
//     calcolabile ad ogni singolo fotogramma (anche 60+ fps) senza mai invocare
//     una rete neurale.
//   • RF-DETR (YoloDetector) = riconoscimento di ALTO livello — COSA sono gli
//     oggetti, con quale classe e confidenza — costoso, va invocato solo
//     quando serve davvero.
//
//  Il punto chiave dell'integrazione: OpenCV decide QUANDO vale la pena
//  chiamare RF-DETR (motion gating). Su una scena statica (nessun pixel che
//  cambia in modo significativo) RF-DETR resta inerte e il loop reattivo
//  riusa l'ultimo risultato — pochi millisecondi invece di un'inferenza
//  completa — finché qualcosa si muove o passano N fotogrammi (refresh di
//  sicurezza). Questo è ciò che rende il riflesso di Dragon davvero in tempo
//  reale e non solo "tecnicamente in tempo reale".
//
//  Algoritmi OpenCV usati:
//   • BackgroundSubtractorMOG2  — sottrazione di sfondo adattiva: isola i pixel
//     che sono cambiati rispetto al modello di sfondo appreso nel tempo.
//   • Optical flow denso (Farneback) — campo di velocità pixel-per-pixel fra
//     due fotogrammi consecutivi: dà direzione e intensità del movimento anche
//     fra due rilevazioni RF-DETR, senza nessuna rete neurale.
//   • CLAHE (Contrast Limited Adaptive Histogram Equalization) + spazio Lab —
//     migliora il contrasto locale prima di passare il frame a RF-DETR: più
//     leggibile per la rete, soprattutto su testo/UI a basso contrasto.
// ════════════════════════════════════════════════════════════════════════════
public sealed class OpenCvCaptureEngine : IDisposable
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    public bool Available { get; private set; }

#if OPENCV
    private BackgroundSubtractorMOG2? _bgSubtractor;
    private Mat? _prevFlowGray;
    private CLAHE? _clahe;
    private readonly object _lock = new();
    private int _framesSinceForce;
#endif

    public OpenCvCaptureEngine(DragonConfig cfg, LoggingService log)
    {
        _cfg = cfg; _log = log;
        Init();
    }

    private void Init()
    {
#if OPENCV
        try
        {
            if (!_cfg.EnableOpenCvVision) { Available = false; return; }
            _bgSubtractor = BackgroundSubtractorMOG2.Create(history: 300, varThreshold: 16, detectShadows: false);
            _clahe = Cv2.CreateCLAHE(clipLimit: 2.0, tileGridSize: new Size(8, 8));
            Available = true;
            _log.Info("[OpenCV] occhi grezzi pronti (motion gating + optical flow + CLAHE).");
        }
        catch (Exception ex)
        {
            Available = false;
            _log.Warn($"[OpenCV] init fallita (libreria nativa mancante?): {ex.Message}");
        }
#else
        Available = false;
#endif
    }

    // Cattura lo schermo come Bitmap (la primitiva di cattura resta Win32/GDI: OpenCV
    // non offre un grabber nativo del desktop multipiattaforma) per l'elaborazione successiva.
    public static Bitmap CaptureScreenBitmap()
    {
        var b = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        var bmp = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.CopyFromScreen(b.X, b.Y, 0, 0, bmp.Size);
        return bmp;
    }

#if OPENCV
    // Bitmap32bppArgb -> Mat BGR a 3 canali (gli algoritmi sotto lavorano tutti in BGR).
    private static Mat ToBgr(Bitmap frame)
    {
        using var bgra = BitmapConverter.ToMat(frame);
        var bgr = new Mat();
        Cv2.CvtColor(bgra, bgr, ColorConversionCodes.BGRA2BGR);
        return bgr;
    }

    // Analizza un fotogramma e decide se vale la pena invocare RF-DETR.
    // Combina sottrazione di sfondo (movimento) e un refresh forzato periodico.
    public MotionReport AnalyzeFrame(Bitmap frame)
    {
        if (!Available || _bgSubtractor == null) return MotionReport.ForceDetect("opencv non disponibile");

        lock (_lock)
        {
            try
            {
                using var bgr = ToBgr(frame);
                using var fgMask = new Mat();
                _bgSubtractor.Apply(bgr, fgMask, learningRate: 0.01);

                int changed = Cv2.CountNonZero(fgMask);
                double total = fgMask.Rows * (double)fgMask.Cols;
                double ratio = total > 0 ? changed / total : 0;

                Rect motionRect = default;
                if (changed > 0)
                {
                    Cv2.FindContours(fgMask, out Point[][] contours, out _, RetrievalModes.External, ContourApproximationModes.ApproxSimple);
                    if (contours.Length > 0)
                    {
                        var biggest = contours.OrderByDescending(Cv2.ContourArea).First();
                        motionRect = Cv2.BoundingRect(biggest);
                    }
                }

                _framesSinceForce++;
                bool forced = _framesSinceForce >= Math.Max(1, _cfg.OpenCvForceDetectEveryNFrames);
                bool moved = ratio >= _cfg.OpenCvMotionThreshold;
                bool shouldDetect = !_cfg.OpenCvSkipStaticFrames || moved || forced;
                if (shouldDetect) _framesSinceForce = 0;

                return new MotionReport
                {
                    MotionRatio = ratio,
                    HasMotion = moved,
                    ShouldRunDetection = shouldDetect,
                    Region = motionRect.Width > 0
                        ? new Rectangle(motionRect.X, motionRect.Y, motionRect.Width, motionRect.Height)
                        : Rectangle.Empty,
                    Reason = forced ? "refresh periodico" : (moved ? "movimento rilevato" : "scena statica")
                };
            }
            catch (Exception ex)
            {
                _log.Warn($"[OpenCV] AnalyzeFrame fallita: {ex.Message}");
                return MotionReport.ForceDetect($"errore: {ex.Message}");
            }
        }
    }

    // Flusso ottico denso (Farneback) fra il fotogramma precedente e quello corrente:
    // dà un vettore di movimento medio anche quando RF-DETR non gira in questo frame.
    public OpticalFlowReport ComputeOpticalFlow(Bitmap frame)
    {
        if (!Available) return OpticalFlowReport.Empty;
        lock (_lock)
        {
            try
            {
                using var bgr = ToBgr(frame);
                using var gray = new Mat();
                Cv2.CvtColor(bgr, gray, ColorConversionCodes.BGR2GRAY);
                // riduce la risoluzione per il calcolo del flusso: non serve pixel-perfect, serve veloce.
                using var small = new Mat();
                Cv2.Resize(gray, small, new Size(Math.Max(1, gray.Cols / 4), Math.Max(1, gray.Rows / 4)));

                if (_prevFlowGray == null || _prevFlowGray.Size() != small.Size())
                {
                    _prevFlowGray?.Dispose();
                    _prevFlowGray = small.Clone();
                    return OpticalFlowReport.Empty;
                }

                using var flow = new Mat();
                Cv2.CalcOpticalFlowFarneback(_prevFlowGray, small, flow,
                    pyrScale: 0.5, levels: 2, winsize: 13, iterations: 2, polyN: 5, polySigma: 1.1, flags: OpticalFlowFlags.None);

                var channels = Cv2.Split(flow);
                using var fx = channels[0];
                using var fy = channels[1];
                double avgX = Cv2.Mean(fx).Val0;
                double avgY = Cv2.Mean(fy).Val0;
                using var mag = new Mat();
                using var ang = new Mat();
                Cv2.CartToPolar(fx, fy, mag, ang);
                double avgMag = Cv2.Mean(mag).Val0 * 4; // riscala alla risoluzione originale (avevamo ridotto di 4x)

                _prevFlowGray.Dispose();
                _prevFlowGray = small.Clone();

                return new OpticalFlowReport
                {
                    AverageMagnitude = avgMag,
                    AverageDirectionX = avgX,
                    AverageDirectionY = avgY,
                    Significant = avgMag >= _cfg.OpenCvOpticalFlowMinMagnitude
                };
            }
            catch (Exception ex)
            {
                _log.Warn($"[OpenCV] ComputeOpticalFlow fallita: {ex.Message}");
                return OpticalFlowReport.Empty;
            }
        }
    }

    // Migliora contrasto e leggibilità prima di passare il frame a RF-DETR: aiuta
    // soprattutto su schermate con testo piccolo o basso contrasto (tema scuro su scuro).
    public Bitmap Enhance(Bitmap frame)
    {
        if (!Available || _clahe == null || !_cfg.OpenCvEnhanceContrast) return frame;
        lock (_lock)
        {
            Mat? lab = null, lEq = null, merged = null, result = null;
            try
            {
                using var bgr = ToBgr(frame);
                lab = new Mat();
                Cv2.CvtColor(bgr, lab, ColorConversionCodes.BGR2Lab);
                var planes = Cv2.Split(lab);
                using var l = planes[0]; using var a = planes[1]; using var bch = planes[2];
                lEq = new Mat();
                _clahe.Apply(l, lEq);
                merged = new Mat();
                Cv2.Merge(new[] { lEq, a, bch }, merged);
                result = new Mat();
                Cv2.CvtColor(merged, result, ColorConversionCodes.Lab2BGR);
                return BitmapConverter.ToBitmap(result);
            }
            catch (Exception ex)
            {
                _log.Warn($"[OpenCV] Enhance fallita, uso il frame originale: {ex.Message}");
                return frame;
            }
            finally { lab?.Dispose(); lEq?.Dispose(); merged?.Dispose(); result?.Dispose(); }
        }
    }
#else
    public MotionReport AnalyzeFrame(Bitmap frame) => MotionReport.ForceDetect("opencv non compilato (DefineConstants OPENCV mancante)");
    public OpticalFlowReport ComputeOpticalFlow(Bitmap frame) => OpticalFlowReport.Empty;
    public Bitmap Enhance(Bitmap frame) => frame;
#endif

    public void Dispose()
    {
#if OPENCV
        lock (_lock)
        {
            _bgSubtractor?.Dispose();
            _prevFlowGray?.Dispose();
            _clahe?.Dispose();
        }
#endif
    }
}

// Esito dell'analisi di movimento di un fotogramma: dice al motore reattivo se
// conviene invocare RF-DETR oppure riusare l'ultimo risultato di detection.
public sealed class MotionReport
{
    public double MotionRatio { get; set; }
    public bool HasMotion { get; set; }
    public bool ShouldRunDetection { get; set; } = true;
    public Rectangle Region { get; set; }
    public string Reason { get; set; } = "";

    public static MotionReport ForceDetect(string reason) => new() { ShouldRunDetection = true, HasMotion = true, Reason = reason };
}

// Esito del flusso ottico denso fra due fotogrammi consecutivi.
public sealed class OpticalFlowReport
{
    public double AverageMagnitude { get; set; }
    public double AverageDirectionX { get; set; }
    public double AverageDirectionY { get; set; }
    public bool Significant { get; set; }
    public static OpticalFlowReport Empty => new();
}
