using System.IO;
namespace DragonAI.Brain;
public class DragonBrainOS
{
    private readonly DragonConfig _cfg;
    private readonly HttpClient _ollama;
    private readonly ParallelAIEngine _parallel;
    private readonly CognitiveMemory _memory;
    private readonly OpenClawDispatcher _claw;
    private readonly ToolRegistry _tools;
    private readonly TelemetryService _tel;
    private readonly NotificationService _notify;
    private readonly LoggingService _log;
    private readonly IntentClassifier _intentClassifier;
    private readonly AgentLoop _agentLoop;
    private readonly SelfHealingEngine _selfHealing;
    private readonly FullAutonomousAgent _fullAgent;
    private readonly AutonomyEngine _autonomy;
    private readonly VisionEngine _vision;
    private readonly PersonalityEngine _personality;
    private readonly ObjectiveTracker _objectives;
    private readonly AdvancedShell _shell;
    private readonly FileEditor _file;
    private readonly PlaywrightBrowser _browser;
    private readonly UserSimulator _user;
    private readonly CodeExecutor _code;
    private readonly ConfidenceEngine _confidence;
    private readonly ContextCompressor? _compressor;
    private readonly MultiModelRouter _router;
    private readonly JsonRepairService _jsonRepair;
    private readonly MemoryReflectionEngine _reflection;
    private readonly AdvancedReasoningEngine _reasoning;

    // ── I tre pilastri del cervello + il nucleo di coordinamento (tutti opzionali:
    //    il cervello resta funzionante anche se uno di loro non è ancora attivo) ──
    private readonly AntigravityCore? _antigravity;
    private readonly ObsidianVault? _vault;
    private readonly NexoBrain? _nexo;
    private readonly GlobalWorkspace? _workspace;
    private readonly NeuralBus? _neuralBus;
    private readonly SynapticCortex? _synapses;
    private readonly NexoConnectome? _connectome;
    private readonly Metacognition? _metacognition;


    public double AvgLatencyMs => _tel.GetAll().Values.Any() ? _tel.GetAll().Values.Average(m => m.AvgLatencyMs) : 0;


    public DragonBrainOS(DragonConfig cfg, ParallelAIEngine parallel, CognitiveMemory memory,
        OpenClawDispatcher claw, ToolRegistry tools, TelemetryService tel, NotificationService notify, LoggingService log,
        IntentClassifier intentClassifier, AgentLoop agentLoop, SelfHealingEngine selfHealing,
        FullAutonomousAgent fullAgent, AutonomyEngine autonomy, VisionEngine vision,
        PersonalityEngine personality, ObjectiveTracker objectives, AdvancedShell shell,
        FileEditor file, PlaywrightBrowser browser, UserSimulator user, CodeExecutor code,
        ConfidenceEngine confidence, ContextCompressor? compressor, MultiModelRouter router,
        JsonRepairService jsonRepair, MemoryReflectionEngine reflection, AdvancedReasoningEngine reasoning,
        AntigravityCore? antigravity = null, ObsidianVault? vault = null, NexoBrain? nexo = null,
        GlobalWorkspace? workspace = null, NeuralBus? neuralBus = null, SynapticCortex? synapses = null,
        NexoConnectome? connectome = null, Metacognition? metacognition = null)
    {
        _cfg = cfg; _parallel = parallel; _memory = memory; _claw = claw; _tools = tools;
        _tel = tel; _notify = notify; _log = log;
        _intentClassifier = intentClassifier; _agentLoop = agentLoop;
        _selfHealing = selfHealing; _fullAgent = fullAgent; _autonomy = autonomy;
        _vision = vision; _personality = personality; _objectives = objectives;
        _shell = shell; _file = file; _browser = browser; _user = user; _code = code;
        _confidence = confidence; _compressor = compressor; _router = router; _jsonRepair = jsonRepair;
        _reflection = reflection; _reasoning = reasoning;
        _antigravity = antigravity; _vault = vault; _nexo = nexo; _workspace = workspace; _neuralBus = neuralBus;
        _synapses = synapses; _connectome = connectome; _metacognition = metacognition;
        _ollama = new HttpClient { BaseAddress = new Uri(cfg.OllamaUrl), Timeout = cfg.BrainTimeout };
    }

    // Risponde in linguaggio chiaro a "cosa so, cosa non so, cosa sto facendo, perché" —
    // il modello di sé unico del cervello, mai simulato: legge sempre i motori reali.
    public Task<string> ExplainSelfAsync(string? aboutQuery = null)
        => _metacognition != null ? _metacognition.ExplainAsync(aboutQuery) : Task.FromResult("Metacognizione non ancora collegata.");

    // Avvia i sottosistemi di background dei pilastri (job nervosi di Nexo, scheduler di
    // Antigravity). Va richiamato una volta all'avvio dell'app, dopo la costruzione del DI.
    public void StartBrainSystems()
    {
        _nexo?.StartNervousSystem();
        _antigravity?.StartBackgroundSystems();
        if (_synapses != null)
            _log.Info($"[BrainOS] Corteccia sinaptica attiva: {_synapses.Architecture} · {_synapses.ParameterCount:N0} parametri");
        if (_connectome != null)
            _log.Info($"[BrainOS] Connettoma attivo: {_connectome.NodeCount} nodi, {_connectome.EdgeCount} sinapsi");
        _log.Info("[BrainOS] Sottosistemi del cervello (Antigravity/Obsidian/Nexo/Sinapsi) avviati");
    }

    public BrainPillarsStatus GetPillarsStatus() => new()
    {
        Antigravity = _antigravity?.GetStatus(),
        Vault = _vault?.GetStats(),
        Nexo = _nexo?.GetStatus(),
        CurrentFocus = _workspace?.CurrentFocus,
        SynapticParameters = _synapses?.ParameterCount ?? 0,
        SynapticArchitecture = _synapses?.Architecture ?? "",
        SynapticTrainSteps = _synapses?.TrainSteps ?? 0,
        SynapticRecentLoss = _synapses?.RecentLoss ?? -1,
        ConnectomeNodes = _connectome?.NodeCount ?? 0,
        ConnectomeEdges = _connectome?.EdgeCount ?? 0
    };


    // ── Sottosistemi avanzati (init pigro: nessuna modifica al costruttore) ──
    private ActiveLearningEngine? _learningCache;
    private ActiveLearningEngine Learning => _learningCache ??=
        new ActiveLearningEngine(Path.Combine(AppContext.BaseDirectory, "dragon_data"), _log);

    private QualityGate? _gateCache;
    private QualityGate Gate => _gateCache ??=
        new QualityGate(new OutputVerifier(_log), _log) { Enabled = _cfg.EnableQualityGate };

    private YoloReactiveEngine? _reactiveCache;
    public YoloReactiveEngine Reactive => _reactiveCache ??=
        new YoloReactiveEngine(new FastVisionService(_cfg, _log, new OpenCvCaptureEngine(_cfg, _log)), new DesktopAutomation(_log), _cfg, _log);

    public void StartReactive() => Reactive.Start();
    public void StopReactive() => Reactive.Stop();
    public string LearningInsights() => Learning.GetInsights();

    private SkillMemory? _skillsCache;
    public SkillMemory Skills => _skillsCache ??=
        new SkillMemory(Path.Combine(AppContext.BaseDirectory, "dragon_data"), new DesktopAutomation(_log), _log);

    private CrossVerifier? _crossCache;
    private CrossVerifier Cross => _crossCache ??= new CrossVerifier(_parallel, _log);

    // Stato vivo della scena percepita dal motore reattivo (per ragionare su scene dinamiche).
    public WorldModel World => Reactive.World;

    // Avvia un comportamento reattivo descritto a parole ("clicca i nemici", "premi spazio sul bonus").
    public int StartReactiveBehavior(string description)
    {
        var ctrl = new ReactiveAgentController(Reactive, _log);
        int n = ctrl.ConfigureFromText(description);
        ctrl.Start();
        return n;
    }

    // ════════ Stato di supporto e sottosistemi avanzati on-demand (v2.1) ════════
    private long _totalRequests;
    private long _cacheHits;
    private double _avgLatencyMs;
    private long _agentLoopInvocations;
    private long _autonomyInvocations;
    public double CacheHitRate => _totalRequests > 0 ? (double)_cacheHits / _totalRequests : 0;
    private const int MaxCacheEntries = 256;
    private const int CacheTtlMinutes = 30;
    private readonly object _cacheLock = new();
    private readonly Dictionary<string, (string Response, DateTime At)> _responseCache = new();
    private GoalDecomposer? _decomposer;
    private GoalDecomposer Decomposer => _decomposer ??= new GoalDecomposer(_cfg, _jsonRepair, _log, _router);
    private MultiAgentOrchestrator? _multiAgent;
    private MultiAgentOrchestrator MultiAgent => _multiAgent ??= new MultiAgentOrchestrator(_cfg, _agentLoop, Decomposer, _log, _tel, _notify);
    private TreeOfThoughtEngine? _tot;
    private TreeOfThoughtEngine ToT => _tot ??= new TreeOfThoughtEngine(_cfg, _router, _jsonRepair, _log);
    private KnowledgeGraphEngine? _graph;
    private KnowledgeGraphEngine Graph => _graph ??= new KnowledgeGraphEngine(_cfg, _log);
    private readonly HashSet<string> _trackedGoals = new(StringComparer.OrdinalIgnoreCase);
    private ConnectomeAssociation? _lastAssociation; // ultimo attraversamento del Connettoma, per il rinforzo hebbiano a fine richiesta

    public async Task<string> ProcessAsync(string userMessage)
    {
        _log.Info($"[BrainOS] Process: {userMessage[..Math.Min(60, userMessage.Length)]}...");
        var intent = await _intentClassifier.ClassifyAsync(userMessage);
        var swProc = System.Diagnostics.Stopwatch.StartNew();
        var strategy = _cfg.EnableActiveLearning ? Learning.SelectStrategy(intent.Intent) : "direct";
        Interlocked.Increment(ref _totalRequests);
        var cacheKey = userMessage.Trim().ToLowerInvariant();
        bool cacheable = intent.AutonomyLevel == "none" && intent.EstimatedSteps <= 1
                         && !intent.NeedsVision
                         && (intent.SuggestedSkills.Count == 0 || intent.SuggestedSkills.All(s => s == "auto_task"));
        if (cacheable)
        {
            var hit = GetFromCache(cacheKey);
            if (hit != null) { Interlocked.Increment(ref _cacheHits); _log.Info("[BrainOS] Cache hit"); return hit; }
        }
        _log.Info($"[BrainOS] Intent: {intent.Intent} (conf: {intent.Confidence:F2}, autonomy: {intent.AutonomyLevel})");

        // Competizione per l'attenzione cosciente (Global Workspace): la richiesta entra in
        // gara con tutto ciò che le altre regioni del cervello stanno proponendo in questo istante.
        // La corteccia sinaptica (rete neurale reale, 935.744 parametri) fonde i segnali
        // disponibili in un giudizio integrato che corregge la stima puramente euristica.
        var heuristicUrgency = intent.AutonomyLevel switch { "full" => 0.9, "partial" => 0.6, _ => 0.3 };
        var novelty = cacheable ? 0.2 : 0.7;
        var brainSignal = new BrainSignal
        {
            Urgency = heuristicUrgency,
            Novelty = novelty,
            Confidence = intent.Confidence,
            EstimatedSteps = intent.EstimatedSteps,
            GoalPressure = intent.AutonomyLevel is "full" or "partial" ? 0.8 : 0.3,
            ActiveSubagents = _antigravity?.ActiveSubagents.Count ?? 0,
            ScheduledTasksPending = _antigravity?.ScheduledTasks.Tasks.Count(t => t.Enabled) ?? 0,
            Text = intent.GoalSummary
        };
        var synapticVerdict = _synapses?.Evaluate(brainSignal) ?? SynapticVerdict.Neutral;
        var urgency = _synapses?.Enabled == true ? (heuristicUrgency * 0.6 + synapticVerdict.Score * 0.4) : heuristicUrgency;
        _workspace?.ProposeAndTick("Perception", intent.GoalSummary, urgency, novelty, intent.Confidence, intent);

        // ===== STAGE 1 - CERVELLO (tutte le funzioni) + VISTA IN TEMPO REALE + FOTO =====
        var context = await BuildContextAsync(userMessage);
        var vista = await OsservaSchermoAsync(intent);
        var inputBrain =
            $"CONTESTO:\n{context}\n" +
            (string.IsNullOrWhiteSpace(vista) ? "" : $"SCHERMO (vista in tempo reale):\n{vista}\n") +
            $"RICHIESTA UTENTE: {userMessage}";

        // ===== STAGE 2 - 5 IA -> CERVELLO (comprensione del prompt ricevuto) =====
        // Ragionamento avanzato per compiti complessi (catena di pensiero / deduttivo / causale)
        string ragionamento = "";
        if (intent.EstimatedSteps > 1 || intent.AutonomyLevel is "full" or "partial" || strategy == "reasoning")
            try { ragionamento = await _reasoning.ReasonAsync(userMessage, context); } catch { }
        if (_cfg.EnableTreeOfThought && (intent.EstimatedSteps > 2 || intent.AutonomyLevel == "full"))
        {
            try
            {
                var branches = await ToT.GenerateBranchesAsync(intent.GoalSummary, context, 3);
                var best = branches.OrderByDescending(b => b.Score).FirstOrDefault();
                if (best != null)
                    ragionamento += $"\nSTRATEGIA MIGLIORE ({best.Strategy}, score {best.Score:F2}): " +
                                    string.Join(" -> ", best.Steps.Take(6));
            }
            catch (Exception ex) { _log.Warn($"[BrainOS] Tree-of-Thought saltato: {ex.Message}"); }
        }
        var comprensione = await CervelloCinqueIaCervelloAsync(
            $"Analizza la richiesta e prepara la migliore risposta e/o azione.\n{inputBrain}" +
            (string.IsNullOrWhiteSpace(ragionamento) ? "" : $"\nRAGIONAMENTO INTERNO:\n{ragionamento}"),
            ModelPurpose.Reasoning);

        // ===== STAGE 3 - RISPOSTA o ESECUZIONE (cascata: OpenClaw -> interne -> piattaforma) =====
        string esecuzione = "";
        bool serveAzione = intent.AutonomyLevel is "full" or "partial"
                           || intent.EstimatedSteps > 1
                           || intent.SuggestedSkills.Any(s => s != "auto_task");
        if (serveAzione)
            esecuzione = await EseguiConCascataAsync(intent, context, comprensione);

        // ===== STAGE 4 - CERVELLO -> 5 IA -> CERVELLO (risposta finale per l'utente) =====
        var promptFinale =
            $"Sei DRAGON. Rispondi in ITALIANO, chiaro e completo.\n" +
            $"COMPRENSIONE: {comprensione}\n" +
            (string.IsNullOrWhiteSpace(esecuzione) ? "" : $"RISULTATO ESECUZIONE: {esecuzione}\n") +
            $"RICHIESTA ORIGINALE: {userMessage}\nRISPOSTA FINALE:";
        var risposta = await CervelloCinqueIaCervelloAsync(promptFinale, ModelPurpose.Summary);
        if (string.IsNullOrWhiteSpace(risposta)) risposta = comprensione;

        // ===== QUALITY GATE: verifica e raffina la risposta prima di consegnarla =====
        double qualita = 0.7;
        if (_cfg.EnableQualityGate)
        {
            var grounding = context + (string.IsNullOrWhiteSpace(esecuzione) ? "" : "\n" + esecuzione);
            var gated = await Gate.RefineUntilGoodAsync(risposta, userMessage, grounding,
                pp => OllamaSynthAsync(pp, ModelPurpose.Summary));
            risposta = gated.Answer;
            qualita = gated.Report.Score;
        }
        // Verifica incrociata coi 5 IA (opzionale): se discordano, un ultimo raffinamento.
        if (_cfg.EnableCrossVerify && !string.IsNullOrWhiteSpace(risposta))
        {
            var grounding2 = context + (string.IsNullOrWhiteSpace(esecuzione) ? "" : "\n" + esecuzione);
            var cross = await Cross.CrossCheckAsync(risposta, userMessage, grounding2);
            if (cross.Voters > 0 && !cross.Trustworthy)
            {
                var fix = $"Piu revisori indipendenti hanno trovato problemi: {string.Join("; ", cross.Issues.Take(4))}. " +
                          $"Correggi la risposta restando fedele al contesto.\nDOMANDA: {userMessage}\nRISPOSTA:\n{risposta}\nRISPOSTA CORRETTA:";
                var refinedX = await OllamaSynthAsync(fix, ModelPurpose.Summary);
                if (!string.IsNullOrWhiteSpace(refinedX)) risposta = refinedX;
                qualita = Math.Min(qualita, cross.MeanScore);
            }
        }

        if (_cfg.EnableActiveLearning)
            Learning.RecordOutcome(intent.Intent, strategy, intent.Intent,
                !string.IsNullOrWhiteSpace(risposta), qualita, swProc.ElapsedMilliseconds);

        // Apprendimento sinaptico online: la rete impara a far combaciare il giudizio che ha
        // dato sui segnali di INGRESSO con la qualità REALE della risposta ottenuta — la stessa
        // plasticità che ha guidato la decisione, ora corretta dall'esito effettivo.
        _synapses?.Learn(brainSignal, qualita);

        // Rinforzo hebbiano del Connettoma: i nodi di memoria, fatti e note che hanno
        // contribuito a QUESTA risposta vedono le proprie sinapsi rafforzate se la risposta
        // si è rivelata buona, indebolite se scarsa — il grafo impara quali associazioni contano.
        if (_connectome != null && _lastAssociation != null)
            _connectome.Reinforce(_lastAssociation.Nodes.Select(n => n.Id), qualita);

        if (_nexo != null)
            await _nexo.RememberAsync($"Q: {userMessage}\nA: {risposta}", "assistant", source: "chat", importance: 0.55, declaredConfidence: intent.Confidence);
        else
            await _memory.StoreMemoryAsync($"Q: {userMessage}\nA: {risposta}", "assistant");
        if (_cfg.EnableFactExtraction && risposta.Length > 40)
            _ = Task.Run(async () =>
            {
                try { await _memory.ExtractFactsAsync($"{userMessage}\n{risposta}"); } catch { }
                try
                {
                    foreach (var kv in intent.ExtractedEntities)
                        await Graph.AddNodeAsync(userMessage[..Math.Min(40, userMessage.Length)], kv.Key, kv.Value, 0.7, "chat");
                }
                catch { }
            });
        if (_cfg.EnableObjectiveTracking && (intent.EstimatedSteps > 3 || intent.AutonomyLevel is "full" or "partial")
            && _trackedGoals.Add(intent.GoalSummary))
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await _objectives.AddAsync(intent.GoalSummary, Math.Min(10, 3 + intent.EstimatedSteps));
                    var plan = await Decomposer.DecomposeAsync(intent.GoalSummary);
                    if (plan.Steps.Any())
                    {
                        var planText = $"[Piano obiettivo] {intent.GoalSummary}: " +
                            string.Join(" | ", plan.Steps.OrderBy(s => s.Order).Select(s => $"{s.Order}.{s.Description}"));
                        if (_nexo != null) await _nexo.RememberAsync(planText, "system", source: "planning", importance: 0.7);
                        else await _memory.StoreMemoryAsync(planText, "system", 0.7);

                        // Anche nel vault Obsidian: un obiettivo complesso merita una nota durevole
                        // e collegabile, non solo una riga di memoria volatile.
                        if (_vault != null && _cfg.EnableObsidianVault)
                        {
                            var noteBody = $"## Obiettivo\n{intent.GoalSummary}\n\n## Piano\n" +
                                string.Join("\n", plan.Steps.OrderBy(s => s.Order).Select(s => $"- [ ] {s.Order}. {s.Description}"));
                            await _vault.WriteNoteAsync(intent.GoalSummary, noteBody, tags: new[] { "obiettivo" }, source: "DragonBrainOS");
                        }
                    }
                }
                catch (Exception ex) { _log.Warn($"[BrainOS] Tracciamento obiettivo fallito: {ex.Message}"); }
            });
        }
        UpdateLatency(swProc.ElapsedMilliseconds);
        if (cacheable && !string.IsNullOrWhiteSpace(risposta) && qualita >= 0.6)
            AddToCache(cacheKey, risposta);
        return string.IsNullOrWhiteSpace(esecuzione) ? risposta : $"{risposta}\n\n{esecuzione}";
    }

    // ════════════ CERVELLO -> 5 IA -> CERVELLO (struttura fissa, sempre) ════════════
    // Manda il prompt ai 5 IA in parallelo (OpenAI, Claude, DeepSeek, Grok, Gemini) e fa
    // sintetizzare la risposta unica al cervello locale (Ollama). Usato in ENTRATA e in USCITA.
    private async Task<string> CervelloCinqueIaCervelloAsync(string prompt, ModelPurpose purpose)
    {
        List<AIResponse> responses;
        try { responses = await _parallel.QueryAllAsync(prompt); }
        catch (Exception ex) { _log.Warn($"[BrainOS] 5 IA fallite: {ex.Message}"); responses = new(); }

        var valid = responses.Where(r => r.Success && !string.IsNullOrWhiteSpace(r.Content)
                                         && !r.Content.StartsWith("[")).ToList();

        if (valid.Count == 0)
            return await OllamaSynthAsync(prompt, purpose); // nessuna IA cloud: il cervello risponde da solo

        var combined = string.Join("\n\n---\n\n",
            valid.OrderByDescending(r => r.Confidence).Select((r, i) => $"IA {i + 1} [{r.Name}, affidabilita {r.Confidence:P0}]:\n{r.Content}"));
        var synth =
            $"Sei DRAGON, il cervello centrale che coordina {valid.Count} IA esperte. Procedi cosi: " +
            "(1) confronta le risposte e trova i punti in CUI CONCORDANO (piu affidabili); " +
            "(2) individua e SCARTA le affermazioni dubbie, errate o non supportate; " +
            "(3) da piu peso alle IA con affidabilita piu alta; " +
            "(4) se le IA si CONTRADDICONO su un punto, scegli la posizione piu' supportata dai fatti e segnala l'incertezza invece di inventare; " +
            "(5) produci UNA risposta finale unica, accurata e completa in italiano, MIGLIORE di ogni singola risposta." +
            $"\n\n{combined}\n\nRISPOSTA FINALE SINTETIZZATA:";
        return await OllamaSynthAsync(synth, purpose);
    }

    private async Task<string> OllamaSynthAsync(string prompt, ModelPurpose purpose)
    {
        try
        {
            var model = _router.SelectModel(purpose);
            var payload = new { model = model.ModelName, prompt, stream = false, options = new { temperature = model.Temperature, num_ctx = model.MaxTokens } };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            res.EnsureSuccessStatusCode();
            _tel.RecordApiCall("Ollama", true, 0, prompt.Length / 4, 0);
            return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("response").GetString()?.Trim() ?? "";
        }
        catch (Exception ex) { _log.Error("[BrainOS] sintesi Ollama fallita", ex); return ""; }
    }

    // Vista in tempo reale + funzioni foto (Ollama vision). Attiva quando serve.
    private async Task<string> OsservaSchermoAsync(IntentResult intent)
    {
        if (!(intent.NeedsVision || intent.AutonomyLevel is "full" or "partial" || (_reactiveCache != null && Reactive.Running))) return "";
        try
        {
            var descr = await _vision.DescribeScreenAsync();
            if (_reactiveCache != null && Reactive.Running)
            {
                descr += "\nScena dal vivo: " + World.Describe();
                var evs = World.RecentEvents(6);
                if (evs.Any()) descr += "\nEventi recenti: " + string.Join("; ", evs.Select(e => e.ToString()));
            }
            return descr;
        }
        catch (Exception ex) { _log.Warn($"[BrainOS] vista schermo fallita: {ex.Message}"); return ""; }
    }

    // ESECUZIONE A CASCATA: 1) OpenClaw (MAIN)  2) funzioni interne (mouse/tastiera, vero utente)  3) auto-modifica piattaforma
    private async Task<string> EseguiConCascataAsync(IntentResult intent, string context, string comprensione)
    {
        // ===== TIER 1 - OPENCLAW (MAIN / PRIMO) =====
        if (_cfg.EnableOpenClaw && intent.SuggestedSkills.Any())
        {
            var skill = intent.SuggestedSkills.First();
            if (skill != "auto_task")
            {
                try
                {
                    var tool = _tools.Tools.FirstOrDefault(t => t.Name.Equals(skill, StringComparison.OrdinalIgnoreCase));
                    if (tool != null)
                    {
                        _notify.Notify("OpenClaw", $"Skill: {skill}", NotificationType.OpenClaw);
                        var cr = await _claw.DispatchAsync(skill, intent.GoalSummary);
                        if (cr.IsSuccess)
                        {
                            await _memory.StoreMemoryAsync($"[OpenClaw] {skill}: {cr.Output}", "system");
                            return $"[OpenClaw - {skill}] {cr.Output}";
                        }
                        _log.Warn($"[Cascata] OpenClaw '{skill}' errore/non gestito -> funzioni interne");
                    }
                    else _log.Info($"[Cascata] OpenClaw non ha la skill '{skill}' -> funzioni interne");
                }
                catch (Exception ex) { _log.Warn($"[Cascata] OpenClaw eccezione: {ex.Message} -> funzioni interne"); }
            }
        }

        // ===== TIER 2 - ANTIGRAVITY (sistema esecutivo-motorio: sceglie da solo swarm/squadra/loop singolo) =====
        if (_antigravity != null && _cfg.EnableAntigravity)
        {
            try
            {
                Interlocked.Increment(ref _autonomyInvocations);
                var esitoAg = await _antigravity.ExecuteAsync(intent.GoalSummary, context, intent.EstimatedSteps, intent.AutonomyLevel);
                if (!string.IsNullOrWhiteSpace(esitoAg))
                {
                    if (_nexo != null) await _nexo.RememberAsync(esitoAg, "system", source: "antigravity", importance: 0.6);
                    else await _memory.StoreMemoryAsync(esitoAg, "system");
                    return esitoAg;
                }
            }
            catch (Exception ex) { _log.Warn($"[Cascata] Antigravity non risolutivo: {ex.Message} -> funzioni interne legacy"); }
        }

        // ===== TIER 2b - FUNZIONI INTERNE LEGACY (fallback se Antigravity non disponibile) =====
        if (_cfg.EnableMultiAgent && intent.EstimatedSteps > 5)
        {
            try
            {
                Interlocked.Increment(ref _autonomyInvocations);
                _notify.Notify("Multi-agente", $"Squadra al lavoro su: {intent.GoalSummary}", NotificationType.Info);
                var team = await MultiAgent.OrchestrateSuperTaskAsync(intent.GoalSummary, context);
                if (!string.IsNullOrWhiteSpace(team))
                {
                    await _memory.StoreMemoryAsync($"[Multi-agente] {intent.GoalSummary}: {team}", "system");
                    return $"[Squadra multi-agente] {team}";
                }
            }
            catch (Exception ex) { _log.Warn($"[Cascata] Multi-agente non risolutivo: {ex.Message} -> funzioni interne"); }
        }
        try
        {
            if (intent.AutonomyLevel == "full" && _cfg.EnableFullAutonomy360)
            {
                var sid = await _fullAgent.StartAutonomousWorkAsync(intent.GoalSummary);
                return $"[Funzioni interne - autonomia 360 (mouse/tastiera) - sessione {sid}]";
            }
            string esito = "";
            if (_cfg.EnableAgentLoop)
                await foreach (var step in _agentLoop.ExecuteAsync(intent.GoalSummary, context))
                    if (step.Status == "success" || step.Type == "completato" || step.Type == "complete")
                        esito = step.Output;
            if (!string.IsNullOrWhiteSpace(esito)) return $"[Funzioni interne] {esito}";
            _log.Warn("[Cascata] Funzioni interne non risolutive -> auto-modifica piattaforma");
        }
        catch (Exception ex) { _log.Warn($"[Cascata] Funzioni interne eccezione: {ex.Message} -> auto-modifica piattaforma"); }

        // ===== TIER 3 - AUTO-MODIFICA DELLA PIATTAFORMA (interagisce col proprio codice) =====
        return await ModificaPiattaformaAsync(intent.GoalSummary, comprensione);
    }

    // TIER 3 - Dragon modifica la piattaforma stessa interagendo col proprio codice sorgente.
    // Genera la modifica con le 5 IA e la mette in staging con backup. Applicazione reale
    // (scrittura sorgente + dotnet build + riavvio) solo se AutoApplySelfPatches e' attivo (default OFF).
    private async Task<string> ModificaPiattaformaAsync(string goal, string comprensione)
    {
        try
        {
            var piano = await CervelloCinqueIaCervelloAsync(
                $"Obiettivo NON risolvibile con OpenClaw ne con le funzioni interne: {goal}\n{comprensione}\n" +
                "Sei DRAGON e puoi modificare il TUO codice sorgente (C#/.NET WPF). Proponi UNA modifica precisa: " +
                "indica 'FILE: <percorso relativo>' e poi il blocco di codice da aggiungere/modificare.",
                ModelPurpose.Coding);

            var dir = Path.Combine(AppContext.BaseDirectory, "self_patches");
            Directory.CreateDirectory(dir);
            var patchFile = Path.Combine(dir, $"patch_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
            await File.WriteAllTextAsync(patchFile, $"OBIETTIVO: {goal}\n\n{piano}");
            await _memory.StoreMemoryAsync($"[Auto-modifica piattaforma] {goal}", "system");
            _notify.Notify("Auto-modifica piattaforma", "Dragon ha generato una modifica al proprio codice", NotificationType.Info);

            if (_cfg.AutoApplySelfPatches)
                return $"[Auto-modifica piattaforma] Modifica generata e marcata per applicazione: {goal}\nPatch: {patchFile}\n(Applicazione reale = scrittura sorgente + dotnet build + riavvio.)";
            return $"[Auto-modifica piattaforma] Modifica preparata in staging per: {goal}\nPatch salvata: {patchFile}\n{piano}\n(Per applicarla attiva AutoApplySelfPatches, poi ricompila.)";
        }
        catch (Exception ex) { return $"[Auto-modifica piattaforma] non riuscita: {ex.Message}"; }
    }



    private async Task<string?> TryOpenClawFirstAsync(string skillName, string userMessage, string context)
    {
        try
        {
            // Cerca skill esatta
            var tool = _tools.Tools.FirstOrDefault(t => t.Name.Equals(skillName, StringComparison.OrdinalIgnoreCase));
            if (tool == null)
            {
                _log.Info($"[BrainOS] Skill OpenClaw '{skillName}' non trovata, passo a fallback interno");
                return null;
            }


            _notify.Notify("OpenClaw", $"Tentativo skill: {skillName}", NotificationType.OpenClaw);
            var result = await _claw.DispatchAsync(skillName, userMessage);


            if (result.IsSuccess)
            {
                _tel.RecordApiCall("OpenClaw", true, 0, result.Output.Length / 4, 0);
                await _memory.StoreMemoryAsync($"[OpenClaw] {skillName}: {result.Output}", "system");
                return $"[OpenClaw {skillName}] {result.Output}";
            }


            // Fallito: logga e passa a fallback
            _log.Warn($"[BrainOS] OpenClaw '{skillName}' fallito: {result.Error}. Attivo fallback interno.");
            _notify.Notify("Fallback", $"OpenClaw fallito, uso capacità interne", NotificationType.Fallback);
            _tel.RecordApiCall("OpenClaw", false, 0, 0, 0);
            return null;
        }
        catch (Exception ex)
        {
            _log.Error($"[BrainOS] Errore OpenClaw first per {skillName}", ex);
            return null;
        }
    }


    private async Task<string> BuildContextAsync(string query)
    {
        var memories = await _memory.SearchAsync(query, _cfg.ContextWindowSize);
        var ctx = string.Join("\n", memories.Select(m => $"- [{m.Timestamp:MM-dd}] {m.Content}"));
        var objs = await _objectives.GetActiveAsync();
        if (objs.Any()) ctx += "\nObiettivi attivi:\n" + _objectives.GetSummary(objs);

        // Il Connettoma è l'unico punto di accesso alla memoria a lungo termine: un solo
        // attraversamento del grafo, non tre ricerche separate (Nexo, vault, fatti) presentate
        // una dopo l'altra. I nodi attivati portano già la loro provenienza e il loro peso.
        if (_connectome != null && _cfg.EnableNexoConnectome)
        {
            try
            {
                var association = await _connectome.AssociateAsync(query, 8);
                if (association.Nodes.Count > 0)
                {
                    ctx += "\nMemoria associata (Connettoma):\n" + association.Explain();
                    _lastAssociation = association;
                }
            }
            catch (Exception ex) { _log.Warn($"[BrainOS] Attraversamento del Connettoma fallito: {ex.Message}"); }
        }

        // Riflessioni recenti
        var reflections = await _reflection.GetRecentInsightsAsync(3);
        if (reflections.Any())
            ctx += "\nRiflessioni recenti:\n" + string.Join("\n", reflections.Select(r => $"- [{r.Type}] {r.Description}"));

        // Conoscenza appresa: quali strategie rendono meglio (apprendimento attivo)
        if (_cfg.EnableActiveLearning)
        {
            var insights = Learning.GetInsights(5);
            if (!string.IsNullOrWhiteSpace(insights) && !insights.StartsWith("(nessun"))
                ctx += "\nCosa ho imparato finora:\n" + insights;
        }

        // Scena dal vivo: se gli occhi reattivi sono attivi, includi lo stato del mondo percepito
        if (_reactiveCache != null && Reactive.Running)
            ctx += "\nScena attuale: " + World.Describe();

        // Fallback SOLO quando il Connettoma non è attivo: senza di esso i fatti strutturati
        // non avrebbero altrimenti nessuna via per entrare nel contesto.
        if (_connectome == null || !_cfg.EnableNexoConnectome)
        {
            try
            {
                var facts = await Graph.QueryAsync(limit: 6);
                if (facts.Any())
                    ctx += "\nFatti noti:\n" + string.Join("\n", facts.Select(f => $"- {f.Subject} {f.Predicate} {f.Object}"));
            }
            catch { }
        }

        return ctx;
    }


    private async Task<string> GenerateDirectResponseAsync(string query, string context, IntentResult intent)
    {
        // Ragionamento avanzato umano
        string reasoningContext = "";
        if (_cfg.EnableAdvancedReasoning)
        {
            var reasoning = await _reasoning.ReasonAsync(query, context);
            reasoningContext = $"\n[RAGIONAMENTO INTERNO]\n{reasoning}\n[/RAGIONAMENTO]";
        }


        // === CERVELLO -> 5 IA -> CERVELLO: i 5 IA esterni come surplus essenziale ===
        List<AIResponse> pareri5 = new();
        if (_cfg.EnableParallelEngine)
        {
            try
            {
                var aiPrompt = $"Domanda: {query}\nContesto: {context}\nRispondi in modo completo, accurato e utile.";
                pareri5 = await _parallel.QueryAllAsync(aiPrompt);
                _log.Info($"[BrainOS] 5 IA: {pareri5.Count(p => p.Success)} risposte valide");
            }
            catch (Exception ex) { _log.Warn($"[BrainOS] 5 IA non disponibili, proseguo col cervello: {ex.Message}"); }
        }

        var prompt = BuildPrompt(query, pareri5, context + reasoningContext);
        try
        {
            var model = _router.SelectModel(ModelPurpose.Reasoning);
            var payload = new
            {
                model = model.ModelName,
                prompt,
                stream = false,
                options = new { temperature = model.Temperature, num_ctx = model.MaxTokens }
            };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            res.EnsureSuccessStatusCode();
            var txt = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("response").GetString() ?? "";
            _tel.RecordApiCall("Ollama", true, 0, txt.Length / 4, 0);
            await _memory.StoreMemoryAsync($"Q: {query}\nA: {txt}", "assistant");
            return txt;
        }
        catch (Exception ex)
        {
            _log.Error("[BrainOS] GenerateDirectResponse fallito", ex);
            _tel.RecordApiCall("Ollama", false, 0, 0, 0);
            return $"Errore di comunicazione con il cervello: {ex.Message}";
        }
    }


    private string BuildPrompt(string q, List<AIResponse> r, string ctx)
    {
        var validi = r.Where(x => x.Success && !string.IsNullOrWhiteSpace(x.Content)).ToList();
        var pareri = validi.Any()
            ? "PARERI DEI 5 IA ESTERNI (informazione di supporto, decidi e rispondi TU):\n"
              + string.Join("\n", validi.Select(x => $"- {x.Name} (conf {x.Confidence:F2}): {x.Content}")) + "\n\n"
            : "";
        return $@"{_personality.GetPersonalizedSystemPrompt()}

Sei DRAGON, il cervello che ragiona e decide. Hai memoria, stile, ragionamento, obiettivi e riflessioni.
{pareri}CONTESTO (memoria, obiettivi, riflessioni):
{ctx}

DOMANDA: {q}

Integra i pareri utili dei 5 IA con le tue funzioni e la tua conoscenza e formula UNA risposta finale tua, completa e decisa, in ITALIANO. Non elencare i pareri: sintetizza.
RISPOSTA:";
    }


    public async IAsyncEnumerable<string> StreamOllama(string prompt)
    {
        var payload = new
        {
            model = _router.SelectModel(ModelPurpose.Reasoning).ModelName,
            prompt,
            stream = true,
            options = new { temperature = _cfg.BrainTemperature, num_ctx = _cfg.BrainMaxTokens }
        };
        HttpResponseMessage? res = null;
        try
        {
            res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            res.EnsureSuccessStatusCode();
        }
        catch (Exception ex)
        {
            _log.Error("[BrainOS] StreamOllama fallito", ex);
            yield return $"Errore: {ex.Message}";
            yield break;
        }
        using var stream = await res.Content.ReadAsStreamAsync();
        using var reader = new System.IO.StreamReader(stream, System.Text.Encoding.UTF8);
        string? line;
        while ((line = await reader.ReadLineAsync()) != null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            try
            {
                var j = JsonDocument.Parse(line);
                if (j.RootElement.TryGetProperty("response", out var resp))
                    yield return resp.GetString() ?? "";
            }
            catch (Exception ex)
            {
                _log.Warn($"[BrainOS] Stream parse error: {ex.Message}");
            }
        }
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    private void AddToCache(string key, string response)
    {
        lock (_cacheLock)
        {
            if (_responseCache.Count >= MaxCacheEntries)
            {
                var oldest = _responseCache.MinBy(kv => kv.Value.At).Key;
                _responseCache.Remove(oldest);
            }
            _responseCache[key] = (response, DateTime.Now);
        }
    }

    private async Task<string> BuildEnrichedContextAsync(string message, IntentResult intent)
    {
        var tasks = new List<Task<string>>
        {
            GetMemoryContextAsync(message),
            GetObjectivesContextAsync(),
        };

        if (_cfg.EnableAdvancedReasoning && _cfg.EnableMemoryReflection)
            tasks.Add(GetReflectionContextAsync());

        var contexts = await Task.WhenAll(tasks);
        var raw = string.Join("\n\n", contexts.Where(c => !string.IsNullOrWhiteSpace(c)));

        // Comprimi se troppo lungo
        if (raw.Length > 3000)
            raw = await _compressor.CompressAsync(raw, maxLength: 2000);

        return raw;
    }

    private string BuildFullContext(string context, string? reasoning, IntentResult intent)
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrEmpty(context)) sb.AppendLine(context);
        if (!string.IsNullOrEmpty(reasoning))
        {
            sb.AppendLine("\n--- RAGIONAMENTO INTERNO ---");
            sb.AppendLine(reasoning);
        }
        sb.AppendLine($"\n--- INTENT RILEVATO ---");
        sb.AppendLine($"Tipo: {intent.Intent} | Dominio: {intent.Domain} | Sentiment: {intent.Sentiment}");
        if (intent.ExtractedEntities.Any())
            sb.AppendLine($"Entità: {string.Join(", ", intent.ExtractedEntities.Select(kv => $"{kv.Key}={kv.Value}"))}");
        return sb.ToString();
    }

    public void ClearCache()
    {
        lock (_cacheLock) _responseCache.Clear();
        _log.Info("[BrainOS] Cache pulita");
    }

    private async Task<string> GenerateErrorRecoveryAsync(string message, Exception ex)
    {
        try
        {
            var prompt = $"""
                Sei DRAGON. Si è verificato un errore interno. Rispondi in italiano.
                RICHIESTA ORIGINALE: {message}
                ERRORE: {ex.GetType().Name}: {ex.Message}
                
                Scusati con l'utente in modo naturale e suggerisci come riformulare la richiesta.
                """;

            var model = _router.SelectModel(ModelPurpose.Default);
            var payload = new { model = model.ModelName, prompt, stream = false };
            var res = await _ollama.PostAsJsonAsync("/api/generate", payload);
            return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
                .RootElement.GetProperty("response").GetString()
                ?? $"Mi dispiace, si è verificato un errore. Puoi riprovare? ({ex.GetType().Name})";
        }
        catch
        {
            return $"⚠️ Errore interno: {ex.Message}. Per favore riprova.";
        }
    }

    private string? GetFromCache(string key)
    {
        lock (_cacheLock)
        {
            if (_responseCache.TryGetValue(key, out var entry))
            {
                if (DateTime.Now - entry.At < TimeSpan.FromMinutes(CacheTtlMinutes))
                    return entry.Response;
                _responseCache.Remove(key);
            }
        }
        return null;
    }

    private async Task<string> GetMemoryContextAsync(string message)
    {
        var memories = await _memory.SearchAsync(message, _cfg.ContextWindowSize);
        if (!memories.Any()) return "";
        var formatted = memories.Take(10).Select(m =>
            $"[{m.Timestamp:HH:mm}][{m.Emotion}] {m.Content[..Math.Min(100, m.Content.Length)]}");
        return "--- MEMORIA RECENTE ---\n" + string.Join("\n", formatted);
    }

    private async Task<string> GetObjectivesContextAsync()
    {
        var objectives = await _objectives.GetActiveAsync();
        if (!objectives.Any()) return "";
        return "--- OBIETTIVI ATTIVI ---\n" + string.Join("\n",
            objectives.Take(5).Select(o => $"• {o.Description} [{o.Status}]"));
    }

    private async Task<string> GetReflectionContextAsync()
    {
        var insights = await _reflection.GetRecentInsightsAsync(3);
        if (!insights.Any()) return "";
        return "--- RIFLESSIONI RECENTI ---\n" + string.Join("\n",
            insights.Select(i => $"• [{i.Type}] {i.Description[..Math.Min(80, i.Description.Length)]}"));
    }

    public BrainOSStatus GetStatus() => new()
    {
        TotalRequests = _totalRequests,
        CacheHitRate = CacheHitRate,
        AvgLatencyMs = _avgLatencyMs,
        AgentLoopInvocations = _agentLoopInvocations,
        AutonomyInvocations = _autonomyInvocations,
        CachedResponses = _responseCache.Count,
        IsOllamaReachable = true // check asincrono separato
    };

    private async Task<string> PostProcessResponseAsync(
        string response, string originalMessage, IntentResult intent)
    {
        // Aggiungi watermark se molto breve
        if (response.Length < 10) response = "Non ho una risposta specifica. Puoi riformulare?";

        // Obiettivi: traccia completamento automatico
        if (intent.Intent == "task" && response.Contains("completato", StringComparison.OrdinalIgnoreCase))
        {
            _ = Task.Run(async () =>
            {
                await _objectives.AddAsync(intent.GoalSummary, 5);
            });
        }

        // Rilevamento hallucination score
        if (_cfg.EnableHallucinationDetection)
        {
            var score = await _hallucination_score_async(response, originalMessage);
            if (score > 0.7)
            {
                _log.Warn($"[BrainOS] Rischio hallucination alto: {score:F2}");
                response += $"\n\n⚠️ _Nota: questa risposta potrebbe richiedere verifica (rischio: {score:F2})_";
            }
        }

        return response;
    }

    private async Task<string> RouteRequestAsync(
        string message, IntentResult intent, string context, CancellationToken ct)
    {
        // Multi-agent per task complessi
        if (_cfg.EnableMultiAgent && _multiAgent != null && intent.EstimatedSteps > 5)
        {
            _log.Info("[BrainOS] Routing → MultiAgent");
            Interlocked.Increment(ref _autonomyInvocations);
            return await _multiAgent.OrchestrateSuperTaskAsync(intent.GoalSummary, context, ct);
        }

        // Autonomia 360° completa
        if (intent.AutonomyLevel == "full" && _cfg.EnableFullAutonomy360)
        {
            _log.Info("[BrainOS] Routing → FullAutonomy360");
            Interlocked.Increment(ref _autonomyInvocations);
            var sessionId = await _fullAgent.StartAutonomousWorkAsync(intent.GoalSummary);
            return $"🤖 Autonomia 360° avviata (sessione: {sessionId[..8]}...) per: {intent.GoalSummary}";
        }

        // OpenClaw first: tenta skill esterna
        if (_cfg.EnableOpenClaw && intent.SuggestedSkills.Any())
        {
            var skill = intent.SuggestedSkills.First();
            if (skill != "auto_task")
            {
                var clawResult = await TryOpenClawFirstAsync(skill, message, context);
                if (clawResult != null) return clawResult;
            }
        }

        // AgentLoop per task multi-step
        if ((intent.AutonomyLevel == "partial" || intent.EstimatedSteps > 1) && _cfg.EnableAgentLoop)
        {
            _log.Info($"[BrainOS] Routing → AgentLoop ({intent.EstimatedSteps} step stimati)");
            Interlocked.Increment(ref _agentLoopInvocations);
            return await RunAgentLoopAsync(intent.GoalSummary, context, ct);
        }

        // Risposta diretta con ragionamento avanzato
        return await GenerateDirectResponseAsync(message, context, intent);
    }

    private async Task<string> RunAgentLoopAsync(string goal, string context, CancellationToken ct)
    {
        var responses = new List<string>();
        var stepCount = 0;

        await foreach (var step in _agentLoop.ExecuteAsync(goal, context, ct))
        {
            stepCount++;
            if (step.Status == "success" || step.Status == "healed")
                responses.Add($"[{step.Type}] {step.Output}");
            else if (step.Status == "complete")
                return step.Output;
            else if (step.Status == "waiting")
            {
                _notify.Notify("Conferma richiesta", step.Output, NotificationType.Warning);
                return $"⏸️ In attesa di conferma: {step.Output}";
            }
            else if (step.Status == "error" && step.Type != "healing")
                responses.Add($"❌ [{step.Type}]: {step.Output}");
        }

        return responses.Any()
            ? string.Join("\n", responses)
            : "Agent loop completato senza risposta esplicita";
    }

    private void UpdateLatency(double ms)
    {
        var n = _totalRequests;
        _avgLatencyMs = (_avgLatencyMs * (n - 1) + ms) / n;
    }

    public async Task WarmupAsync()
    {
        try
        {
            var model = _router.SelectModel(ModelPurpose.Default);
            var payload = new { model = model.ModelName, prompt = "ciao", stream = false,
                options = new { num_predict = 1 } };
            await _ollama.PostAsJsonAsync("/api/generate", payload);
            _log.Info($"[BrainOS] Warmup completato ({model.ModelName})");
        }
        catch (Exception ex) { _log.Warn($"[BrainOS] Warmup fallito: {ex.Message}"); }
    }

    private async Task<double> _hallucination_score_async(string response, string query)
    {
        // Stima rapida basata su euristiche senza Ollama
        var factClaims = Regex.Matches(response, @"\d{4}|\d+%|€\d+|\$\d+").Count;
        var wordOverlap = CosineSimilarity.TextSimilarity(query, response);
        var length = response.Length;

        // Penalizza risposta molto corta su domanda complessa
        if (query.Length > 100 && length < 50) return 0.8;
        // Molti numeri → maggiore rischio
        if (factClaims > 10) return 0.6;
        // Overlap molto basso → risposta non pertinente
        if (wordOverlap < 0.05 && query.Length > 50) return 0.65;

        return 0.1;
    }
}



public class BrainOSStatus
{
    public long TotalRequests { get; init; }
    public double CacheHitRate { get; init; }
    public double AvgLatencyMs { get; init; }
    public long AgentLoopInvocations { get; init; }
    public long AutonomyInvocations { get; init; }
    public int CachedResponses { get; init; }
    public bool IsOllamaReachable { get; init; }
}

// Stato unificato dei tre pilastri del cervello, per le dashboard di diagnostica.
public class BrainPillarsStatus
{
    public AntigravityStatus? Antigravity { get; init; }
    public VaultStats? Vault { get; init; }
    public NexoStatus? Nexo { get; init; }
    public WorkspaceBroadcast? CurrentFocus { get; init; }
    public long SynapticParameters { get; init; }
    public string SynapticArchitecture { get; init; } = "";
    public long SynapticTrainSteps { get; init; }
    public double SynapticRecentLoss { get; init; }
    public int ConnectomeNodes { get; init; }
    public int ConnectomeEdges { get; init; }
}
