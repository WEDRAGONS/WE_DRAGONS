namespace DragonAI.Brain.Nexo;

// ═══════════════════════════════════════════════════════════════════════════
//  NEXO BRAIN — il sistema nervoso persistente del cervello di Dragon.
//
//  Ispirato a Nexo Brain (runtime locale di memoria condivisa per agenti AI):
//  memoria persistente con RAG semantico, oblio naturale (ForgettingCurve),
//  guardia metacognitiva su ciò che diventa ricordo (MetacognitiveGuard),
//  trust scoring su ogni ricordo (TrustScorer), followup/reminder/diario, e
//  un pugno di job di manutenzione in background che girano "come un sistema
//  nervoso" (NervousSystemScheduler) — decadimento, consolidamento, reindex
//  del vault, scadenza dei followup — ognuno recovery-aware: se un giro
//  fallisce, il prossimo battito lo ritenta, nulla va perso.
//
//  Nel cervello umano è l'analogo del sistema limbico + ippocampo profondo:
//  non genera pensieri (quello è il nucleo + Executive), ma decide cosa
//  diventa ricordo duraturo, quanto fidarsi di ciascun ricordo, e tiene viva
//  la continuità — "dove ero rimasto" — anche dopo un riavvio o un crash.
// ═══════════════════════════════════════════════════════════════════════════
public class NexoBrain
{
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly CognitiveMemory _memory;
    private readonly MemoryReflectionEngine _reflection;
    private readonly ObsidianVault? _vault;
    private readonly TrustScorer _trust = new();
    private readonly MetacognitiveGuard _guard;
    private readonly NervousSystemScheduler _nervousSystem;

    private readonly string _dataDir;
    private readonly List<NexoEvent> _evidenceLog = new();
    private readonly object _evidenceLock = new();
    private readonly List<Followup> _followups = new();
    private readonly List<Reminder> _reminders = new();
    private readonly object _stateLock = new();

    public NexoBrain(DragonConfig cfg, LoggingService log, CognitiveMemory memory,
        MemoryReflectionEngine reflection, ObsidianVault? vault = null)
    {
        _cfg = cfg; _log = log; _memory = memory; _reflection = reflection; _vault = vault;
        _guard = new MetacognitiveGuard(log);
        _nervousSystem = new NervousSystemScheduler(log);
        _dataDir = PathHelper.GetNexoDataDir();
        Directory.CreateDirectory(_dataDir);
        LoadState();
    }

    public NervousSystemScheduler NervousSystem => _nervousSystem;

    // ── Memoria con guardia metacognitiva + trust scoring ─────────────────
    // Ogni nuovo ricordo passa prima dal guardiano (rischio/contraddizioni), poi viene
    // pesato per fiducia, e infine persistito. Nulla viene scartato silenziosamente:
    // anche i ricordi a rischio restano, ma con importanza ridotta e tracciati nel log.
    public async Task<NexoMemoryResult> RememberAsync(string content, string role = "system",
        string? source = null, double importance = 0.5, double? declaredConfidence = null,
        bool alsoToVault = false, string? vaultTitle = null)
    {
        var recent = (await _memory.SearchAsync(content, 5)).Select(m => m.Content);
        var verdict = _guard.Review(content, declaredConfidence ?? importance, recent);

        var trustScore = _trust.Score(new TrustInput
        {
            Content = content,
            Source = source ?? role,
            ReinforcementCount = 0,
            DeclaredConfidence = declaredConfidence,
            ContradictionSignals = verdict.Reasons.Count(r => r.Contains("contraddizione"))
        });

        var finalImportance = Math.Clamp(importance + verdict.SuggestedConfidenceAdjustment, 0.05, 1.0);

        if (verdict.Allow)
        {
            await _memory.StoreMemoryAsync(content, role, finalImportance);
            if ((alsoToVault || finalImportance >= 0.85) && _vault != null && _cfg.EnableObsidianVault)
            {
                try { await _vault.AppendToDailyNoteAsync($"[{role}/{source ?? "?"}] {content}"); }
                catch (Exception ex) { _log.Warn($"[Nexo] Scrittura su vault fallita: {ex.Message}"); }
            }
        }
        else
        {
            _log.Warn($"[Nexo] Ricordo bloccato dal guardiano metacognitivo (rischio {verdict.RiskScore:F2}): {Truncate(content, 80)}");
        }

        LogEvidence("remember", content, verdict.Allow, new
        {
            trustScore,
            risk = verdict.RiskScore,
            reasons = verdict.Reasons,
            finalImportance
        });

        return new NexoMemoryResult
        {
            Stored = verdict.Allow,
            TrustScore = trustScore,
            RiskScore = verdict.RiskScore,
            EffectiveImportance = finalImportance,
            GuardReasons = verdict.Reasons
        };
    }

    // Richiamo riordinato per salienza effettiva (importanza che decade nel tempo, oblio naturale)
    // e per fiducia: ciò che il cervello considera davvero "presente alla mente" ora.
    public async Task<List<RankedMemory>> RecallAsync(string query, int limit = 10)
    {
        var raw = await _memory.SearchAsync(query, Math.Max(limit * 2, 20));
        var ranked = raw.Select(m =>
        {
            var salience = ForgettingCurve.EffectiveSalience(
                m.Importance, m.Timestamp, _cfg.NexoForgettingHalfLifeDays, _cfg.NexoForgettingFloor);
            var trust = _trust.Score(new TrustInput
            {
                Content = m.Content,
                Source = m.Role,
                ReinforcementCount = m.AccessCount,
                DeclaredConfidence = null
            });
            return new RankedMemory { Memory = m, EffectiveSalience = salience, TrustScore = trust };
        })
        .Where(r => trustGate(r.TrustScore))
        .OrderByDescending(r => r.EffectiveSalience * 0.6 + r.TrustScore * 0.4)
        .Take(limit)
        .ToList();

        LogEvidence("recall", query, true, new { resultCount = ranked.Count });
        return ranked;

        bool trustGate(double t) => t >= _cfg.NexoTrustMinToAct * 0.5; // soglia morbida in lettura: meglio mostrare con cautela che nascondere
    }

    // ── Followup / Reminder / Diario — continuità operativa ───────────────
    public Followup AddFollowup(string text, DateTime? dueAt = null, string? relatedGoal = null)
    {
        var f = new Followup { Id = Guid.NewGuid().ToString("N")[..10], Text = text, DueAt = dueAt, RelatedGoal = relatedGoal, CreatedAt = DateTime.Now };
        lock (_stateLock) { _followups.Add(f); SaveState(); }
        return f;
    }

    public List<Followup> GetDueFollowups()
    {
        lock (_stateLock) return _followups.Where(f => !f.Resolved && (f.DueAt == null || f.DueAt <= DateTime.Now)).ToList();
    }

    public void ResolveFollowup(string id)
    {
        lock (_stateLock)
        {
            var f = _followups.FirstOrDefault(x => x.Id == id);
            if (f != null) { f.Resolved = true; SaveState(); }
        }
    }

    public Reminder AddReminder(string text, DateTime remindAt)
    {
        var r = new Reminder { Id = Guid.NewGuid().ToString("N")[..10], Text = text, RemindAt = remindAt, CreatedAt = DateTime.Now };
        lock (_stateLock) { _reminders.Add(r); SaveState(); }
        return r;
    }

    public List<Reminder> GetActiveReminders()
    {
        lock (_stateLock) return _reminders.Where(r => !r.Fired).ToList();
    }

    public async Task DiaryAsync(string entry)
    {
        if (_vault != null && _cfg.EnableObsidianVault) await _vault.AppendToDailyNoteAsync(entry);
        LogEvidence("diary", entry, true, null);
    }

    // "Recent-context recovery": dopo un riavvio o un crash, il cervello può ricostruire
    // rapidamente "dove ero rimasto" senza ripartire da zero — continuità di coscienza operativa.
    public async Task<string> GetRecentContextForRecoveryAsync()
    {
        var sb = new StringBuilder();
        var recent = await _memory.GetRecentAsync(10);
        if (recent.Any())
            sb.AppendLine("Ultimi ricordi:\n" + string.Join("\n", recent.Select(m => $"- [{m.Timestamp:HH:mm}] {Truncate(m.Content, 100)}")));

        var due = GetDueFollowups();
        if (due.Any())
            sb.AppendLine("\nFollow-up in sospeso:\n" + string.Join("\n", due.Select(f => $"- {f.Text}")));

        var insights = _reflection.GetRecentInsights(3);
        if (insights.Any())
            sb.AppendLine("\nUltime riflessioni:\n" + string.Join("\n", insights.Select(i => $"- [{i.Type}] {i.Description}")));

        return sb.ToString();
    }

    // ── Sistema nervoso in background ──────────────────────────────────────
    public void StartNervousSystem()
    {
        if (!_cfg.EnableNexoBrain) return;
        var interval = TimeSpan.FromMinutes(Math.Max(1, _cfg.NexoNervousSystemIntervalMinutes));

        _nervousSystem.Register("oblio-naturale", interval, async ct => await _memory.ApplyCognitiveDecayAsync());
        _nervousSystem.Register("consolidamento-memoria", interval * 3, async ct => await _memory.ConsolidateMemoriesAsync());
        _nervousSystem.Register("reindex-vault", interval, ct => { _vault?.ReindexFromDisk(); return Task.CompletedTask; });
        _nervousSystem.Register("scadenza-promemoria", TimeSpan.FromMinutes(1), ct =>
        {
            lock (_stateLock)
            {
                var now = DateTime.Now;
                var fired = _reminders.Where(r => !r.Fired && r.RemindAt <= now).ToList();
                foreach (var r in fired) r.Fired = true;
                if (fired.Count > 0) SaveState();
            }
            return Task.CompletedTask;
        });
        _nervousSystem.Register("evidenza-runtime", interval * 2, ct => { TrimEvidenceLog(); return Task.CompletedTask; });

        _nervousSystem.Start();
        _log.Info("[Nexo] Sistema nervoso avviato");
    }

    public void StopNervousSystem() => _nervousSystem.Stop();

    // ── Evidenza strutturata e auditabile ──────────────────────────────────
    private void LogEvidence(string kind, string subject, bool success, object? data)
    {
        lock (_evidenceLock)
        {
            _evidenceLog.Add(new NexoEvent { Kind = kind, Subject = Truncate(subject, 200), Success = success, At = DateTime.Now, Data = data });
            if (_evidenceLog.Count > 2000) _evidenceLog.RemoveAt(0);
        }
    }

    private void TrimEvidenceLog()
    {
        lock (_evidenceLock)
            if (_evidenceLog.Count > 2000) _evidenceLog.RemoveRange(0, _evidenceLog.Count - 2000);
    }

    public List<NexoEvent> GetEvidenceLog(int limit = 100)
    {
        lock (_evidenceLock) return _evidenceLog.TakeLast(limit).ToList();
    }

    public NexoStatus GetStatus()
    {
        lock (_stateLock)
            return new NexoStatus
            {
                PendingFollowups = _followups.Count(f => !f.Resolved),
                ActiveReminders = _reminders.Count(r => !r.Fired),
                NervousSystemJobs = _nervousSystem.JobStatuses.ToList(),
                EvidenceLogSize = _evidenceLog.Count
            };
    }

    // ── Persistenza locale di followup/reminder ─────────────────────────
    private record NexoStateFile(List<Followup> Followups, List<Reminder> Reminders);
    private string StatePath => Path.Combine(_dataDir, "nexo_state.json");

    private void LoadState()
    {
        try
        {
            if (!File.Exists(StatePath)) return;
            var loaded = JsonSerializer.Deserialize<NexoStateFile>(File.ReadAllText(StatePath));
            if (loaded == null) return;
            _followups.AddRange(loaded.Followups ?? new());
            _reminders.AddRange(loaded.Reminders ?? new());
        }
        catch (Exception ex) { _log.Warn($"[Nexo] Caricamento stato fallito: {ex.Message}"); }
    }

    private void SaveState()
    {
        try { File.WriteAllText(StatePath, JsonSerializer.Serialize(new NexoStateFile(_followups, _reminders), new JsonSerializerOptions { WriteIndented = true })); }
        catch (Exception ex) { _log.Warn($"[Nexo] Salvataggio stato fallito: {ex.Message}"); }
    }

    private static string Truncate(string s, int n) => string.IsNullOrEmpty(s) || s.Length <= n ? s : s[..n] + "…";
}

public class NexoMemoryResult
{
    public bool Stored { get; set; }
    public double TrustScore { get; set; }
    public double RiskScore { get; set; }
    public double EffectiveImportance { get; set; }
    public List<string> GuardReasons { get; set; } = new();
}

public class RankedMemory
{
    public CognitiveMemoryEntry Memory { get; set; } = new();
    public double EffectiveSalience { get; set; }
    public double TrustScore { get; set; }
}

public class Followup
{
    public string Id { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTime? DueAt { get; set; }
    public string? RelatedGoal { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool Resolved { get; set; }
}

public class Reminder
{
    public string Id { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTime RemindAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool Fired { get; set; }
}

public class NexoEvent
{
    public string Kind { get; set; } = "";
    public string Subject { get; set; } = "";
    public bool Success { get; set; }
    public DateTime At { get; set; }
    public object? Data { get; set; }
}

public class NexoStatus
{
    public int PendingFollowups { get; set; }
    public int ActiveReminders { get; set; }
    public List<NervousJobStatus> NervousSystemJobs { get; set; } = new();
    public int EvidenceLogSize { get; set; }
}
