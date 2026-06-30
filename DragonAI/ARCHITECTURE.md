# Architettura del cervello di DragonAI

Questo documento descrive `Brain/`, il nucleo cognitivo che collega l'intera applicazione.
Non è un changelog: descrive l'architettura così com'è.

## Principio organizzativo

`Brain/` è organizzato come un cervello biologico: regioni specializzate, ciascuna con una
propria responsabilità, coordinate da un nucleo che decide cosa merita attenzione e azione
in un dato istante. Tre regioni — Antigravity, Obsidian, Nexo — sono i pilastri avanzati,
ciascuno modellato sulle capacità documentate di un sistema reale del mondo dell'AI agentica:

| Pilastro | Ispirato a | Capacità chiave portate nel cervello |
|---|---|---|
| **Antigravity** | Google Antigravity (piattaforma di sviluppo agentic) | architettura a tre superfici (editor/agenti/terminale), sotto-agenti dinamici, task schedulati, gestione asincrona |
| **Obsidian** | Obsidian (app di note locali) | vault markdown locale, link bidirezionali `[[wikilink]]`, backlink, grafo della conoscenza |
| **Nexo Brain** | Nexo Brain (runtime di memoria condivisa per agenti AI) | memoria persistente, RAG semantico, oblio naturale, guardia metacognitiva, trust scoring, job di manutenzione recovery-aware |

## Mappa delle regioni

```
Brain/
├── DragonBrainOS.cs        nucleo: orchestratore principale (ProcessAsync = il ciclo cognitivo)
├── DragonOrchestrator.cs   pipeline "tutto automatico": gate di attivazione → intent → azione
├── GlobalWorkspace.cs      Global Workspace Theory: competizione/broadcast dell'attenzione
├── NeuralBus.cs            bus di eventi con rinforzo sinaptico (plasticità hebbiana)
├── MultiModelRouter.cs     instrada ogni richiesta al modello/IA più adatto
├── ParallelAIEngine.cs     interroga in parallelo i 5 IA esterni (surplus, non sostituto del cervello)
├── PromptBuilder.cs        costruisce i prompt verso il cervello locale (Ollama)
│
├── Antigravity/            ESECUTIVO-MOTORIO — agisce sul mondo
│   ├── AntigravityCore.cs       facciata unica: sceglie swarm/squadra/loop singolo
│   ├── SubagentManager.cs       sotto-agenti dinamici ed effimeri, paralleli
│   ├── ScheduledTaskEngine.cs   task ricorrenti/one-shot persistiti su disco
│   ├── AgentLoop.cs, FullAutonomousAgent.cs, MultiAgentOrchestrator.cs
│   ├── ToolRegistry.cs, OpenClawDispatcher.cs, PluginEngine.cs
│   └── AdvancedShell.cs, CodeExecutor.cs, FileEditor.cs, DesktopAutomation.cs,
│       PlaywrightBrowser.cs, SandboxExecutor.cs, UserSimulator.cs, AutonomyEngine.cs,
│       PriorityScheduler.cs
│
├── Obsidian/                CORTECCIA ASSOCIATIVA — conoscenza a lungo termine, ispezionabile
│   ├── ObsidianVault.cs          vault di note .md con frontmatter, [[link]], tag, daily note
│   ├── BacklinkIndexer.cs        indice dei link bidirezionali, note orfane, nodi centrali
│   ├── KnowledgeGraphEngine.cs   grafo di fatti soggetto-predicato-oggetto (SQLite)
│   └── SemanticMemoryEngine.cs   ricerca per similarità semantica (embedding)
│
├── Nexo/                    SISTEMA NERVOSO PERSISTENTE — memoria, oblio, fiducia
│   ├── NexoBrain.cs              runtime unificato: remember/recall con guardia + trust
│   ├── ForgettingCurve.cs        curva di Ebbinghaus continua, ripetizione dilazionata
│   ├── TrustScorer.cs            punteggio di fiducia per fonte/corroborazione/coerenza
│   ├── MetacognitiveGuard.cs     filtro pre-scrittura: blocca solo i ricordi più a rischio
│   ├── NervousSystemScheduler.cs job di manutenzione recovery-aware (decadimento, consolidamento...)
│   ├── CognitiveMemory.cs        memoria episodica su SQLite (storage di basso livello)
│   ├── MemoryReflectionEngine.cs riflessione periodica: estrae insight dai ricordi recenti
│   └── Learning/                 apprendimento attivo, episodi, distillazione di conoscenza, skill
│
├── Executive/               PREFRONTALE — pianificazione, decisione, attenzione di lavoro
│   ├── GoalDecomposer.cs, ObjectiveTracker.cs, TreeOfThoughtEngine.cs, AdvancedReasoningEngine.cs
│   ├── StateMachineEngine.cs, ContextualBandit.cs, ContextCompressor.cs, DragonConversationGate.cs
│
├── Perception/               SENSORIALE — cosa il cervello percepisce
│   ├── VisionEngine.cs, RealtimeVisionService.cs, IntentClassifier.cs
│   ├── Vision/                   rilevamento oggetti (YOLO/RF-DETR), elementi UI
│   └── Realtime/                 motore reattivo, behavior tree, modello del mondo percepito
│
├── Limbic/                   VALORI ED EMOZIONE
│   ├── PersonalityEngine.cs, EthicsGuardEngine.cs
│
├── Metacognition/             AUTO-MONITORAGGIO — il cervello osserva se stesso
│   ├── ConfidenceEngine.cs, HallucinationDetector.cs, SelfHealingEngine.cs, MetaLearningEngine.cs
│   ├── AuditLogger.cs
│   └── Verification/             CrossVerifier, OutputVerifier, QualityGate
│
└── Autonomic/                 OMEOSTASI — tiene in vita il sistema
    ├── CircuitBreaker.cs, RateLimiter.cs, RetryService.cs, TimeoutManager.cs
    ├── BackupService.cs, CrashRecoveryService.cs, HealthMonitorService.cs, DiagnosticsEngine.cs
```

## Il ciclo cognitivo (`DragonBrainOS.ProcessAsync`)

1. **Percezione** — l'`IntentClassifier` interpreta il messaggio; la richiesta entra in
   competizione nel `GlobalWorkspace` insieme a tutto ciò che le altre regioni stanno
   proponendo in quell'istante.
2. **Contesto** — `BuildContextAsync` unisce memoria recente, obiettivi attivi, riflessioni,
   ricordi di Nexo (riordinati per salienza effettiva e fiducia) e note collegate del vault
   Obsidian.
3. **Comprensione** — il cervello locale (Ollama) ragiona, eventualmente con Tree-of-Thought,
   e la richiesta passa per lo schema *cervello → 5 IA esterne → cervello*: i 5 IA (OpenAI,
   Claude, DeepSeek, Grok, Gemini) sono un surplus di pareri, non un sostituto — è sempre il
   cervello locale a decidere e sintetizzare.
4. **Esecuzione a cascata** — se la richiesta richiede un'azione: prima OpenClaw (skill
   esterne), poi `AntigravityCore` (che sceglie da solo se basta un agente singolo, serve una
   squadra fissa o conviene uno swarm di sotto-agenti dinamici), infine — se tutto il resto
   non risolve — il cervello può proporre una modifica al proprio codice sorgente.
5. **Risposta finale** — di nuovo *cervello → 5 IA → cervello*, poi verifica di qualità
   (QualityGate) ed eventuale verifica incrociata.
6. **Consolidamento** — la risposta passa da `NexoBrain.RememberAsync` (guardia metacognitiva
   + trust scoring) prima di diventare un ricordo persistente; gli obiettivi complessi
   diventano anche una nota durevole nel vault Obsidian.

## Sistemi di background

`DragonBrainOS.StartBrainSystems()` (chiamato da `App.xaml.cs` all'avvio) accende:

- il **sistema nervoso di Nexo** (`NervousSystemScheduler`): oblio naturale, consolidamento
  della memoria, reindicizzazione del vault, scadenza dei promemoria — ogni job è
  recovery-aware, un fallimento non blocca gli altri;
- i **sistemi di background di Antigravity**: lo `ScheduledTaskEngine` per i task ricorrenti
  programmati dal cervello stesso.

## Basi concettuali

- **Global Workspace Theory** (Bernard Baars) — il modello neuroscientifico più accreditato
  per l'emergere dell'attenzione cosciente da processi specializzati paralleli.
- **Curva di Ebbinghaus** — decadimento esponenziale della memoria nel tempo, con rinforzo
  tipo ripetizione dilazionata per i ricordi richiamati con successo.
- **Plasticità sinaptica hebbiana** — i canali di comunicazione più utilizzati si rinforzano,
  quelli inutilizzati decadono (`NeuralBus`).
- **Three-Surface Architecture** di Google Antigravity — editor, gestione agenti, terminale,
  qui riletta come pianificazione/esecuzione/azione diretta.
