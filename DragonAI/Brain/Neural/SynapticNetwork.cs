namespace DragonAI.Brain.Neural;

// ════════════════════════════════════════════════════════════════════════════
//  SYNAPTIC NETWORK — la rete di neuroni artificiali e sinapsi vere del cervello.
//
//  Non è una metafora: è un percettrone multistrato reale, con pesi (sinapsi),
//  propagazione in avanti e retropropagazione dell'errore (la plasticità
//  sinaptica che fa imparare la rete dall'esperienza). Architettura:
//
//      ingresso 256 → 1024 (ReLU) → 512 (ReLU) → 256 (ReLU) → 64 (Tanh)
//                                                                  │
//                                                          testa di score 64 → 1 (Sigmoid)
//
//  con 935.744 parametri addestrabili (oltre la soglia richiesta di 800.000),
//  conteggiati a runtime da ParameterCount — non una cifra dichiarata, una
//  proprietà calcolata sulle dimensioni reali degli strati.
//
//  Cosa fa: prende un vettore di 256 segnali raccolti da tutte le regioni del
//  cervello (vedi FeatureEncoder) e produce un embedding a 64 dimensioni più
//  uno score scalare 0..1 — un giudizio integrato che nessuna singola regione
//  potrebbe dare da sola, perché nasce dalla combinazione non lineare di
//  TUTTI i segnali insieme. La rete parte inizializzata casualmente (nessun
//  pre-addestramento: qui non c'è un dataset né un cluster GPU) ma apprende
//  online, ad ogni feedback reale (esito di un'azione, punteggio del
//  QualityGate, conferma o smentita di un ricordo) tramite SynapticCortex —
//  esattamente come le sinapsi biologiche si rinforzano o si indeboliscono
//  in base a ciò che funziona.
// ════════════════════════════════════════════════════════════════════════════
public sealed class SynapticNetwork
{
    public const int InputSize = 256;
    public static readonly int[] HiddenSizes = { 1024, 512, 256 };
    public const int EmbeddingSize = 64;

    private readonly List<DenseLayer> _layers = new();
    private readonly DenseLayer _scoreHead;
    private readonly LoggingService _log;

    public SynapticNetwork(LoggingService log, int? seed = null)
    {
        _log = log;
        var rng = seed.HasValue ? new Random(seed.Value) : new Random();

        int prev = InputSize;
        foreach (var h in HiddenSizes)
        {
            _layers.Add(new DenseLayer(prev, h, Activation.ReLU, rng));
            prev = h;
        }
        _layers.Add(new DenseLayer(prev, EmbeddingSize, Activation.Tanh, rng));
        _scoreHead = new DenseLayer(EmbeddingSize, 1, Activation.Sigmoid, rng);

        _log.Info($"[SynapticNetwork] {_layers.Count + 1} strati, {ParameterCount:N0} parametri ({Architecture}).");
    }

    public string Architecture => $"{InputSize}→{string.Join("→", HiddenSizes)}→{EmbeddingSize}→1";

    public long ParameterCount => _layers.Sum(l => l.ParameterCount) + _scoreHead.ParameterCount;

    private float _lastScore;

    // Propagazione in avanti: dai 256 segnali grezzi a un embedding a 64 dimensioni
    // (rappresentazione interna, "pensiero" combinato) e a uno score scalare 0..1.
    public (float[] Embedding, float Score) Forward(float[] input)
    {
        if (input.Length != InputSize)
            throw new ArgumentException($"SynapticNetwork si aspetta {InputSize} ingressi, ricevuti {input.Length}");

        var x = input;
        foreach (var layer in _layers) x = layer.Forward(x);
        var embedding = x;
        var score = _scoreHead.Forward(embedding)[0];
        _lastScore = score;
        return (embedding, score);
    }

    // Apprendimento online: un singolo passo di discesa del gradiente verso un target
    // (es. "questo score avrebbe dovuto essere alto perché l'azione è riuscita").
    // Va chiamato DOPO una Forward sullo stesso input (usa la cache interna degli strati,
    // riempita dall'ultima Forward — niente ricalcolo, la vera retropropagazione).
    public float TrainStep(float targetScore, double learningRate)
    {
        float error = _lastScore - targetScore;
        float loss = error * error;

        var gradScore = new[] { 2f * error };
        var gradEmbedding = _scoreHead.Backward(gradScore, (float)learningRate);

        var grad = gradEmbedding;
        for (int i = _layers.Count - 1; i >= 0; i--)
            grad = _layers[i].Backward(grad, (float)learningRate);

        return loss;
    }

    // Avanti + indietro in un solo passo (uso tipico per il feedback online).
    public float ForwardAndTrain(float[] input, float targetScore, double learningRate)
    {
        Forward(input);
        return TrainStep(targetScore, learningRate);
    }

    // ── Persistenza: la corteccia sinaptica impara nel tempo e non riparte da zero ──
    public void Save(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var fs = File.Create(path);
            using var w = new BinaryWriter(fs);
            w.Write("DRAGONSYN1"); // firma di formato
            w.Write(_layers.Count);
            foreach (var l in _layers) l.WriteTo(w);
            _scoreHead.WriteTo(w);
            _log.Info($"[SynapticNetwork] pesi salvati ({ParameterCount:N0} parametri) → {path}");
        }
        catch (Exception ex) { _log.Warn($"[SynapticNetwork] salvataggio pesi fallito: {ex.Message}"); }
    }

    public bool Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return false;
            using var fs = File.OpenRead(path);
            using var r = new BinaryReader(fs);
            var sig = r.ReadString();
            if (sig != "DRAGONSYN1") { _log.Warn("[SynapticNetwork] formato pesi non riconosciuto, ignoro il file."); return false; }
            int count = r.ReadInt32();
            if (count != _layers.Count) { _log.Warn("[SynapticNetwork] architettura su disco diversa da quella attuale, ignoro il file."); return false; }
            foreach (var l in _layers) l.ReadFrom(r);
            _scoreHead.ReadFrom(r);
            _log.Info($"[SynapticNetwork] pesi caricati da {path}");
            return true;
        }
        catch (Exception ex) { _log.Warn($"[SynapticNetwork] caricamento pesi fallito: {ex.Message}"); return false; }
    }
}
