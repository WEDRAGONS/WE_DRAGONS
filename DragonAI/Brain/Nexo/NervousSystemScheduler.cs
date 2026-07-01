namespace DragonAI.Brain.Nexo;

// ═══════════════════════════════════════════════════════════════════════════
//  NERVOUS SYSTEM SCHEDULER — "13 job di manutenzione in background, come un
//  sistema nervoso biologico" (Nexo Brain). Qui: un piccolo motore di job
//  ricorrenti, ognuno con il proprio intervallo, che non si bloccano a
//  vicenda e — punto chiave — un job che fallisce non porta giù gli altri
//  né il processo: viene loggato e ritentato al giro successivo
//  ("recovery-aware"), esattamente come un riflesso nervoso che continua a
//  battere anche quando un singolo segnale si perde.
// ═══════════════════════════════════════════════════════════════════════════
public class NervousSystemScheduler : IDisposable
{
    private readonly LoggingService _log;
    private readonly List<NervousJob> _jobs = new();
    private readonly object _lock = new();
    private Timer? _heartbeat;
    private volatile bool _running;

    public NervousSystemScheduler(LoggingService log) { _log = log; }

    public IReadOnlyList<NervousJobStatus> JobStatuses
    {
        get { lock (_lock) return _jobs.Select(j => j.ToStatus()).ToList(); }
    }

    // Registra un job ricorrente nominato. `interval` è il battito di quel job specifico;
    // il battito globale del sistema (Start) deve essere pari o più fine del job più frequente.
    public void Register(string name, TimeSpan interval, Func<CancellationToken, Task> work)
    {
        lock (_lock) _jobs.Add(new NervousJob { Name = name, Interval = interval, Work = work, NextRun = DateTime.Now });
        _log.Info($"[Nexo] Job nervoso registrato: {name} (ogni {interval})");
    }

    public void Start(TimeSpan? heartbeat = null)
    {
        if (_running) return;
        _running = true;
        _heartbeat = new Timer(async _ => await BeatAsync(), null, TimeSpan.Zero, heartbeat ?? TimeSpan.FromSeconds(15));
    }

    public void Stop()
    {
        _running = false;
        _heartbeat?.Dispose();
        _heartbeat = null;
    }

    private async Task BeatAsync()
    {
        List<NervousJob> due;
        lock (_lock) due = _jobs.Where(j => j.Enabled && j.NextRun <= DateTime.Now && !j.Running).ToList();

        foreach (var job in due)
        {
            job.Running = true;
            _ = Task.Run(async () =>
            {
                try
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
                    await job.Work(cts.Token);
                    job.LastSuccessAt = DateTime.Now;
                    job.LastError = null;
                    job.RunCount++;
                }
                catch (Exception ex)
                {
                    job.LastError = ex.Message;
                    job.FailureCount++;
                    _log.Warn($"[Nexo] Job nervoso '{job.Name}' fallito (recupero al prossimo battito): {ex.Message}");
                }
                finally
                {
                    job.Running = false;
                    job.NextRun = DateTime.Now.Add(job.Interval);
                }
            });
        }
        await Task.CompletedTask;
    }

    public void Dispose() => Stop();
}

internal class NervousJob
{
    public string Name { get; set; } = "";
    public TimeSpan Interval { get; set; }
    public Func<CancellationToken, Task> Work { get; set; } = _ => Task.CompletedTask;
    public bool Enabled { get; set; } = true;
    public bool Running { get; set; }
    public DateTime NextRun { get; set; }
    public DateTime? LastSuccessAt { get; set; }
    public string? LastError { get; set; }
    public int RunCount { get; set; }
    public int FailureCount { get; set; }

    public NervousJobStatus ToStatus() => new()
    {
        Name = Name,
        Interval = Interval,
        NextRun = NextRun,
        LastSuccessAt = LastSuccessAt,
        LastError = LastError,
        RunCount = RunCount,
        FailureCount = FailureCount
    };
}

public class NervousJobStatus
{
    public string Name { get; set; } = "";
    public TimeSpan Interval { get; set; }
    public DateTime NextRun { get; set; }
    public DateTime? LastSuccessAt { get; set; }
    public string? LastError { get; set; }
    public int RunCount { get; set; }
    public int FailureCount { get; set; }
}
