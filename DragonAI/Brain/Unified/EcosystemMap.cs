namespace DragonAI.Brain.Unified;

// ═══════════════════════════════════════════════════════════════════════════
//  MAPPA DELL'ECOSISTEMA — la rappresentazione che il Cervello ha del corpo.
//
//  Il Cervello Cognitivo Unificato mantiene qui, in tempo reale, una
//  rappresentazione completa e costantemente aggiornata dell'intero ecosistema
//  DragonAI: ogni modulo, agente, servizio, pipeline, memoria, sistema di
//  visione, rete neurale, motore di ragionamento, automazione, interfaccia e
//  risorsa hardware è registrato come componente, con una SONDA che ne legge
//  lo stato reale ad ogni battito di supervisione.
//
//  Non è un pannello estetico: è ciò su cui il Cervello ragiona quando
//  individua anomalie, prevede criticità e decide come ottimizzare il sistema.
// ═══════════════════════════════════════════════════════════════════════════

public enum ComponentKind
{
    Nucleo,         // Brain/ radice (BrainOS, workspace, bus, router, motori AI)
    Memoria,        // Nexo: memoria persistente, connettoma, apprendimento
    Conoscenza,     // Obsidian: vault, grafo, memoria semantica
    Esecuzione,     // Antigravity: agenti, shell, codice, browser, automazione
    Ragionamento,   // Executive: pianificazione, decisione, attenzione di lavoro
    Percezione,     // Perception: visione, intent, mondo percepito
    Neurale,        // Neural: corteccia sinaptica
    Limbico,        // Limbic: personalità, etica
    Metacognizione, // Metacognition: auto-monitoraggio, verifica
    Omeostasi,      // Autonomic: salute, backup, recovery
    Servizio,       // Services/Core: infrastruttura trasversale
    Interfaccia,    // UI
    Hardware,       // risorse fisiche (CPU, RAM, disco, processo)
    Altro
}

public enum ComponentHealth { Sconosciuto, Attivo, Degradato, Guasto, Spento }

// Un componente del corpo, come lo vede il Cervello.
public class EcosystemComponent
{
    public string Id { get; set; } = "";
    public ComponentKind Kind { get; set; }
    public ComponentHealth Health { get; set; } = ComponentHealth.Sconosciuto;
    public Func<object?>? StatusProbe { get; set; }   // sonda: legge lo stato reale, null = solo presenza
    public object? LastStatus { get; set; }
    public DateTime RegisteredAt { get; set; } = DateTime.Now;
    public DateTime LastHeartbeat { get; set; }
    public int ConsecutiveFailures { get; set; }
    public long SignalsObserved { get; set; }         // segnali del bus attribuiti a questo componente
    public string? LastError { get; set; }
}

// Anomalia individuata dal Cervello durante la supervisione.
public class EcosystemAnomaly
{
    public string ComponentId { get; set; } = "";
    public string Description { get; set; } = "";
    public double Severity { get; set; }              // 0..1
    public DateTime DetectedAt { get; set; } = DateTime.Now;
    public override string ToString() => $"[{Severity:F2}] {ComponentId}: {Description}";
}

// Istantanea completa dell'ecosistema in un dato istante.
public class EcosystemSnapshot
{
    public int TotalComponents { get; set; }
    public int Active { get; set; }
    public int Degraded { get; set; }
    public int Failed { get; set; }
    public Dictionary<ComponentKind, int> ByKind { get; set; } = new();
    public List<EcosystemAnomaly> Anomalies { get; set; } = new();
    public DateTime TakenAt { get; set; } = DateTime.Now;
}

public class EcosystemMap
{
    private readonly ConcurrentDictionary<string, EcosystemComponent> _components = new(StringComparer.OrdinalIgnoreCase);

    public int Count => _components.Count;
    public IReadOnlyList<EcosystemComponent> Components => _components.Values.ToList();

    // Collega un componente al Cervello. Idempotente: ri-registrare aggiorna la sonda.
    public EcosystemComponent Register(string id, ComponentKind kind, Func<object?>? statusProbe = null)
    {
        var c = _components.AddOrUpdate(id,
            _ => new EcosystemComponent { Id = id, Kind = kind, StatusProbe = statusProbe, Health = ComponentHealth.Attivo, LastHeartbeat = DateTime.Now },
            (_, existing) => { existing.Kind = kind; existing.StatusProbe = statusProbe ?? existing.StatusProbe; return existing; });
        return c;
    }

    public EcosystemComponent? Get(string id) => _components.GetValueOrDefault(id);

    // Attribuisce un segnale del sistema nervoso a un componente (traffico osservato).
    public void RecordSignal(string componentId)
    {
        if (_components.TryGetValue(componentId, out var c))
        {
            c.SignalsObserved++;
            c.LastHeartbeat = DateTime.Now;
            if (c.Health is ComponentHealth.Sconosciuto or ComponentHealth.Spento) c.Health = ComponentHealth.Attivo;
        }
    }

    // Battito cardiaco: interroga la sonda di ogni componente e ne aggiorna lo stato.
    // Ritorna i componenti che hanno fallito la lettura in questo battito.
    public List<EcosystemComponent> HeartbeatAll()
    {
        var failures = new List<EcosystemComponent>();
        foreach (var c in _components.Values)
        {
            if (c.StatusProbe == null)
            {
                // nessuna sonda: la sola presenza registrata vale come vita
                if (c.Health == ComponentHealth.Sconosciuto) c.Health = ComponentHealth.Attivo;
                continue;
            }
            try
            {
                c.LastStatus = c.StatusProbe();
                c.LastHeartbeat = DateTime.Now;
                c.ConsecutiveFailures = 0;
                c.LastError = null;
                if (c.Health != ComponentHealth.Attivo) c.Health = ComponentHealth.Attivo;
            }
            catch (Exception ex)
            {
                c.ConsecutiveFailures++;
                c.LastError = ex.Message;
                c.Health = c.ConsecutiveFailures >= 3 ? ComponentHealth.Guasto : ComponentHealth.Degradato;
                failures.Add(c);
            }
        }
        return failures;
    }

    public EcosystemSnapshot Snapshot()
    {
        var all = _components.Values.ToList();
        var snap = new EcosystemSnapshot
        {
            TotalComponents = all.Count,
            Active = all.Count(c => c.Health == ComponentHealth.Attivo),
            Degraded = all.Count(c => c.Health == ComponentHealth.Degradato),
            Failed = all.Count(c => c.Health == ComponentHealth.Guasto),
            ByKind = all.GroupBy(c => c.Kind).ToDictionary(g => g.Key, g => g.Count())
        };
        foreach (var c in all.Where(c => c.Health is ComponentHealth.Degradato or ComponentHealth.Guasto))
            snap.Anomalies.Add(new EcosystemAnomaly
            {
                ComponentId = c.Id,
                Description = c.LastError ?? "sonda di stato non risponde",
                Severity = c.Health == ComponentHealth.Guasto ? 0.9 : 0.5
            });
        return snap;
    }

    // Rappresentazione testuale compatta: entra nel contesto cognitivo del Cervello.
    public string Describe(int maxLines = 18)
    {
        var snap = Snapshot();
        var sb = new StringBuilder();
        sb.AppendLine($"Ecosistema: {snap.TotalComponents} componenti collegati al Cervello " +
                      $"({snap.Active} attivi, {snap.Degraded} degradati, {snap.Failed} guasti).");
        foreach (var kv in snap.ByKind.OrderByDescending(k => k.Value))
            sb.AppendLine($"- {kv.Key}: {kv.Value}");
        foreach (var a in snap.Anomalies.OrderByDescending(a => a.Severity).Take(Math.Max(0, maxLines - snap.ByKind.Count - 1)))
            sb.AppendLine($"! Anomalia {a}");
        return sb.ToString().TrimEnd();
    }
}
