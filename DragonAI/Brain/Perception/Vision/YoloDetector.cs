using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
#if RFDETR
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using System.Reflection;
#endif

namespace DragonAI.Brain.Perception.Vision;
// ════════════════════════════════════════════════════════════════════════════
//  GLI OCCHI DI DRAGON = RF-DETR (Roboflow Detection Transformer, backbone DINOv2).
//  Gira DENTRO l'app via ONNX Runtime, zero Python, vede pixel-per-pixel frame
//  dopo frame in tempo reale. Il CERVELLO (Ollama locale) ragiona; questi occhi
//  gli dicono COSA c'e' a schermo e DOVE (box + classe + posizione al pixel).
//
//  ── LICENZE (conta, e' un'app offline) ──────────────────────────────────────
//   • Nano…Large  (detection)      -> Apache 2.0  = libero, anche commerciale.
//   • Seg Nano…Seg-2XL (segment.)  -> Apache 2.0  = libero. <-- il 2XL "gratis" e' QUI.
//   • XL / 2XL    (detection)      -> PML 1.0 (pacchetto rfdetr[plus]) = NON libero.
//  Quindi per la potenza del 2XL restando 100% liberi: esporta il checkpoint
//  RF-DETR-Seg-2XL (output dets+labels+masks; qui uso dets+labels, le masks le
//  ignoro). Questo motore gestisce TUTTE le varianti senza cambiare codice.
//
//  ── COME ACCENDERLO ─────────────────────────────────────────────────────────
//   1) csproj: <DefineConstants>RFDETR</DefineConstants>  (gia' presente)
//   2) esporta il modello (risoluzione divisibile per 14, default 560):
//          from rfdetr import RFDETRSeg2XLarge   # 2XL ma Apache (libero)
//          m = RFDETRSeg2XLarge(pretrain_weights="checkpoint.pth"); m.export()
//      -> inference_model.onnx
//   3) Settings: YoloModelPath = percorso di inference_model.onnx
//                RfDetrInputSize = risoluzione di export (es. 560)
//   4) (consigliato) etichette: un file di testo accanto al .onnx
//      ("<modello>.labels.txt" oppure "labels.txt"/"classes.txt"), UNA classe per
//      riga, indice = numero di riga. Se manca uso i nomi COCO; se nemmeno quelli
//      combaciano uso "class_N". Per un modello tuo (UI: button, textbox, icon…)
//      il file etichette e' cio' che rende gli occhi davvero utili al cervello.
//
//  ── GPU (per il VERO tempo reale, soprattutto su XL/2XL) ─────────────────────
//   La CPU regge i modelli piccoli; per i grandi serve GPU. Basta cambiare UNA
//   riga nel csproj (il codice qui sotto accende la GPU da solo, via riflessione,
//   e se non c'e' degrada pulito su CPU, niente crash):
//     • QUALSIASI GPU (NVIDIA/AMD/Intel, DirectX 12):
//         Microsoft.ML.OnnxRuntime  ->  Microsoft.ML.OnnxRuntime.DirectML
//     • SOLO NVIDIA (CUDA/TensorRT, il piu' veloce):
//         Microsoft.ML.OnnxRuntime  ->  Microsoft.ML.OnnxRuntime.Gpu
//   Con YoloUseGpu=true provo CUDA, poi DirectML, infine CPU.
//
//  NB: la classe si chiama ancora YoloDetector per NON toccare la struttura del
//  progetto; il MOTORE e' RF-DETR. Pre-processing: resize quadrato + /255 +
//  ImageNet mean/std, layout NCHW, ordine RGB. Output DETR: 'dets' [1,N,4]
//  (cxcywh normalizzato) + 'labels' [1,N,C] (logit -> sigmoid). Niente NMS:
//  decodifica top-K sui punteggi, un box pulito per oggetto.
// ════════════════════════════════════════════════════════════════════════════
public class YoloDetector : IDisposable
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    public bool Available { get; private set; }
    public string Backend { get; private set; } = "cpu";   // cpu | directml | cuda

#if RFDETR
    private InferenceSession? _session;
    private string _inputName = "input";
    private int _inW = 560, _inH = 560;
    private string[] _labels = Array.Empty<string>();
    private float[]? _inputBuffer;          // tensore NCHW riusato a ogni frame (no GC storm)
    private Bitmap? _rez;                    // bitmap di resize riusata
    private readonly object _runLock = new();
    private static readonly float[] _mean = { 0.485f, 0.456f, 0.406f };
    private static readonly float[] _std  = { 0.229f, 0.224f, 0.225f };
#endif

    public YoloDetector(DragonConfig cfg, LoggingService log)
    {
        _cfg = cfg; _log = log;
        Init();
    }

    private void Init()
    {
#if RFDETR
        try
        {
            if (!_cfg.EnableYolo || string.IsNullOrWhiteSpace(_cfg.YoloModelPath) || !File.Exists(_cfg.YoloModelPath))
            {
                Available = false;
                _log.Info("[RF-DETR] occhi disattivati o modello .onnx non trovato.");
                return;
            }

            var opt = new SessionOptions { GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL };
            Backend = TryEnableGpu(opt);

            _session = new InferenceSession(_cfg.YoloModelPath, opt);
            _inputName = _session.InputMetadata.Keys.First();

            var dims = _session.InputMetadata[_inputName].Dimensions;
            int reqH = (dims.Length >= 4 && dims[2] > 0) ? dims[2] : _cfg.RfDetrInputSize;
            int reqW = (dims.Length >= 4 && dims[3] > 0) ? dims[3] : _cfg.RfDetrInputSize;
            _inH = RoundTo14(reqH);
            _inW = RoundTo14(reqW);

            _inputBuffer = new float[3 * _inH * _inW];
            _rez = new Bitmap(_inW, _inH, PixelFormat.Format24bppRgb);

            LoadLabels();
            WarnIfClassMismatch();

            Available = true;
            _log.Info($"[RF-DETR] occhi pronti · {Path.GetFileName(_cfg.YoloModelPath)} · input {_inW}x{_inH} · backend {Backend} · etichette {_labels.Length}");
        }
        catch (Exception ex)
        {
            Available = false;
            _log.Warn($"[RF-DETR] init fallita: {ex.Message}");
        }
#else
        Available = false;
#endif
    }

#if RFDETR
    // Arrotonda al multiplo di 14 piu' vicino (richiesto dal backbone DINOv2 di RF-DETR).
    private static int RoundTo14(int v)
    {
        if (v < 14) v = 560;
        int r = (int)Math.Round(v / 14.0) * 14;
        return Math.Max(14, r);
    }

    // Accende la GPU senza dipendere a compile-time dal pacchetto: se e' installato
    // ...DirectML o ...Gpu il metodo esiste e lo invoco; col pacchetto CPU non
    // esiste e resto su CPU. Provo prima CUDA (piu' veloce su NVIDIA), poi DirectML.
    private string TryEnableGpu(SessionOptions opt)
    {
        if (!_cfg.YoloUseGpu) return "cpu";

        // CUDA / TensorRT (pacchetto Microsoft.ML.OnnxRuntime.Gpu)
        try
        {
            var m = typeof(SessionOptions).GetMethod("AppendExecutionProvider_CUDA", new[] { typeof(int) });
            if (m != null) { m.Invoke(opt, new object[] { 0 }); return "cuda"; }
        }
        catch (Exception ex) { _log.Warn($"[RF-DETR] CUDA non attivabile: {ex.InnerException?.Message ?? ex.Message}"); }

        // DirectML (pacchetto Microsoft.ML.OnnxRuntime.DirectML) — qualsiasi GPU DX12
        try
        {
            var m = typeof(SessionOptions).GetMethod("AppendExecutionProvider_DML", new[] { typeof(int) });
            if (m != null)
            {
                opt.EnableMemoryPattern = false;
                opt.ExecutionMode = ExecutionMode.ORT_SEQUENTIAL;
                m.Invoke(opt, new object[] { 0 });
                return "directml";
            }
        }
        catch (Exception ex) { _log.Warn($"[RF-DETR] DirectML non attivabile: {ex.InnerException?.Message ?? ex.Message}"); }

        return "cpu";
    }

    // Etichette: file accanto al modello -> COCO-80 -> class_N.
    private void LoadLabels()
    {
        try
        {
            var candidates = new List<string>();
            if (!string.IsNullOrWhiteSpace(_cfg.RfDetrLabelsPath)) candidates.Add(_cfg.RfDetrLabelsPath);
            var dir = Path.GetDirectoryName(Path.GetFullPath(_cfg.YoloModelPath)) ?? ".";
            var stem = Path.GetFileNameWithoutExtension(_cfg.YoloModelPath);
            candidates.Add(Path.Combine(dir, stem + ".labels.txt"));
            candidates.Add(Path.Combine(dir, "labels.txt"));
            candidates.Add(Path.Combine(dir, "classes.txt"));
            foreach (var c in candidates)
            {
                if (File.Exists(c))
                {
                    _labels = File.ReadAllLines(c).Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();
                    if (_labels.Length > 0) { _log.Info($"[RF-DETR] etichette da {Path.GetFileName(c)} ({_labels.Length})"); return; }
                }
            }
        }
        catch (Exception ex) { _log.Warn($"[RF-DETR] lettura etichette fallita: {ex.Message}"); }
        _labels = CocoNames;
        _log.Info("[RF-DETR] etichette: COCO-80 di default (per un modello tuo metti labels.txt accanto al .onnx).");
    }

    // Avvisa UNA volta se il n. di classi del modello non combacia con le etichette.
    private void WarnIfClassMismatch()
    {
        try
        {
            if (_session == null) return;
            foreach (var kv in _session.OutputMetadata)
            {
                var d = kv.Value.Dimensions;
                if (d.Length == 3 && d[2] > 4)
                {
                    if (d[2] > 0 && d[2] != _labels.Length)
                        _log.Warn($"[RF-DETR] il modello ha {d[2]} classi ma le etichette sono {_labels.Length}: metti un labels.txt corretto accanto al .onnx, altrimenti alcuni nomi resteranno 'class_N'.");
                    break;
                }
            }
        }
        catch { }
    }

    private string LabelFor(int idx) => (idx >= 0 && idx < _labels.Length) ? _labels[idx] : $"class_{idx}";
#endif

    // Rileva gli oggetti da uno screenshot PNG/JPEG (compatibilita').
    public List<FastElement> Detect(byte[] imageBytes)
    {
#if RFDETR
        if (!Available || imageBytes.Length == 0) return new();
        try { using var ms = new MemoryStream(imageBytes); using var bmp = new Bitmap(ms); return Detect(bmp); }
        catch (Exception ex) { _log.Warn($"[RF-DETR] detect(bytes): {ex.Message}"); return new(); }
#else
        return new();
#endif
    }

    // Rileva gli oggetti direttamente da una Bitmap (percorso veloce: niente PNG round-trip).
    public List<FastElement> Detect(Bitmap src)
    {
        var list = new List<FastElement>();
#if RFDETR
        if (!Available || _session == null || _inputBuffer == null || _rez == null) return list;
        var session = _session;
        var inputBuffer = _inputBuffer;
        var rez = _rez;
        lock (_runLock)
        {
            try
            {
                int ow = src.Width, oh = src.Height;
                if (ow < 2 || oh < 2) return list;

                // 1) PRE-PROCESSING: resize quadrato (come l'export RF-DETR) + ImageNet, NCHW, RGB.
                using (var g = Graphics.FromImage(rez))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(src, 0, 0, _inW, _inH);
                }
                int plane = _inH * _inW;
                var bits = rez.LockBits(new Rectangle(0, 0, _inW, _inH), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                try
                {
                    unsafe
                    {
                        byte* p0 = (byte*)bits.Scan0; int stride = bits.Stride;
                        var buf = inputBuffer;
                        for (int y = 0; y < _inH; y++)
                        {
                            byte* row = p0 + y * stride; int o = y * _inW;
                            for (int x = 0; x < _inW; x++)
                            {
                                // System.Drawing 24bppRgb e' BGR in memoria -> riordino in RGB.
                                byte b = row[x * 3 + 0], gg = row[x * 3 + 1], r = row[x * 3 + 2];
                                buf[o + x]             = (r  / 255f - _mean[0]) / _std[0];
                                buf[plane + o + x]     = (gg / 255f - _mean[1]) / _std[1];
                                buf[2 * plane + o + x] = (b  / 255f - _mean[2]) / _std[2];
                            }
                        }
                    }
                }
                finally { rez.UnlockBits(bits); }

                // 2) INFERENZA (buffer riusato, nessuna copia in ingresso).
                var input = new DenseTensor<float>(inputBuffer.AsMemory(), new[] { 1, 3, _inH, _inW });
                using var results = session.Run(new[] { NamedOnnxValue.CreateFromTensor(_inputName, input) });
                var outs = results.ToList();
                if (outs.Count == 0) return list;

                // 3) Individua boxes (rank 3, ultima dim = 4) e labels (rank 3, ultima dim > 4)
                //    in base alla FORMA (robusto su qualsiasi export); fallback per nome.
                NamedOnnxValue? boxesV = null, labelsV = null;
                foreach (var o in outs)
                {
                    var d = o.AsTensor<float>().Dimensions;
                    if (d.Length == 3 && d[2] == 4 && boxesV == null) boxesV = o;
                    else if (d.Length == 3 && d[2] > 4 && labelsV == null) labelsV = o;
                }
                boxesV  ??= outs.FirstOrDefault(o => o.Name.ToLowerInvariant().Contains("det") || o.Name.ToLowerInvariant().Contains("box")) ?? outs[0];
                labelsV ??= outs.FirstOrDefault(o => o.Name.ToLowerInvariant().Contains("label") || o.Name.ToLowerInvariant().Contains("logit") || o.Name.ToLowerInvariant().Contains("score")) ?? outs[outs.Count - 1];

                var bt = boxesV.AsTensor<float>();
                var lt = labelsV.AsTensor<float>();
                var boxes  = (bt as DenseTensor<float>) ?? bt.ToDenseTensor();
                var logits = (lt as DenseTensor<float>) ?? lt.ToDenseTensor();
                var bs = boxes.Buffer.Span;
                var ls = logits.Buffer.Span;

                int n = boxes.Dimensions.Length >= 2 ? boxes.Dimensions[1] : 0;
                int c = logits.Dimensions.Length >= 3 ? logits.Dimensions[2] : 1;
                if (n <= 0 || c <= 0) return list;
                float thr = (float)_cfg.YoloConfidence;
                int topK = _cfg.RfDetrTopK <= 0 ? 300 : _cfg.RfDetrTopK;

                // 4) DECODIFICA DETR: sigmoid sui logit, raccolgo (punteggio, query, classe)
                //    sopra soglia, ordino, e tengo UN box per oggetto (la classe migliore).
                var scored = new List<(float score, int q, int cls)>(256);
                for (int i = 0; i < n; i++)
                {
                    int baseI = i * c;
                    for (int k = 0; k < c; k++)
                    {
                        float logit = ls[baseI + k];
                        float s = 1f / (1f + (float)Math.Exp(-logit));
                        if (s >= thr) scored.Add((s, i, k));
                    }
                }
                if (scored.Count == 0) return list;
                scored.Sort((a, b2) => b2.score.CompareTo(a.score));

                var usedQuery = new HashSet<int>();
                int taken = 0;
                foreach (var (score, q, cls) in scored)
                {
                    if (taken >= topK) break;
                    if (!usedQuery.Add(q)) continue;          // un solo box per query/oggetto (il migliore)
                    int bo = q * 4;
                    float cx = bs[bo + 0], cy = bs[bo + 1], bw = bs[bo + 2], bh = bs[bo + 3];
                    if (bw < 0) bw = 0;
                    if (bh < 0) bh = 0;
                    int X = (int)((cx - bw / 2f) * ow);
                    int Y = (int)((cy - bh / 2f) * oh);
                    int W = (int)(bw * ow);
                    int H = (int)(bh * oh);
                    if (W < 2 || H < 2) continue;
                    if (X < 0) X = 0;
                    if (Y < 0) Y = 0;
                    var name = LabelFor(cls);
                    list.Add(new FastElement
                    {
                        Name = name,
                        Type = $"rfdetr:{name}",
                        X = X, Y = Y, W = W, H = H,
                        Enabled = true,
                        Source = "rfdetr"
                    });
                    taken++;
                }
            }
            catch (Exception ex) { _log.Warn($"[RF-DETR] detect: {ex.Message}"); }
        }
#endif
        return list;
    }

    public void Dispose()
    {
#if RFDETR
        lock (_runLock)
        {
            _session?.Dispose();
            _rez?.Dispose();
            _session = null;
            _rez = null;
        }
#endif
    }

#if RFDETR
    // COCO-80 (ordine standard). Default amichevole per i modelli pre-addestrati su COCO.
    private static readonly string[] CocoNames =
    {
        "person","bicycle","car","motorcycle","airplane","bus","train","truck","boat","traffic light",
        "fire hydrant","stop sign","parking meter","bench","bird","cat","dog","horse","sheep","cow",
        "elephant","bear","zebra","giraffe","backpack","umbrella","handbag","tie","suitcase","frisbee",
        "skis","snowboard","sports ball","kite","baseball bat","baseball glove","skateboard","surfboard","tennis racket","bottle",
        "wine glass","cup","fork","knife","spoon","bowl","banana","apple","sandwich","orange",
        "broccoli","carrot","hot dog","pizza","donut","cake","chair","couch","potted plant","bed",
        "dining table","toilet","tv","laptop","mouse","remote","keyboard","cell phone","microwave","oven",
        "toaster","sink","refrigerator","book","clock","vase","scissors","teddy bear","hair drier","toothbrush"
    };
#endif
}
