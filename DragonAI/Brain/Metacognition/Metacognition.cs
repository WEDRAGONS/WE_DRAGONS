namespace DragonAI.Brain.Metacognition;

// Istantanea di ciò che il cervello sa di sé stesso in un dato istante — non simulata:
// ogni campo viene letto dal motore che lo misura realmente (confidenza calibrata,
// allucinazioni rilevate, esiti dell'auto-guarigione, episodi di apprendimento, stato
// della corteccia sinaptica e del Connettoma).
public sealed class SelfModel
{
    public double AverageConfidence { get; set; }
    public double HallucinationRiskRate { get; set; }
    public int NetHallucinationsDetected { get; set; }
    public double SelfHealingSuccessRate { get; set; }
    public int TotalHealingAttempts { get; set; }
    public string BestKnownStrategy { get; set; } = "";
    public int TotalLearningEpisodes { get; set; }
    public int AuditedEvents { get; set; }
    public long SynapticParameters { get; set; }
    public double SynapticRecentLoss { get; set; }
    public int ConnectomeNodes { get; set; }
    public int ConnectomeEdges { get; set; }
    public DateTime GeneratedAt { get; set; } = DateTime.Now;
}

// ════════════════════════════════════════════════════════════════════════════
//  METACOGNIZIONE — il cervello osserva se stesso, in un solo posto.
//
//  Prima di questa classe, l'auto-osservazione era distribuita: la confidenza si
//  chiedeva a ConfidenceEngine, il rischio di allucinazione a HallucinationDetector,
//  l'affidabilità dell'auto-guarigione a SelfHealingEngine, la strategia migliore a
//  MetaLearningEngine, la storia a AuditLogger — ognuno rispondeva solo per il proprio
//  angolo. Qui quegli stessi motori (nessuno rimosso, nessuno riscritto) diventano le
//  fonti di UN SOLO modello di sé, interrogabile con UNA domanda sola: "cosa so, cosa
//  non so, cosa sto facendo, e perché" — esattamente come la metacognizione funziona
//  in una mente reale: non tante voci separate, un solo giudizio su di sé che le
//  riassume tutte.
//
//  Collegata al Connettoma, la spiegazione di sé può ancorarsi a nodi specifici della
//  memoria ("mi baso su questi ricordi/fatti/note, con questa attivazione"); collegata
//  alla corteccia sinaptica, riporta anche quanto la rete neurale ha imparato finora.
// ════════════════════════════════════════════════════════════════════════════
public sealed class Metacognition
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly ConfidenceEngine _confidence;
    private readonly HallucinationDetector _hallucination;
    private readonly SelfHealingEngine _healing;
    private readonly MetaLearningEngine _metaLearning;
    private readonly AuditLogger _audit;
    private readonly SynapticCortex? _synapses;
    private readonly NexoConnectome? _connectome;

    public Metacognition(DragonConfig cfg, LoggingService log, ConfidenceEngine confidence,
        HallucinationDetector hallucination, SelfHealingEngine healing, MetaLearningEngine metaLearning,
        AuditLogger audit, SynapticCortex? synapses = null, NexoConnectome? connectome = null)
    {
        _cfg = cfg; _log = log; _confidence = confidence; _hallucination = hallucination;
        _healing = healing; _metaLearning = metaLearning; _audit = audit;
        _synapses = synapses; _connectome = connectome;
    }

    // Il modello di sé, misurato — non dichiarato — sui motori reali del cervello.
    public SelfModel GetSelfModel()
    {
        var conf = _confidence.GetStats();
        var hall = _hallucination.GetStats();
        var heal = _healing.GetStats();
        var episodes = _metaLearning.GetRecentEpisodes(200);
        var bestStrategy = episodes.Where(e => e.Success)
            .GroupBy(e => e.Strategy)
            .OrderByDescending(g => g.Average(e => e.Quality))
            .Select(g => g.Key)
            .FirstOrDefault() ?? "(nessuna strategia ancora abbastanza osservata)";

        return new SelfModel
        {
            AverageConfidence = conf.AvgScore,
            HallucinationRiskRate = hall.DetectionRate,
            NetHallucinationsDetected = hall.NetHallucinations,
            SelfHealingSuccessRate = heal.SuccessRate,
            TotalHealingAttempts = heal.TotalHealing,
            BestKnownStrategy = bestStrategy,
            TotalLearningEpisodes = _metaLearning.TotalEpisodes,
            AuditedEvents = _audit.TotalEntries,
            SynapticParameters = _synapses?.ParameterCount ?? 0,
            SynapticRecentLoss = _synapses?.RecentLoss ?? -1,
            ConnectomeNodes = _connectome?.NodeCount ?? 0,
            ConnectomeEdges = _connectome?.EdgeCount ?? 0
        };
    }

    // Risponde in linguaggio chiaro alle domande che la metacognizione reale deve poter
    // sempre affrontare: cosa so, cosa non so, cosa sto facendo, perché. Se viene passata
    // una query, l'ancora al Connettoma con i nodi specifici da cui dipende la risposta.
    public async Task<string> ExplainAsync(string? aboutQuery = null)
    {
        var model = GetSelfModel();
        var sb = new StringBuilder();

        sb.AppendLine("== Cosa so ==");
        sb.AppendLine($"Confidenza media sulle ultime valutazioni: {model.AverageConfidence:P0}. " +
            $"Strategia più efficace osservata finora: {model.BestKnownStrategy} (su {model.TotalLearningEpisodes} episodi registrati).");
        if (model.ConnectomeNodes > 0)
            sb.AppendLine($"Il Connettoma contiene {model.ConnectomeNodes} nodi e {model.ConnectomeEdges} sinapsi apprese fra memoria, fatti e note del vault.");

        sb.AppendLine("\n== Cosa non so / dove sono le lacune ==");
        sb.AppendLine($"Tasso di rischio allucinazione rilevato: {model.HallucinationRiskRate:P1} " +
            $"({model.NetHallucinationsDetected} casi netti confermati, al netto dei falsi positivi). " +
            "Quando il rischio supera la soglia configurata, la risposta viene segnalata invece di essere presentata come certa.");

        if (!string.IsNullOrWhiteSpace(aboutQuery) && _connectome != null && _cfg.EnableNexoConnectome)
        {
            try
            {
                var assoc = await _connectome.AssociateAsync(aboutQuery, 5);
                sb.AppendLine($"\n== Su \"{aboutQuery}\" mi baso su ==");
                sb.AppendLine(assoc.Explain());
            }
            catch (Exception ex) { _log.Warn($"[Metacognizione] ancoraggio al Connettoma fallito: {ex.Message}"); }
        }

        sb.AppendLine("\n== Cosa sto facendo / perché ==");
        sb.AppendLine($"Tentativi di auto-guarigione finora: {model.TotalHealingAttempts} (successo {model.SelfHealingSuccessRate:P0}). " +
            $"Eventi tracciati nel registro di audit: {model.AuditedEvents}.");
        if (model.SynapticParameters > 0)
        {
            var statoApprendimento = model.SynapticRecentLoss < 0
                ? "non ha ancora ricevuto un feedback reale da cui imparare."
                : $"sta calibrando il proprio giudizio sull'esperienza reale (perdita media recente {model.SynapticRecentLoss:F4}).";
            sb.AppendLine($"La corteccia sinaptica ({model.SynapticParameters:N0} parametri) {statoApprendimento}");
        }

        return sb.ToString();
    }

    // Verdetto rapido, usabile in linea in qualunque punto del ciclo cognitivo: conviene
    // segnalare incertezza invece di procedere come se tutto fosse certo?
    public bool ShouldFlagUncertainty(double currentConfidence)
    {
        var model = GetSelfModel();
        return currentConfidence < _cfg.ConfidenceAskThreshold || model.HallucinationRiskRate > 0.3;
    }
}
