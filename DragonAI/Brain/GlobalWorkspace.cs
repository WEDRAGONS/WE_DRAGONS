namespace DragonAI.Brain;

// ═══════════════════════════════════════════════════════════════════════════
//  GLOBAL WORKSPACE — il "lampo di coscienza" del cervello di Dragon.
//
//  Implementazione semplificata della Global Workspace Theory (Bernard Baars):
//  la teoria neuroscientifica più accreditata su come emerge l'attenzione
//  cosciente nel cervello umano. Molti processi specializzati e inconsci
//  (percezione, memoria, emozione, pianificazione...) lavorano in parallelo e
//  competono; il contenuto più saliente in un dato istante viene "trasmesso"
//  a tutto il sistema — diventa per un attimo il fuoco dell'attenzione
//  condivisa — e proprio quella trasmissione globale è ciò che permette a
//  regioni altrimenti isolate (Antigravity, Obsidian, Nexo, Executive,
//  Perception, Limbic, Metacognition) di coordinarsi senza che nessuna
//  abbia una visione diretta delle altre.
//
//  Qui: ogni regione può "proporre" un contenuto con una salienza (urgenza,
//  novità, confidenza, valenza emotiva); ad ogni ciclo il workspace sceglie
//  il vincitore e lo trasmette a tutti gli ascoltatori tramite il NeuralBus.
// ═══════════════════════════════════════════════════════════════════════════
public class GlobalWorkspace
{
    private readonly NeuralBus _bus;
    private readonly LoggingService _log;
    private readonly List<WorkspaceProposal> _candidates = new();
    private readonly List<WorkspaceBroadcast> _spotlightHistory = new();
    private readonly object _lock = new();
    private const double BroadcastThreshold = 0.35;

    public GlobalWorkspace(NeuralBus bus, LoggingService log)
    {
        _bus = bus; _log = log;
    }

    public WorkspaceBroadcast? CurrentFocus { get; private set; }
    public IReadOnlyList<WorkspaceBroadcast> RecentFocusHistory { get { lock (_lock) return _spotlightHistory.TakeLast(20).ToList(); } }

    // Una regione del cervello propone un contenuto per l'attenzione globale. La salienza
    // combina urgenza, novità e confidenza/intensità emotiva: più alta, più probabile che
    // "vinca" il ciclo di competizione e diventi il fuoco condiviso dell'attenzione.
    public void Propose(string region, string content, double urgency, double novelty, double confidence, object? payload = null)
    {
        var salience = Math.Clamp(urgency * 0.45 + novelty * 0.3 + confidence * 0.25, 0, 1);
        lock (_lock)
            _candidates.Add(new WorkspaceProposal { Region = region, Content = content, Salience = salience, Payload = payload, ProposedAt = DateTime.Now });
    }

    // Esegue un ciclo di competizione: il candidato più saliente, se sopra soglia, viene
    // trasmesso globalmente (broadcast) a tutte le regioni in ascolto sul NeuralBus.
    // Ritorna il vincitore, se c'è stato un broadcast in questo ciclo.
    public WorkspaceBroadcast? Tick()
    {
        List<WorkspaceProposal> snapshot;
        lock (_lock) { snapshot = _candidates.ToList(); _candidates.Clear(); }
        if (snapshot.Count == 0) return null;

        var winner = snapshot.OrderByDescending(c => c.Salience).First();
        if (winner.Salience < BroadcastThreshold)
        {
            _log.Debug($"[GlobalWorkspace] Nessun candidato sopra soglia (max {winner.Salience:F2})");
            return null;
        }

        var broadcast = new WorkspaceBroadcast
        {
            Region = winner.Region,
            Content = winner.Content,
            Salience = winner.Salience,
            Payload = winner.Payload,
            At = DateTime.Now,
            CompetingCandidates = snapshot.Count
        };

        lock (_lock)
        {
            CurrentFocus = broadcast;
            _spotlightHistory.Add(broadcast);
            if (_spotlightHistory.Count > 500) _spotlightHistory.RemoveAt(0);
        }

        _bus.Fire(AppEventType.UserInteraction, broadcast); // riusa il canale generico esistente per la diffusione
        _log.Info($"[GlobalWorkspace] Fuoco dell'attenzione → [{winner.Region}] {Truncate(winner.Content, 90)} (salienza {winner.Salience:F2}, {snapshot.Count} candidati)");
        return broadcast;
    }

    // Scorciatoia per le regioni che vogliono proporre e far girare subito un ciclo
    // (utile per eventi puntuali, a differenza del battito periodico del nucleo).
    public WorkspaceBroadcast? ProposeAndTick(string region, string content, double urgency, double novelty, double confidence, object? payload = null)
    {
        Propose(region, content, urgency, novelty, confidence, payload);
        return Tick();
    }

    private static string Truncate(string s, int n) => string.IsNullOrEmpty(s) || s.Length <= n ? s : s[..n] + "…";
}

public class WorkspaceProposal
{
    public string Region { get; set; } = "";
    public string Content { get; set; } = "";
    public double Salience { get; set; }
    public object? Payload { get; set; }
    public DateTime ProposedAt { get; set; }
}

public class WorkspaceBroadcast
{
    public string Region { get; set; } = "";
    public string Content { get; set; } = "";
    public double Salience { get; set; }
    public object? Payload { get; set; }
    public DateTime At { get; set; }
    public int CompetingCandidates { get; set; }
}
