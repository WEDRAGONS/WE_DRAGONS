# We Dragons

Un assistente AI che parte da uno script vocale Python e diventa **DragonAI**: un'applicazione
desktop Windows (.NET 8 / WPF) governata da un **Cervello Cognitivo Unificato** — un'unica
intelligenza centrale, ispirata al cervello umano, che fonde i principi di tre sistemi reali
del mondo dell'AI agentica: **Antigravity**, **Obsidian** e **Nexo Brain**.

Il Cervello (`DragonAI/Brain/Unified/UnifiedCognitiveBrain.cs`) è l'unico centro decisionale
dell'intero ecosistema: pensa, comprende, apprende, ragiona, pianifica, genera strategie,
decide, assegna le priorità e mantiene in tempo reale la mappa di ogni componente del progetto.
**Dragon Orchestrator** (`DragonAI/Brain/DragonOrchestrator.cs`) non è il controllore: è il
**sistema nervoso** del Cervello — trasmette gli stimoli in ingresso, distribuisce ed esegue
le direttive generate dal Cervello, e sincronizza in continuo lo stato di tutte le componenti,
senza mai prendere decisioni autonome.

## Struttura del repository

```
WE_DRAGONS/
├── legacy/voice_assistant/   — il prototipo originale: assistente vocale Python (riconoscimento
│                                vocale, apertura app/siti, ricerca web, YouTube, messaggi Twilio)
└── DragonAI/                  — l'applicazione completa, .NET 8 / WPF, al cui centro c'è il cervello
    └── Brain/                — il cervello: nucleo + le sue otto regioni cognitive (vedi sotto)
```

## Il cervello

Tutto il progetto è direttamente collegato al Cervello Cognitivo Unificato attraverso
`DragonAI/Brain/`. Non è un singolo motore: è un'architettura cognitiva completa, organizzata
come un cervello biologico — percezione, memoria, esecuzione, valori, autoregolazione — in cui
ogni modulo, agente, servizio, memoria, sistema di visione, rete neurale, automazione,
interfaccia e risorsa hardware è un nodo della mappa dell'ecosistema del Cervello
(`Brain/Unified/EcosystemMap.cs`), sorvegliato da una supervisione continua che individua
anomalie, prevede criticità, ottimizza autonomamente e adatta il comportamento della
piattaforma. Tre pilastri danno al cervello le sue capacità più avanzate:

- **Antigravity** (`Brain/Antigravity/`) — sistema esecutivo/motorio. Agenti e sotto-agenti
  dinamici, task schedulati in background, accesso a shell/strumenti/browser: il cervello
  agisce davvero sul mondo (mouse, tastiera, file, codice), non solo ne parla.
- **Obsidian** (`Brain/Obsidian/`) — corteccia associativa. Un vault locale di note in
  markdown con collegamenti bidirezionali `[[wikilink]]`, backlink e tag — la stessa
  filosofia dell'app Obsidian, qui scritta e letta dal cervello stesso, e apribile anche con
  la vera app Obsidian perché il formato dei file è identico.
- **Nexo Brain** (`Brain/Nexo/`) — sistema nervoso persistente. Memoria a lungo termine con
  oblio naturale (curva di Ebbinghaus), guardia metacognitiva su ciò che diventa ricordo,
  trust scoring, followup/reminder/diario, e una manciata di job di manutenzione in
  background recovery-aware.

Questi tre pilastri operano sotto il comando del Cervello Cognitivo Unificato, il cui **motore
cognitivo profondo** è il nucleo storico (`Brain/DragonBrainOS.cs`, `Brain/GlobalWorkspace.cs`,
`Brain/NeuralBus.cs`): un'implementazione semplificata della
Global Workspace Theory, la teoria neuroscientifica dominante su come nasce l'attenzione
cosciente — molte regioni specializzate competono, e il contenuto più saliente viene
trasmesso a tutto il sistema. Il nucleo include anche una vera **rete neurale** (`Brain/Neural/`,
935.744 parametri, percettrone multistrato con retropropagazione e apprendimento online) che
fonde i segnali di tutte le regioni in un giudizio unico, e una **vista in tempo reale a due
stadi** (`Brain/Perception/Vision/`): OpenCV per movimento/preprocessing a costo quasi nullo
fotogramma per fotogramma, RF-DETR (fino al checkpoint 2XL Large) per il riconoscimento vero e
proprio, invocato solo quando OpenCV dice che conviene.

Le altre cinque regioni completano l'architettura:

| Regione | Ruolo | Analogo biologico |
|---|---|---|
| `Brain/Executive/` | pianificazione, scomposizione obiettivi, ragionamento a rami | corteccia prefrontale |
| `Brain/Perception/` | vista OpenCV+RF-DETR (statica/realtime), classificazione dell'intento | corteccia sensoriale |
| `Brain/Limbic/` | personalità, valori, guardia etica | sistema limbico |
| `Brain/Metacognition/` | rilevamento allucinazioni, auto-guarigione, verifica incrociata, audit | auto-monitoraggio |
| `Brain/Autonomic/` | circuit breaker, rate limiting, backup, recupero da crash, salute | tronco encefalico |

Per i dettagli tecnici (classi, flusso dei dati, mappa completa delle regioni) vedi
[`DragonAI/ARCHITECTURE.md`](DragonAI/ARCHITECTURE.md).

## Avvio

`DragonAI` è un'app WPF .NET 8 per Windows:

1. Apri `DragonAI/DragonAI.csproj` con Visual Studio 2022 (workload ".NET desktop development").
2. Al primo build NuGet ripristina automaticamente le dipendenze.
3. F5.

Il prototipo Python in `legacy/voice_assistant/` gira separatamente con `python dragons_assistant.py`
(richiede `speechrecognition`, `pyttsx3`, `requests`, `beautifulsoup4`, `pytube`, `twilio`).
