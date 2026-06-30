namespace DragonAI.Brain;

// ═══════════════════════════════════════════════════════════════════════════
//  NEURAL BUS — il sistema di segnali fra le regioni del cervello.
//
//  Si appoggia all'EventBusService (il "sistema nervoso periferico" di basso
//  livello, già esistente) ma aggiunge ciò che lo rende davvero cerebrale:
//  ogni canale (tipo di evento) ha una "forza sinaptica" che si rinforza ad
//  ogni utilizzo e decade nel tempo se inutilizzato — esattamente come la
//  plasticità sinaptica hebbiana ("neuroni che si attivano insieme si
//  collegano insieme"). I canali più rinforzati sono quelli che il cervello
//  ha imparato a considerare più rilevanti, e pesano di più quando il
//  GlobalWorkspace decide cosa merita attenzione cosciente.
// ═══════════════════════════════════════════════════════════════════════════
public class NeuralBus
{
    private readonly EventBusService _bus;
    private readonly LoggingService _log;
    private readonly Dictionary<AppEventType, double> _synapticStrength = new();
    private readonly Dictionary<AppEventType, DateTime> _lastFired = new();
    private readonly object _lock = new();
    private const double ReinforceStep = 0.15;
    private const double BaselineStrength = 0.3;

    public NeuralBus(EventBusService bus, LoggingService log)
    {
        _bus = bus; _log = log;
    }

    public void Subscribe(AppEventType type, Action<object?> handler) => _bus.Subscribe(type, handler);
    public void Unsubscribe(AppEventType type, Action<object?> handler) => _bus.Unsubscribe(type, handler);

    // Pubblica un segnale rinforzandone la sinapsi (più viene usato un canale, più "pesa").
    public void Fire(AppEventType type, object? data = null)
    {
        lock (_lock)
        {
            var decayed = DecayedStrength(type);
            _synapticStrength[type] = Math.Min(1.0, decayed + ReinforceStep);
            _lastFired[type] = DateTime.Now;
        }
        _bus.Publish(type, data);
    }

    // Forza sinaptica corrente del canale (0..1), con decadimento applicato in lettura:
    // più tempo è passato dall'ultimo utilizzo, più il canale è "silenzioso".
    public double GetStrength(AppEventType type)
    {
        lock (_lock) return DecayedStrength(type);
    }

    private double DecayedStrength(AppEventType type)
    {
        if (!_synapticStrength.TryGetValue(type, out var s)) return BaselineStrength;
        if (!_lastFired.TryGetValue(type, out var last)) return s;
        var hours = Math.Max(0, (DateTime.Now - last).TotalHours);
        var decay = Math.Exp(-hours / 48.0); // dimezzamento approssimativo ogni ~33h di silenzio
        return Math.Max(BaselineStrength, s * decay);
    }

    public Dictionary<AppEventType, double> SnapshotStrengths()
    {
        lock (_lock) return _synapticStrength.Keys.ToDictionary(k => k, GetStrength);
    }
}
