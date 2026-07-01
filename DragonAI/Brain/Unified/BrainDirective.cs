namespace DragonAI.Brain.Unified;

// ═══════════════════════════════════════════════════════════════════════════
//  DIRETTIVE DEL CERVELLO — il linguaggio fra Cervello e sistema nervoso.
//
//  Il Cervello Cognitivo Unificato (UnifiedCognitiveBrain) è l'UNICO centro
//  decisionale dell'ecosistema: pensa, comprende, ragiona, pianifica, genera
//  strategie, decide e assegna le priorità. Il risultato di ogni decisione è
//  espresso in queste strutture: uno STIMOLO entra nel Cervello attraverso la
//  via afferente del sistema nervoso (DragonOrchestrator), il Cervello produce
//  una DECISIONE con un piano ordinato di DIRETTIVE, e il sistema nervoso le
//  distribuisce e le esegue attraverso la via efferente, riportando ogni
//  ESITO al Cervello — che valuta, apprende e adatta la strategia.
//
//  Il sistema nervoso non decide mai: trasporta, sincronizza, distribuisce,
//  esegue. Esattamente come i nervi di un corpo biologico.
// ═══════════════════════════════════════════════════════════════════════════

// Cosa il Cervello può ordinare al sistema nervoso di eseguire.
public enum DirectiveType
{
    OsservaVista,        // preparatoria: accendi gli occhi in tempo reale
    EseguiSkill,         // effettore OpenClaw: skill esterna
    EseguiAntigravity,   // effettore Antigravity: agente singolo/squadra/swarm (sceglie il core)
    SquadraMultiAgente,  // routine motoria legacy: squadra fissa di agenti
    EseguiAutonomia360,  // effettore autonomia piena (mouse/tastiera, vero utente)
    PienoControllo,      // effettore shell/codice: cmd → codice di bypass → PowerShell
    ModificaPiattaforma, // ultima risorsa: il Cervello propone una modifica al proprio codice
    AvviaSistema,        // risveglio: accendi un sottosistema di background
    Ottimizza,           // supervisione: ottimizzazione autonoma (cache, GC, ...)
    AutoRiparazione      // supervisione: diagnostica e auto-guarigione
}

// Uno stimolo in ingresso: tutto ciò che entra nel Cervello passa da qui
// (messaggi utente, eventi interni, segnali dei sensori).
public class BrainStimulus
{
    public string Source { get; set; } = "user";          // user | event | sensor | supervision
    public string Content { get; set; } = "";
    public IReadOnlyList<Attachment>? Attachments { get; set; }
    public DateTime ReceivedAt { get; set; } = DateTime.Now;
}

// Una direttiva: un ordine puntuale del Cervello, con priorità e motivazione.
public class BrainDirective
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public DirectiveType Type { get; set; }
    public string Goal { get; set; } = "";
    public string Payload { get; set; } = "";             // parametro specifico (es. nome skill)
    public double Priority { get; set; } = 0.5;           // 0..1, assegnata dal Cervello
    public string Reason { get; set; } = "";              // perché il Cervello l'ha emessa
    public bool IsPreparatory { get; set; }               // true: non conclude il piano se riesce
    public DateTime IssuedAt { get; set; } = DateTime.Now;

    public override string ToString() => $"{Type}({Payload}) pri={Priority:F2} — {Reason}";
}

// L'esito di una direttiva, riportato dal sistema nervoso al Cervello.
public class DirectiveResult
{
    public string DirectiveId { get; set; } = "";
    public bool Success { get; set; }
    public string Output { get; set; } = "";
    public string? Error { get; set; }
    public string ExecutedBy { get; set; } = "";          // quale effettore ha agito
    public TimeSpan Duration { get; set; }
}

// La decisione completa del Cervello su uno stimolo: comprensione + piano.
// Il sistema nervoso la riceve e la mette in atto senza modificarla.
public class BrainDecision
{
    public BrainStimulus Stimulus { get; set; } = new();
    public CognitionSession Session { get; set; } = null!; // stato cognitivo della richiesta
    public bool RequiresAction { get; set; }
    public bool NeedsVision { get; set; }
    public List<BrainDirective> Plan { get; set; } = new(); // piano di escalation, ordinato per priorità
    public List<DirectiveResult> Outcomes { get; set; } = new();
    public DateTime DecidedAt { get; set; } = DateTime.Now;
}
