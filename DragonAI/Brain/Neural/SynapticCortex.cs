namespace DragonAI.Brain.Neural;

// ════════════════════════════════════════════════════════════════════════════
//  SYNAPTIC CORTEX — il punto di accesso del cervello alla rete neurale reale.
//  Incapsula la SynapticNetwork (935.744 parametri), la fa persistere fra le
//  sessioni, e offre due sole operazioni a tutto il resto del cervello:
//
//   • Evaluate(segnale) → un giudizio integrato (score 0..1 + embedding 64-d)
//     che fonde in modo NON LINEARE tutto ciò che le regioni sanno in
//     quell'istante — vista, memoria, urgenza, rischio, pressione esecutiva —
//     qualcosa che nessuna singola formula euristica potrebbe catturare.
//   • Learn(segnale, esito) → un passo di apprendimento reale (discesa del
//     gradiente) quando si scopre come è andata davvero: la rete si avvicina,
//     richiesta dopo richiesta, a prevedere meglio cosa funziona per Dragon.
//
//  Persistenza: i pesi vengono salvati su disco periodicamente e ad ogni
//  spegnimento pulito — la corteccia non dimentica ciò che ha imparato.
// ════════════════════════════════════════════════════════════════════════════
public sealed class SynapticCortex
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly SynapticNetwork _net;
    private readonly string _weightsPath;
    private long _trainSteps;
    private double _emaLoss = -1;

    public SynapticCortex(DragonConfig cfg, LoggingService log)
    {
        _cfg = cfg; _log = log;
        _net = new SynapticNetwork(log);
        _weightsPath = string.IsNullOrWhiteSpace(cfg.SynapticWeightsPath) ? PathHelper.GetSynapticWeightsPath() : cfg.SynapticWeightsPath;
        if (_cfg.EnableSynapticCortex) _net.Load(_weightsPath);
    }

    public bool Enabled => _cfg.EnableSynapticCortex;
    public long ParameterCount => _net.ParameterCount;
    public string Architecture => _net.Architecture;
    public long TrainSteps => _trainSteps;
    public double RecentLoss => _emaLoss;

    // Giudizio integrato sui segnali correnti del cervello. Se la corteccia è
    // disattivata ritorna un verdetto neutro (0.5): degrada senza mai bloccare nulla.
    public SynapticVerdict Evaluate(BrainSignal signal)
    {
        if (!Enabled) return SynapticVerdict.Neutral;
        try
        {
            var features = FeatureEncoder.Encode(signal);
            var (embedding, score) = _net.Forward(features);
            return new SynapticVerdict { Score = score, Embedding = embedding };
        }
        catch (Exception ex)
        {
            _log.Warn($"[SynapticCortex] Evaluate fallita: {ex.Message}");
            return SynapticVerdict.Neutral;
        }
    }

    // Apprendimento online da un esito reale (0 = è andata male, 1 = esito ottimo).
    // Va chiamata con lo STESSO segnale già passato a Evaluate per lo stesso evento,
    // così la rete impara davvero la relazione segnale → esito.
    public void Learn(BrainSignal signal, double outcomeQuality)
    {
        if (!Enabled) return;
        try
        {
            var features = FeatureEncoder.Encode(signal);
            var loss = _net.ForwardAndTrain(features, (float)Math.Clamp(outcomeQuality, 0, 1), _cfg.SynapticLearningRate);
            _trainSteps++;
            _emaLoss = _emaLoss < 0 ? loss : _emaLoss * 0.95 + loss * 0.05;
            if (_trainSteps % 200 == 0)
            {
                Save();
                _log.Info($"[SynapticCortex] {_trainSteps:N0} passi di apprendimento, perdita media {_emaLoss:F4}");
            }
        }
        catch (Exception ex) { _log.Warn($"[SynapticCortex] Learn fallita: {ex.Message}"); }
    }

    public void Save()
    {
        if (Enabled) _net.Save(_weightsPath);
    }
}

public sealed class SynapticVerdict
{
    public double Score { get; set; } = 0.5;
    public float[] Embedding { get; set; } = Array.Empty<float>();
    public static SynapticVerdict Neutral => new() { Score = 0.5, Embedding = new float[SynapticNetwork.EmbeddingSize] };
}
