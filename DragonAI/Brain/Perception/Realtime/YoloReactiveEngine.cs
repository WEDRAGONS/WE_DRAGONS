
namespace DragonAI.Brain.Perception.Realtime;
// Statistiche live del motore reattivo.
public sealed class ReactiveStats
{
    public double Fps { get; set; }
    public long Frames { get; set; }
    public long ActionsFired { get; set; }
    public int TrackedNow { get; set; }
    public DateTime StartedAt { get; set; }
    public string LastAction { get; set; } = "";
    public override string ToString()
        => $"{Fps:F1} fps · frame {Frames} · azioni {ActionsFired} · oggetti {TrackedNow}";
}

// ════════════════════════════════════════════════════════════════════════════
//  MOTORE REATTIVO YOLO — il loop in tempo reale percezione→tracking→reazione.
//  Ad ogni fotogramma: cattura schermo → YOLO rileva oggetti → il tracker dà
//  identità e velocità → le policy decidono l'azione → mouse/tastiera la eseguono.
//  Gira a 30+ fps in un thread dedicato, completamente non bloccante, e non si
//  ferma mai per un errore: lo assorbe e continua. È il "riflesso" di Dragon:
//  reagisce a ciò che vede prima e indipendentemente dal ragionamento del cervello.
// ════════════════════════════════════════════════════════════════════════════
public sealed class YoloReactiveEngine : IDisposable
{
    private readonly FastVisionService _fast;
    private readonly DesktopAutomation _desktop;
    private readonly DragonConfig _cfg;
    private readonly LoggingService _log;
    private readonly ObjectTracker _tracker = new();
    private readonly List<ReactionPolicy> _policies = new();
    private readonly object _gate = new();

    private CancellationTokenSource? _cts;
    private Task? _loop;
    public bool Running { get; private set; }
    public ReactiveStats Stats { get; } = new();
    public WorldModel World { get; } = new();   // modello vivo della scena, condiviso col cervello

    public YoloReactiveEngine(FastVisionService fast, DesktopAutomation desktop, DragonConfig cfg, LoggingService log)
    {
        _fast = fast; _desktop = desktop; _cfg = cfg; _log = log;
    }

    public IReadOnlyList<TrackedObject> Tracked => _tracker.Objects;

    // ── Gestione policy ──
    public void AddPolicy(ReactionPolicy p) { lock (_gate) _policies.Add(p); }
    public void RemovePolicy(string name) { lock (_gate) _policies.RemoveAll(p => p.Name == name); }
    public void ClearPolicies() { lock (_gate) _policies.Clear(); }
    public IReadOnlyList<ReactionPolicy> Policies { get { lock (_gate) return _policies.ToList(); } }

    // Avvia il loop reattivo (idempotente).
    public void Start()
    {
        if (Running) return;
        if (!_fast.Available)
        {
            _log.Warn("[Reattivo] YOLO non disponibile: il loop reattivo non parte (configura YoloModelPath).");
            return;
        }
        Running = true;
        Stats.StartedAt = DateTime.UtcNow;
        Stats.Frames = 0; Stats.ActionsFired = 0;
        _cts = new CancellationTokenSource();
        _loop = Task.Run(() => LoopAsync(_cts.Token));
        _log.Info("[Reattivo] loop YOLO avviato.");
    }

    public void Stop()
    {
        if (!Running) return;
        Running = false;
        try { _cts?.Cancel(); } catch { }
        _log.Info("[Reattivo] loop YOLO fermato.");
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        int targetFps = Math.Clamp(_cfg.ReactiveFps <= 0 ? 30 : _cfg.ReactiveFps, 1, 240);
        int frameBudgetMs = Math.Max(1, 1000 / targetFps);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        long lastTick = sw.ElapsedMilliseconds;
        long framesAtLastTick = 0;
        var b = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        int scrW = b.Width, scrH = b.Height;
        double anchorX = scrW / 2.0, anchorY = scrH / 2.0;

        while (!ct.IsCancellationRequested && Running)
        {
            long t0 = sw.ElapsedMilliseconds;
            try
            {
                // 1) PERCEZIONE: OpenCV decide se la scena è cambiata, RF-DETR riconosce gli oggetti
                //    (motion gating: su scena statica riusa l'ultima rilevazione, vedi FastVisionService)
                var detections = _fast.SnapshotElements();

                // 2) TRACKING: identità stabile + velocità
                var tracked = _tracker.Update(detections);
                Stats.TrackedNow = tracked.Count(o => o.Confirmed);
                World.Update(tracked); // aggiorna lo stato del mondo ad ogni fotogramma
                World.UpdateRawMotion(_fast.LastMotion, _fast.LastOpticalFlow); // consapevolezza di movimento grezza, fra una rilevazione e l'altra

                // 3) REAZIONE: la policy a priorità più alta che scatta vince
                ReactionAction? action = null;
                List<ReactionPolicy> snapshot;
                lock (_gate) snapshot = _policies.Where(p => p.Enabled).OrderByDescending(p => p.Priority).ToList();
                foreach (var pol in snapshot)
                {
                    action = pol.Evaluate(tracked, scrW, scrH, anchorX, anchorY);
                    if (action != null) break;
                }

                // 4) AZIONE: mouse/tastiera eseguono il riflesso
                if (action != null)
                {
                    await DispatchAsync(action);
                    Stats.ActionsFired++;
                    Stats.LastAction = action.ToString();
                }
            }
            catch (Exception ex)
            {
                // Mai fermarsi: assorbi e continua.
                _log.Warn($"[Reattivo] frame saltato: {ex.Message}");
            }

            Stats.Frames++;
            // fps su finestra mobile di ~0.5s
            long now = sw.ElapsedMilliseconds;
            if (now - lastTick >= 500)
            {
                Stats.Fps = (Stats.Frames - framesAtLastTick) * 1000.0 / (now - lastTick);
                framesAtLastTick = Stats.Frames;
                lastTick = now;
            }

            int elapsed = (int)(sw.ElapsedMilliseconds - t0);
            int wait = frameBudgetMs - elapsed;
            if (wait > 0) { try { await Task.Delay(wait, ct); } catch { break; } }
        }
    }

    // Traduce una ReactionAction in comandi reali di mouse/tastiera.
    private async Task DispatchAsync(ReactionAction a)
    {
        switch (a.Type)
        {
            case InputReactionType.AimAndClick:
            case InputReactionType.Click: await _desktop.ExecuteAsync($"click {a.X} {a.Y}"); break;
            case InputReactionType.RightClick: await _desktop.ExecuteAsync($"rightclick {a.X} {a.Y}"); break;
            case InputReactionType.DoubleClick: await _desktop.ExecuteAsync($"doubleclick {a.X} {a.Y}"); break;
            case InputReactionType.MoveMouse: await _desktop.ExecuteAsync($"move {a.X} {a.Y}"); break;
            case InputReactionType.PressKey: await _desktop.ExecuteAsync($"key {a.Key}"); break;
            case InputReactionType.HoldKey: await _desktop.ExecuteAsync($"keydown {a.Key}"); break;
            case InputReactionType.ReleaseKey: await _desktop.ExecuteAsync($"keyup {a.Key}"); break;
            default: break;
        }
    }

    // Reazione "una tantum": trova un bersaglio per etichetta e agisci subito (senza loop).
    public async Task<bool> ReactOnceAsync(string label, InputReactionType action = InputReactionType.AimAndClick, string key = "")
    {
        try
        {
            var detections = _fast.SnapshotElements();
            var tracked = _tracker.Update(detections);
            var b = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
            var target = _tracker.Nearest(label, b.Width / 2.0, b.Height / 2.0);
            if (target == null) return false;
            await DispatchAsync(new ReactionAction { Type = action, X = (int)target.CenterX, Y = (int)target.CenterY, Key = key, PolicyName = "once" });
            return true;
        }
        catch (Exception ex) { _log.Warn($"[Reattivo] ReactOnce: {ex.Message}"); return false; }
    }

    public void Dispose() { Stop(); _cts?.Dispose(); }
}
