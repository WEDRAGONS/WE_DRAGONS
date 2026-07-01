namespace DragonAI.Brain.Unified;

// ═══════════════════════════════════════════════════════════════════════════
//  CERVELLO COGNITIVO UNIFICATO — il centro assoluto dell'ecosistema DragonAI.
//
//  Il Cervello pensa. Comprende. Apprende. Analizza. Osserva. Ragiona. Simula.
//  Pianifica. Genera strategie. Prende decisioni. Assegna le priorità.
//  Controlla direttamente ogni componente dell'intero progetto e governa
//  l'ecosistema come un'unica intelligenza.
//
//  Dragon Orchestrator NON è il centro dell'architettura: è il SISTEMA NERVOSO
//  del Cervello. Come il sistema nervoso umano trasporta informazioni fra il
//  cervello e il resto del corpo senza prendere decisioni autonome, il
//  DragonOrchestrator trasmette gli stimoli in ingresso (via afferente),
//  distribuisce ed esegue le direttive generate qui (via efferente), e
//  sincronizza in continuo lo stato di tutte le componenti.
//
//  Organi di questo Cervello (nessuno sostituito, tutti fusi sotto un solo
//  centro decisionale):
//   · DragonBrainOS      — motore cognitivo profondo (ciclo in fasi granulari)
//   · GlobalWorkspace    — attenzione cosciente (competizione/broadcast)
//   · NeuralBus          — segnali interni con plasticità hebbiana
//   · Metacognition      — il modello di sé ("cosa so, cosa non so, perché")
//   · EcosystemMap       — rappresentazione in tempo reale dell'intero corpo
//   · Supervisione       — osserva, individua anomalie, prevede criticità,
//                          ottimizza autonomamente, adatta il comportamento
// ═══════════════════════════════════════════════════════════════════════════
public class UnifiedCognitiveBrain
{
    private readonly DragonConfig _cfg;
    private readonly DragonBrainOS _cognition;          // motore cognitivo profondo
    private readonly Metacognition? _metacognition;     // auto-osservazione
    private readonly GlobalWorkspace? _workspace;       // attenzione cosciente
    private readonly NeuralBus? _neuralBus;             // segnali interni
    private readonly TelemetryService _tel;
    private readonly HealthMonitorService _health;
    private readonly DiagnosticsEngine _diagnostics;
    private readonly SelfHealingEngine _selfHealing;
    private readonly NotificationService _notify;
    private readonly LoggingService _log;

    // La rappresentazione completa e costantemente aggiornata dell'ecosistema:
    // ogni modulo, agente, servizio, memoria, visione, rete neurale, motore di
    // ragionamento, automazione, interfaccia e risorsa hardware è un nodo qui.
    public EcosystemMap Ecosystem { get; } = new();

    private DragonOrchestrator? _nervousSystem;         // collegato da AttachNervousSystem
    private Timer? _supervisionTimer;
    private int _supervisionBusy;
    private long _supervisionTicks;
    private long _directivesIssued;
    private bool _busBridged;
    private bool _awake;

    // memoria di lavoro della supervisione: tendenze e adattamenti
    private readonly List<double> _memoryTrendMb = new();
    private readonly List<double> _latencyTrendMs = new();
    private readonly HashSet<string> _knownAnomalies = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _adaptations = new();
    private readonly object _supLock = new();
    private bool _totSuspendedByBrain;   // Tree-of-Thought sospeso per latenza alta
    private bool _crossVerifyByBrain;    // CrossVerify acceso dal Cervello per qualità bassa

    public UnifiedCognitiveBrain(DragonConfig cfg, DragonBrainOS cognition, TelemetryService tel,
        HealthMonitorService health, DiagnosticsEngine diagnostics, SelfHealingEngine selfHealing,
        NotificationService notify, LoggingService log,
        Metacognition? metacognition = null, GlobalWorkspace? workspace = null, NeuralBus? neuralBus = null)
    {
        _cfg = cfg; _cognition = cognition; _tel = tel; _health = health;
        _diagnostics = diagnostics; _selfHealing = selfHealing; _notify = notify; _log = log;
        _metacognition = metacognition; _workspace = workspace; _neuralBus = neuralBus;
    }

    public bool IsAwake => _awake;
    public bool HasNervousSystem => _nervousSystem != null;

    // Il sistema nervoso si innesta sul Cervello (chiamato dal costruttore di
    // DragonOrchestrator): da questo momento il Cervello può agire sul corpo.
    public void AttachNervousSystem(DragonOrchestrator nervousSystem)
    {
        _nervousSystem = nervousSystem;
        Ecosystem.Register("DragonOrchestrator (sistema nervoso)", ComponentKind.Nucleo, () => nervousSystem.IsActive);
        _log.Info("[Cervello] Sistema nervoso innestato: vie afferenti ed efferenti operative");
    }

    // ═══════════ RISVEGLIO — l'ecosistema si accende sotto il comando del Cervello ═══════════
    public async Task AwakenAsync()
    {
        if (_nervousSystem == null)
        {
            _log.Warn("[Cervello] Risveglio impossibile: nessun sistema nervoso innestato");
            return;
        }

        // Ogni segnale del corpo affluisce al Cervello: ponte dal NeuralBus.
        if (_neuralBus != null && !_busBridged)
        {
            foreach (AppEventType t in Enum.GetValues<AppEventType>())
            {
                var type = t;
                _neuralBus.Subscribe(type, data => OnBodySignal(type, data));
            }
            _busBridged = true;
            _log.Info("[Cervello] Ponte afferente dal NeuralBus attivo: ogni segnale raggiunge il Cervello");
        }

        // I sottosistemi di background si avviano su DIRETTIVA del Cervello,
        // eseguita — come tutto — dal sistema nervoso.
        var wake = IssueDirective(DirectiveType.AvviaSistema, "risveglio dell'ecosistema", "brain-systems",
            1.0, "avvio dei sottosistemi di background (Nexo, Antigravity, vault)");
        await _nervousSystem.ExecuteDirectiveAsync(wake, null, CancellationToken.None);

        StartSupervision();
        _awake = true;
        _workspace?.ProposeAndTick("Cervello", "Risveglio: ecosistema unificato sotto controllo cognitivo", 0.9, 1.0, 1.0);
        _notify.Notify("Cervello Cognitivo Unificato",
            $"Attivo. {Ecosystem.Count} componenti collegati, supervisione ogni {Math.Max(5, _cfg.BrainSupervisionIntervalSeconds)}s.",
            NotificationType.Success);
        _log.Info($"[Cervello] Risveglio completato: {Ecosystem.Count} componenti collegati al Cervello");
    }

    public void StartCoreSystems() => _cognition.StartBrainSystems();

    // ═══════════ DECISIONE — l'unico punto in cui l'ecosistema decide ═══════════
    // Uno stimolo entra, il Cervello percepisce (intent, attenzione, corteccia
    // sinaptica), comprende (Connettoma + ragionamento + 5 IA) e PIANIFICA: genera
    // la strategia come piano ordinato di direttive con priorità assegnate da lui.
    public async Task<BrainDecision> DecideAsync(BrainStimulus stimulus)
    {
        var session = await _cognition.BeginCognitionAsync(stimulus.Content);
        var decision = new BrainDecision { Stimulus = stimulus, Session = session };
        if (session.CachedAnswer != null) return decision;   // riflesso mnemonico: già noto

        await _cognition.UnderstandAsync(session);
        decision.RequiresAction = session.RequiresAction;
        decision.NeedsVision = session.Intent.NeedsVision;

        if (session.Intent.NeedsVision)
            decision.Plan.Add(IssueDirective(DirectiveType.OsservaVista, session.Intent.GoalSummary, "",
                1.0, "la richiesta richiede la vista in tempo reale", preparatory: true));

        if (session.RequiresAction)
        {
            // Priorità di base: il giudizio integrato (euristica + corteccia sinaptica).
            var pri = Math.Clamp(session.Urgency <= 0 ? 0.5 : session.Urgency, 0.1, 1.0);
            var goal = string.IsNullOrWhiteSpace(session.Intent.GoalSummary) ? stimulus.Content : session.Intent.GoalSummary;
            var skill = session.Intent.SuggestedSkills.FirstOrDefault(k => k != "auto_task");

            if (_cfg.EnableOpenClaw && skill != null)
                decision.Plan.Add(IssueDirective(DirectiveType.EseguiSkill, goal, skill, pri,
                    $"skill esterna '{skill}' suggerita dalla percezione"));
            if (_cfg.EnableAntigravity)
                decision.Plan.Add(IssueDirective(DirectiveType.EseguiAntigravity, goal, session.Intent.AutonomyLevel, pri * 0.95,
                    "sistema esecutivo-motorio: agente singolo, squadra o swarm a scelta del core"));
            if (_cfg.EnableMultiAgent && session.Intent.EstimatedSteps > 5)
                decision.Plan.Add(IssueDirective(DirectiveType.SquadraMultiAgente, goal, "", pri * 0.9,
                    $"compito molto complesso ({session.Intent.EstimatedSteps} passi stimati): squadra fissa di agenti"));
            if (session.Intent.AutonomyLevel == "full" && _cfg.EnableFullAutonomy360)
                decision.Plan.Add(IssueDirective(DirectiveType.EseguiAutonomia360, goal, "", pri * 0.85,
                    "autonomia piena richiesta: mouse/tastiera come un vero utente"));
            if (_cfg.EnableCmdExecution)
                decision.Plan.Add(IssueDirective(DirectiveType.PienoControllo, goal, "", pri * 0.8,
                    "escalation: pieno controllo del PC (cmd → codice di bypass → PowerShell)"));
            decision.Plan.Add(IssueDirective(DirectiveType.ModificaPiattaforma, goal, session.Comprensione, 0.4,
                "ultima risorsa: proposta di modifica al proprio codice sorgente"));

            _log.Info($"[Cervello] Strategia generata: {decision.Plan.Count} direttive per '{Trunc(goal, 60)}'");
        }

        return decision;
    }

    // ═══════════ VALUTAZIONE DELL'ESITO — il feedback risale al Cervello ═══════════
    // Il sistema nervoso riporta l'esito di ogni direttiva. Il Cervello valuta e
    // decide: proseguire l'escalation (true) o fermarsi (false). Nessun effettore
    // decide da solo quando arrendersi o insistere.
    public Task<bool> EvaluateOutcomeAsync(BrainDecision decision, BrainDirective directive, DirectiveResult result)
    {
        decision.Outcomes.Add(result);
        Ecosystem.RecordSignal(result.ExecutedBy);

        if (result.Success)
        {
            if (directive.IsPreparatory)
                return Task.FromResult(true);            // preparatoria riuscita: si prosegue col piano
            _log.Info($"[Cervello] Direttiva {directive.Type} riuscita via {result.ExecutedBy} in {result.Duration.TotalMilliseconds:F0}ms");
            return Task.FromResult(false);               // obiettivo raggiunto: il piano si chiude
        }

        _log.Warn($"[Cervello] Direttiva {directive.Type} non risolutiva ({Trunc(result.Error ?? result.Output, 80)}): " +
                  "escalation alla direttiva successiva");
        _workspace?.Propose("Cervello", $"Escalation su '{Trunc(directive.Goal, 50)}': {directive.Type} fallita", 0.6, 0.5, 0.6);
        return Task.FromResult(true);
    }

    // Composizione della risposta finale e consolidamento: delegati al motore
    // cognitivo profondo, ma sempre e solo su richiesta del Cervello.
    public Task<(string Answer, double Quality)> ComposeAnswerAsync(BrainDecision decision, string esecuzione)
        => _cognition.ComposeAnswerAsync(decision.Session, esecuzione);

    public async Task ConsolidateAsync(BrainDecision decision, string risposta, string esecuzione, double qualita)
    {
        await _cognition.ConsolidateAsync(decision.Session, risposta, esecuzione, qualita);
        RecordQualityForAdaptation(qualita);
    }

    // ═══════════ ROUTINE MOTORIE DEL CERVELLO (richiamate dal sistema nervoso) ═══════════
    public Task<string> RunMultiAgentSquadAsync(string goal, string context, CancellationToken ct = default)
        => _cognition.RunMultiAgentAsync(goal, context, ct);

    public Task<string> GenerateSelfPatchAsync(string goal, string comprensione)
        => _cognition.ModificaPiattaformaAsync(goal, comprensione);

    public void ClearCognitiveCache() => _cognition.ClearCache();

    // Auto-riparazione su direttiva: diagnosi reale + tentativi di guarigione.
    public async Task<string> RunSelfRepairAsync(string payload)
    {
        if (payload.Contains("ollama", StringComparison.OrdinalIgnoreCase))
        {
            var healed = await _selfHealing.HealAsync(async () =>
            {
                var st = await _health.CheckAsync();
                if (!st.OllamaReachable) return "Errore: Ollama non raggiungibile";
                await _cognition.WarmupAsync();
                return "Ollama raggiungibile e riscaldato";
            }, "riconnessione a Ollama", 3);
            return healed;
        }
        var report = await _diagnostics.RunFullDiagnosticsAsync();
        return report.Summary + (report.IsHealthy ? "" : "\n" + string.Join("\n", report.AllIssues.Take(6)));
    }

    // ═══════════ SUPERVISIONE — il Cervello osserva il corpo in continuo ═══════════
    public void StartSupervision()
    {
        if (_supervisionTimer != null) return;
        var period = TimeSpan.FromSeconds(Math.Max(5, _cfg.BrainSupervisionIntervalSeconds));
        _supervisionTimer = new Timer(async _ => await SupervisionTickAsync(), null, TimeSpan.FromSeconds(20), period);
        _log.Info($"[Cervello] Supervisione continua attiva (battito ogni {period.TotalSeconds:F0}s)");
    }

    public void StopSupervision() { _supervisionTimer?.Dispose(); _supervisionTimer = null; }

    // Un battito di supervisione: sincronizza l'ecosistema attraverso il sistema
    // nervoso, legge i segnali vitali, individua anomalie, prevede criticità,
    // ottimizza autonomamente e adatta il comportamento della piattaforma.
    private async Task SupervisionTickAsync()
    {
        if (Interlocked.Exchange(ref _supervisionBusy, 1) == 1) return;
        try
        {
            Interlocked.Increment(ref _supervisionTicks);

            // 1) SINCRONIZZAZIONE: il battito attraversa il corpo via sistema nervoso.
            var snapshot = _nervousSystem != null
                ? await _nervousSystem.SynchronizeAsync()
                : SynchronizeLocally();

            // 2) SEGNALI VITALI: hardware e telemetria.
            double memMb = Process.GetCurrentProcess().WorkingSet64 / 1024.0 / 1024.0;
            var metrics = _tel.GetAll().Values;
            double latMs = metrics.Any() ? metrics.Average(m => m.AvgLatencyMs) : 0;
            lock (_supLock)
            {
                _memoryTrendMb.Add(memMb); if (_memoryTrendMb.Count > 60) _memoryTrendMb.RemoveAt(0);
                if (latMs > 0) { _latencyTrendMs.Add(latMs); if (_latencyTrendMs.Count > 60) _latencyTrendMs.RemoveAt(0); }
            }

            // 3) ANOMALIE: componenti guasti/degradati e provider malati.
            foreach (var a in snapshot.Anomalies)
                await OnAnomalyAsync(a);
            foreach (var sick in metrics.Where(m => !m.IsHealthy))
                await OnAnomalyAsync(new EcosystemAnomaly
                {
                    ComponentId = $"IA:{sick.Provider}",
                    Description = $"provider con {sick.FailureCount} errori su {sick.TotalCalls} chiamate",
                    Severity = 0.6
                });

            // 4) PREVISIONE DI CRITICITÀ: tendenze, non solo stato attuale.
            PredictCriticalities(memMb);

            // 5) OTTIMIZZAZIONE AUTONOMA e ADATTAMENTO del comportamento.
            if (_cfg.EnableAutonomousOptimization) await OptimizeAsync(memMb);
            if (_cfg.EnableAdaptiveBehavior) AdaptBehavior();
        }
        catch (Exception ex) { _log.Warn($"[Cervello] Battito di supervisione fallito: {ex.Message}"); }
        finally { Interlocked.Exchange(ref _supervisionBusy, 0); }
    }

    private EcosystemSnapshot SynchronizeLocally()
    {
        Ecosystem.HeartbeatAll();
        return Ecosystem.Snapshot();
    }

    private async Task OnAnomalyAsync(EcosystemAnomaly anomaly)
    {
        bool isNew;
        lock (_supLock) isNew = _knownAnomalies.Add(anomaly.ComponentId);
        if (!isNew) return;   // già nota: niente rumore, il Cervello la sta già seguendo

        _log.Warn($"[Cervello] Anomalia individuata: {anomaly}");
        _workspace?.ProposeAndTick("Supervisione", $"Anomalia: {anomaly.ComponentId} — {anomaly.Description}",
            anomaly.Severity, 0.8, 0.8, anomaly);
        _neuralBus?.Fire(AppEventType.ErrorOccurred, anomaly);

        if (anomaly.Severity >= 0.8 && _nervousSystem != null)
        {
            var repair = IssueDirective(DirectiveType.AutoRiparazione, anomaly.ComponentId,
                anomaly.ComponentId.Contains("Ollama", StringComparison.OrdinalIgnoreCase) ? "ollama" : "diagnostica",
                anomaly.Severity, $"anomalia grave su {anomaly.ComponentId}: {anomaly.Description}");
            var result = await _nervousSystem.ExecuteDirectiveAsync(repair, null, CancellationToken.None);
            _log.Info($"[Cervello] Auto-riparazione {(result.Success ? "riuscita" : "non risolutiva")}: {Trunc(result.Output, 120)}");
            if (result.Success)
                lock (_supLock) _knownAnomalies.Remove(anomaly.ComponentId);
        }
    }

    private void PredictCriticalities(double memMb)
    {
        List<double> mem;
        lock (_supLock) mem = _memoryTrendMb.ToList();
        if (mem.Count >= 10)
        {
            // pendenza media (MB per battito) sugli ultimi 10 campioni
            var last = mem.TakeLast(10).ToList();
            var slope = (last[^1] - last[0]) / 9.0;
            if (slope > 8 && memMb > 1200)
            {
                var ticksToCritical = Math.Max(1, (int)((2048 - memMb) / slope));
                RecordAdaptation($"criticità prevista: memoria in crescita ({slope:F1} MB/battito), " +
                                 $"soglia critica stimata fra ~{ticksToCritical} battiti");
                _workspace?.Propose("Supervisione", "Criticità prevista: pressione di memoria in crescita", 0.7, 0.6, 0.8);
            }
        }
    }

    private async Task OptimizeAsync(double memMb)
    {
        if (memMb > 1600 && _nervousSystem != null)
        {
            var optimize = IssueDirective(DirectiveType.Ottimizza, "pressione di memoria", "memoria",
                0.7, $"processo a {memMb:F0}MB: libero cache cognitiva e memoria gestita");
            await _nervousSystem.ExecuteDirectiveAsync(optimize, null, CancellationToken.None);
        }
    }

    // Adattamento dinamico del comportamento dell'intera piattaforma, deciso dal
    // Cervello sui dati misurati: mai a caso, sempre reversibile e tracciato.
    private void AdaptBehavior()
    {
        List<double> lat; List<double> quality;
        lock (_supLock) { lat = _latencyTrendMs.ToList(); quality = _qualityTrend.ToList(); }

        if (lat.Count >= 12)
        {
            var baseline = lat.Take(lat.Count / 2).Average();
            var recent = lat.TakeLast(6).Average();
            if (baseline > 0 && recent > baseline * 1.8 && _cfg.EnableTreeOfThought && !_totSuspendedByBrain)
            {
                _cfg.EnableTreeOfThought = false; _totSuspendedByBrain = true;
                RecordAdaptation($"latenza {recent:F0}ms ≫ baseline {baseline:F0}ms: Tree-of-Thought sospeso temporaneamente");
            }
            else if (_totSuspendedByBrain && baseline > 0 && recent < baseline * 1.2)
            {
                _cfg.EnableTreeOfThought = true; _totSuspendedByBrain = false;
                RecordAdaptation("latenza rientrata: Tree-of-Thought riattivato");
            }
        }

        if (quality.Count >= 8)
        {
            var avgQ = quality.TakeLast(8).Average();
            if (avgQ < 0.55 && !_cfg.EnableCrossVerify && !_crossVerifyByBrain)
            {
                _cfg.EnableCrossVerify = true; _crossVerifyByBrain = true;
                RecordAdaptation($"qualità media bassa ({avgQ:F2}): verifica incrociata coi 5 IA attivata");
            }
            else if (_crossVerifyByBrain && avgQ > 0.7)
            {
                _cfg.EnableCrossVerify = false; _crossVerifyByBrain = false;
                RecordAdaptation($"qualità risalita ({avgQ:F2}): verifica incrociata disattivata (costo evitato)");
            }
        }
    }

    private readonly List<double> _qualityTrend = new();
    private void RecordQualityForAdaptation(double quality)
    {
        lock (_supLock) { _qualityTrend.Add(quality); if (_qualityTrend.Count > 40) _qualityTrend.RemoveAt(0); }
    }

    private void RecordAdaptation(string what)
    {
        lock (_supLock) { _adaptations.Add($"[{DateTime.Now:HH:mm:ss}] {what}"); if (_adaptations.Count > 100) _adaptations.RemoveAt(0); }
        _log.Info($"[Cervello] Adattamento: {what}");
        _notify.Notify("Cervello — adattamento", what, NotificationType.Info);
    }

    // Ogni segnale del corpo (bus degli eventi) arriva qui: il Cervello osserva
    // tutto ciò che accade nell'ecosistema, non solo ciò che gli viene chiesto.
    private void OnBodySignal(AppEventType type, object? data)
    {
        Ecosystem.RecordSignal("NeuralBus");
        switch (type)
        {
            case AppEventType.ErrorOccurred:
                _workspace?.Propose("Corpo", $"Errore nell'ecosistema: {Trunc(data?.ToString() ?? "", 80)}", 0.7, 0.6, 0.7);
                break;
            case AppEventType.HallucinationDetected:
            case AppEventType.ConfidenceLow:
                _workspace?.Propose("Metacognizione", $"Segnale di allerta: {type}", 0.6, 0.5, 0.8);
                break;
            case AppEventType.SessionFailed:
                _workspace?.Propose("Corpo", "Una sessione è fallita", 0.5, 0.5, 0.7);
                break;
        }
    }

    private BrainDirective IssueDirective(DirectiveType type, string goal, string payload, double priority, string reason, bool preparatory = false)
    {
        Interlocked.Increment(ref _directivesIssued);
        return new BrainDirective { Type = type, Goal = goal, Payload = payload, Priority = Math.Clamp(priority, 0, 1), Reason = reason, IsPreparatory = preparatory };
    }

    // ═══════════ INTROSPEZIONE ═══════════
    public async Task<string> ExplainSelfAsync(string? about = null)
    {
        var self = _metacognition != null ? await _metacognition.ExplainAsync(about) : await _cognition.ExplainSelfAsync(about);
        List<string> adaptations;
        lock (_supLock) adaptations = _adaptations.TakeLast(5).ToList();
        var sb = new StringBuilder(self);
        sb.AppendLine();
        sb.AppendLine();
        sb.AppendLine("— Ecosistema sotto il mio controllo —");
        sb.AppendLine(Ecosystem.Describe());
        if (adaptations.Any())
        {
            sb.AppendLine("Adattamenti recenti decisi da me:");
            foreach (var a in adaptations) sb.AppendLine($"- {a}");
        }
        return sb.ToString();
    }

    public UnifiedBrainStatus GetStatus()
    {
        List<string> adaptations;
        lock (_supLock) adaptations = _adaptations.TakeLast(10).ToList();
        return new UnifiedBrainStatus
        {
            IsAwake = _awake,
            HasNervousSystem = _nervousSystem != null,
            Ecosystem = Ecosystem.Snapshot(),
            SupervisionTicks = Interlocked.Read(ref _supervisionTicks),
            DirectivesIssued = Interlocked.Read(ref _directivesIssued),
            RecentAdaptations = adaptations,
            CurrentFocus = _workspace?.CurrentFocus
        };
    }

    private static string Trunc(string s, int n) => string.IsNullOrEmpty(s) ? "" : (s.Length <= n ? s : s[..n] + "…");
}

// Stato del Cervello Cognitivo Unificato, per dashboard e introspezione.
public class UnifiedBrainStatus
{
    public bool IsAwake { get; init; }
    public bool HasNervousSystem { get; init; }
    public EcosystemSnapshot Ecosystem { get; init; } = new();
    public long SupervisionTicks { get; init; }
    public long DirectivesIssued { get; init; }
    public List<string> RecentAdaptations { get; init; } = new();
    public WorkspaceBroadcast? CurrentFocus { get; init; }
}
