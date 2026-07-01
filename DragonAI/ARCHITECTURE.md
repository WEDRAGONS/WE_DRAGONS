# Architettura del cervello di DragonAI

Questo documento descrive `Brain/`, il nucleo cognitivo che collega l'intera applicazione.
Non è un changelog: descrive l'architettura così com'è.

## Principio organizzativo — fusione, non integrazione

`Brain/` è organizzato come un cervello biologico: regioni specializzate, ciascuna con una
propria responsabilità, coordinate da un nucleo che decide cosa merita attenzione e azione
in un dato istante. Tre regioni — Antigravity, Obsidian, Nexo — sono i pilastri avanzati,
ciascuno modellato sulle capacità documentate di un sistema reale del mondo dell'AI agentica.
Non convivono come tre strumenti che si passano dati a vicenda: condividono lo stesso grafo di
memoria (`NexoConnectome`), lo stesso modello di sé (`Metacognition`) e lo stesso ciclo
cognitivo (`DragonBrainOS.ProcessAsync`). Una richiesta che entra nel cervello attraversa un
solo grafo unificato — mai tre ricerche separate presentate una dopo l'altra.

| Pilastro | Ispirato a | Capacità chiave portate nel cervello |
|---|---|---|
| **Antigravity** | Google Antigravity (piattaforma di sviluppo agentic) | architettura a tre superfici (editor/agenti/terminale), sotto-agenti dinamici, task schedulati, gestione asincrona |
| **Obsidian** | Obsidian (app di note locali) | vault markdown locale, link bidirezionali `[[wikilink]]`, backlink, grafo della conoscenza — diventato il Connettoma |
| **Nexo Brain** | Nexo Brain (runtime di memoria condivisa per agenti AI) | memoria persistente, RAG semantico, oblio naturale, guardia metacognitiva, trust scoring, job di manutenzione recovery-aware — il nucleo attorno a cui gli altri due si organizzano |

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
├── Nexo/                    SISTEMA NERVOSO PERSISTENTE — memoria, oblio, fiducia, IL NUCLEO
│   ├── NexoConnectome.cs         il grafo UNICO: fonde memoria episodica, fatti strutturati e
│   │                              note del vault in un solo attraversamento (spreading activation)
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
│   ├── Vision/                   OpenCvCaptureEngine.cs (occhi grezzi) + YoloDetector.cs (RF-DETR,
│   │                              riconoscimento) + FastVisionService.cs (li unisce), FastElement.cs
│   └── Realtime/                 motore reattivo, behavior tree, modello del mondo percepito
│
├── Neural/                    CORTECCIA SINAPTICA — rete neurale reale, 935.744 parametri
│   ├── SynapticNetwork.cs        percettrone multistrato: 256→1024→512→256→64→1, backprop vera
│   ├── DenseLayer.cs             lo strato denso: pesi, bias, forward/backward, init He
│   ├── FeatureEncoder.cs         segnali del cervello → vettore di 256 ingressi (hashing trick)
│   └── SynapticCortex.cs         Evaluate/Learn: il punto di accesso, pesi persistiti su disco
│
├── Limbic/                   VALORI ED EMOZIONE
│   ├── PersonalityEngine.cs, EthicsGuardEngine.cs
│
├── Metacognition/             AUTO-MONITORAGGIO — il cervello osserva se stesso, IN UN SOLO MODELLO
│   ├── Metacognition.cs          il modello di sé unico: "cosa so, cosa non so, cosa sto facendo,
│   │                              perché" — fonde tutti i motori sottostanti in una sola risposta
│   ├── ConfidenceEngine.cs, HallucinationDetector.cs, SelfHealingEngine.cs, MetaLearningEngine.cs
│   ├── AuditLogger.cs
│   └── Verification/             CrossVerifier, OutputVerifier, QualityGate
│
└── Autonomic/                 OMEOSTASI — tiene in vita il sistema
    ├── CircuitBreaker.cs, RateLimiter.cs, RetryService.cs, TimeoutManager.cs
    ├── BackupService.cs, CrashRecoveryService.cs, HealthMonitorService.cs, DiagnosticsEngine.cs
```

## Vista in tempo reale: OpenCV + RF-DETR

Gli occhi di Dragon lavorano su due stadi, ciascuno con lo strumento giusto per il suo livello:

- **OpenCV** (`OpenCvCaptureEngine`) — percezione di BASSO livello, a costo quasi nullo, ad
  ogni singolo fotogramma: `BackgroundSubtractorMOG2` isola i pixel cambiati rispetto allo
  sfondo appreso nel tempo, l'optical flow denso (Farneback) dà un vettore di movimento medio
  anche fra due rilevazioni, e CLAHE in spazio Lab migliora il contrasto del fotogramma prima
  di passarlo al riconoscimento. **OpenCV decide quando vale la pena invocare RF-DETR**
  (motion gating): su una scena statica il riconoscimento riusa l'ultimo risultato — pochi
  millisecondi invece di un'inferenza completa — finché qualcosa si muove o passano N
  fotogrammi (refresh di sicurezza, `OpenCvForceDetectEveryNFrames`).
- **RF-DETR** (`YoloDetector`, motore ONNX Runtime, supporta fino al checkpoint 2XL Large) —
  riconoscimento di ALTO livello: COSA sono gli oggetti, con quale classe e confidenza.
  Costoso, quindi invocato solo quando OpenCV dice che conviene.

Il risultato confluisce nell'`ObjectTracker` (identità stabile, velocità, predizione) e nel
`WorldModel`, che ora porta anche `RawMotionRatio`/`OpticalFlowMagnitude`: il cervello sa
"qualcosa si muove" anche nei fotogrammi in cui RF-DETR non gira.

## Il Connettoma: un solo grafo, non tre fonti separate

`Brain/Nexo/NexoConnectome.cs` è il punto in cui Obsidian, Nexo e la conoscenza strutturata
smettono di essere tre archivi distinti interrogati in sequenza e diventano nodi dello stesso
grafo. Non introduce un quarto formato di persistenza: legge e scrive attraverso le fonti già
esistenti (`CognitiveMemory` su SQLite, `KnowledgeGraphEngine` su SQLite, `ObsidianVault` su
file `.md`) — è la vista unificata su quei dati, non un archivio in più.

- **Nodi**: ogni ricordo episodico, fatto strutturato o nota del vault diventa un
  `ConnectomeNode` nella stessa forma, indipendentemente dalla fonte.
- **Sinapsi**: i `[[wikilink]]` del vault, i fatti che condividono lo stesso soggetto, e i nodi
  che condividono contenuto (per sovrapposizione lessicale) diventano `ConnectomeEdge` pesati —
  collegamenti reali, non semplici puntatori.
- **Attraversamento** (`AssociateAsync`): propagazione dell'attivazione (*spreading activation*,
  Collins & Loftus 1975 — il modello classico della memoria associativa umana). L'attivazione
  parte dai nodi che la query tocca direttamente e si diffonde ai vicini attraverso le sinapsi,
  attenuata ad ogni passo. Il risultato è un solo elenco ordinato per attivazione, con la prova
  esplicita — nodo per nodo — di cosa ha portato a quella risposta (`ConnectomeAssociation.Explain()`).
  `DragonBrainOS.BuildContextAsync` e `DragonOrchestrator.ChatAsync` fanno UN solo attraversamento,
  non tre ricerche separate presentate una dopo l'altra.
- **Rinforzo hebbiano** (`Reinforce`): dopo che il `QualityGate` misura la qualità reale della
  risposta, le sinapsi fra i nodi che hanno contribuito si rafforzano se la risposta era buona,
  si indeboliscono se scarsa — la stessa plasticità già usata da `NeuralBus` e `SynapticNetwork`,
  qui applicata al grafo associativo. Le sinapsi apprese persistono su disco fra le sessioni.
- **Vista a grafo** (`GetGraphSnapshot`): non un pannello estetico, la rappresentazione diretta
  e navigabile della topologia reale del Connettoma.

## Metacognizione: un solo modello di sé

`Brain/Metacognition/Metacognition.cs` unifica `ConfidenceEngine`, `HallucinationDetector`,
`SelfHealingEngine`, `MetaLearningEngine` e `AuditLogger` — nessuno rimosso, nessuno riscritto —
in un solo modello di sé interrogabile con una domanda sola. `GetSelfModel()` misura (non
dichiara) confidenza media, tasso di rischio allucinazione, affidabilità dell'auto-guarigione,
strategia migliore osservata, e — collegata alla corteccia sinaptica e al Connettoma — anche
i loro parametri e la loro topologia. `ExplainAsync(query)` risponde in linguaggio chiaro a
cosa so, cosa non so, cosa sto facendo e perché, ancorando la risposta a nodi specifici del
Connettoma quando è passata una query. `ShouldFlagUncertainty` è il verdetto rapido usato in
linea da `DragonOrchestrator` per dichiarare l'incertezza invece di presentare una risposta
come certa quando non lo è.

## Corteccia sinaptica: una rete neurale reale

`Brain/Neural/` non è una metafora: è un percettrone multistrato vero, pesi (sinapsi) inclusi.

- **Architettura**: 256 ingressi → 1024 → 512 → 256 (ReLU) → 64 (embedding, Tanh) → 1 (score,
  Sigmoid). **935.744 parametri addestrabili**, conteggiati a runtime da
  `SynapticNetwork.ParameterCount` sulle dimensioni reali degli strati — non una cifra
  dichiarata.
- **Ingresso** (`FeatureEncoder`): 16 segnali scalari noti (urgenza, novità, fiducia, rischio,
  pressione esecutiva, segnali di vista...) più un embedding del testo libero ottenuto con la
  *hashing trick* (proiezione deterministica delle parole, niente modello esterno richiesto).
- **Uscita** (`SynapticCortex.Evaluate`): un embedding a 64 dimensioni più uno score 0..1 — un
  giudizio che nasce dalla combinazione NON lineare di tutti i segnali insieme, qualcosa che
  nessuna singola formula euristica potrebbe dare da sola. `DragonBrainOS` lo fonde con la
  stima euristica di urgenza prima di proporre la richiesta al `GlobalWorkspace`.
- **Apprendimento** (`SynapticCortex.Learn`): vera retropropagazione (discesa del gradiente),
  non un trucco — ad ogni richiesta, dopo che il `QualityGate` misura la qualità reale della
  risposta, la rete fa un passo di apprendimento per avvicinare il proprio giudizio all'esito
  osservato. Parte inizializzata casualmente (nessun pre-addestramento: qui non c'è un dataset
  né un cluster GPU) ma matura nel tempo, richiesta dopo richiesta — plasticità sinaptica vera,
  non simulata.
- **Persistenza**: i pesi sono salvati su disco (`PathHelper.GetSynapticWeightsPath()`) ogni
  200 passi di apprendimento; la corteccia non riparte da zero ad ogni riavvio.

## Il ciclo cognitivo (`DragonBrainOS.ProcessAsync`)

1. **Percezione** — l'`IntentClassifier` interpreta il messaggio; la richiesta entra in
   competizione nel `GlobalWorkspace` insieme a tutto ciò che le altre regioni stanno
   proponendo in quell'istante.
2. **Contesto** — `BuildContextAsync` interroga il `NexoConnectome` in un solo attraversamento
   (memoria, fatti e note del vault come un solo grafo, non tre ricerche separate), più obiettivi
   attivi e riflessioni recenti.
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
   diventano anche una nota durevole nel vault Obsidian; le sinapsi del Connettoma fra i nodi
   usati per questa risposta si rinforzano o si indeboliscono in base alla qualità osservata;
   la corteccia sinaptica fa un passo di apprendimento sullo stesso esito.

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
- **Retropropagazione e inizializzazione He** — la corteccia sinaptica è un percettrone
  multistrato addestrato con discesa del gradiente vera, non un termine ad effetto.
- **Sottrazione di sfondo (MOG2) e optical flow denso (Farneback)** — gli algoritmi OpenCV
  standard per separare "cosa si muove" da "cosa no" senza una rete neurale.
