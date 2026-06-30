namespace DragonAI.Brain.Perception.Realtime;
public enum BtStatus { Success, Failure, Running }

// Contesto condiviso da tutto l'albero: percezione (WorldModel), azioni (desktop),
// e una "lavagna" (blackboard) per lo stato tra i nodi.
public sealed class BtContext
{
    public WorldModel World { get; }
    public DesktopAutomation Desktop { get; }
    public Dictionary<string, object> Blackboard { get; } = new();
    public int ScreenW { get; }
    public int ScreenH { get; }

    public BtContext(WorldModel world, DesktopAutomation desktop)
    {
        World = world; Desktop = desktop;
        var b = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        ScreenW = b.Width; ScreenH = b.Height;
    }
}

// ════════════════════════════════════════════════════════════════════════════
//  BEHAVIOR TREE — il cervello dei comportamenti reattivi. Permette di comporre
//  logiche complesse (SE c'è un nemico vicino → mira e spara, ALTRIMENTI esplora;
//  raccogli oggetti finché ci sono; reagisci a eventi) combinando nodi semplici:
//  sequenze, selettori, condizioni, azioni, decoratori. Molto più potente delle
//  singole regole: gestisce priorità, fallback, stati e cicli in modo strutturato.
// ════════════════════════════════════════════════════════════════════════════
public abstract class BtNode
{
    public string Name { get; set; } = "";
    public abstract Task<BtStatus> TickAsync(BtContext ctx);
}

// ── Composite: Sequenza (tutti devono riuscire, in ordine) ──
public sealed class Sequence : BtNode
{
    private readonly List<BtNode> _children;
    public Sequence(params BtNode[] children) { _children = children.ToList(); Name = "Sequence"; }
    public override async Task<BtStatus> TickAsync(BtContext ctx)
    {
        foreach (var c in _children)
        {
            var s = await c.TickAsync(ctx);
            if (s != BtStatus.Success) return s; // Failure o Running interrompono
        }
        return BtStatus.Success;
    }
}

// ── Composite: Selettore (riesce al primo figlio che riesce) ──
public sealed class Selector : BtNode
{
    private readonly List<BtNode> _children;
    public Selector(params BtNode[] children) { _children = children.ToList(); Name = "Selector"; }
    public override async Task<BtStatus> TickAsync(BtContext ctx)
    {
        foreach (var c in _children)
        {
            var s = await c.TickAsync(ctx);
            if (s != BtStatus.Failure) return s; // Success o Running vincono
        }
        return BtStatus.Failure;
    }
}

// ── Decoratori ──
public sealed class Inverter : BtNode
{
    private readonly BtNode _child;
    public Inverter(BtNode child) { _child = child; Name = "Inverter"; }
    public override async Task<BtStatus> TickAsync(BtContext ctx)
    {
        var s = await _child.TickAsync(ctx);
        return s == BtStatus.Success ? BtStatus.Failure : s == BtStatus.Failure ? BtStatus.Success : s;
    }
}

public sealed class Cooldown : BtNode
{
    private readonly BtNode _child;
    private readonly double _ms;
    private DateTime _last = DateTime.MinValue;
    public Cooldown(double ms, BtNode child) { _ms = ms; _child = child; Name = "Cooldown"; }
    public override async Task<BtStatus> TickAsync(BtContext ctx)
    {
        if ((DateTime.UtcNow - _last).TotalMilliseconds < _ms) return BtStatus.Failure;
        var s = await _child.TickAsync(ctx);
        if (s == BtStatus.Success) _last = DateTime.UtcNow;
        return s;
    }
}

public sealed class RepeatForever : BtNode
{
    private readonly BtNode _child;
    public RepeatForever(BtNode child) { _child = child; Name = "RepeatForever"; }
    public override async Task<BtStatus> TickAsync(BtContext ctx)
    {
        await _child.TickAsync(ctx);
        return BtStatus.Running;
    }
}

// ── Foglie ──
public sealed class Condition : BtNode
{
    private readonly Func<BtContext, bool> _pred;
    public Condition(string name, Func<BtContext, bool> pred) { Name = name; _pred = pred; }
    public override Task<BtStatus> TickAsync(BtContext ctx)
        => Task.FromResult(_pred(ctx) ? BtStatus.Success : BtStatus.Failure);
}

public sealed class ActionNode : BtNode
{
    private readonly Func<BtContext, Task<BtStatus>> _act;
    public ActionNode(string name, Func<BtContext, Task<BtStatus>> act) { Name = name; _act = act; }
    public override Task<BtStatus> TickAsync(BtContext ctx) => _act(ctx);
}

// ── Costruttori comodi per comportamenti tipici ──
public static class Bt
{
    public static Condition IfPresent(string label)
        => new($"IfPresent:{label}", ctx => ctx.World.IsPresent(label));

    public static Condition IfCountAtLeast(string label, int n)
        => new($"IfCount>={n}:{label}", ctx => ctx.World.Count(label) >= n);

    public static ActionNode ClickNearest(string label)
        => new($"ClickNearest:{label}", async ctx =>
        {
            var t = ctx.World.Nearest(label, ctx.ScreenW / 2.0, ctx.ScreenH / 2.0);
            if (t == null) return BtStatus.Failure;
            await ctx.Desktop.ExecuteAsync($"click {(int)t.CenterX} {(int)t.CenterY}");
            return BtStatus.Success;
        });

    public static ActionNode AimNearestPredict(string label, double lead = 0.06)
        => new($"AimPredict:{label}", async ctx =>
        {
            var t = ctx.World.Nearest(label, ctx.ScreenW / 2.0, ctx.ScreenH / 2.0);
            if (t == null) return BtStatus.Failure;
            var (px, py) = t.Predict(lead);
            await ctx.Desktop.ExecuteAsync($"click {(int)px} {(int)py}");
            return BtStatus.Success;
        });

    public static ActionNode PressKey(string key)
        => new($"Key:{key}", async ctx => { await ctx.Desktop.ExecuteAsync($"key {key}"); return BtStatus.Success; });

    public static ActionNode Wait(int ms)
        => new($"Wait:{ms}", async _ => { await Task.Delay(ms); return BtStatus.Success; });

    public static ActionNode Do(string name, Func<BtContext, Task> a)
        => new(name, async ctx => { await a(ctx); return BtStatus.Success; });
}

// Esegue un behavior tree a intervalli regolari, in un thread dedicato.
public sealed class BehaviorTreeRunner : IDisposable
{
    private readonly BtNode _root;
    private readonly BtContext _ctx;
    private readonly LoggingService _log;
    private CancellationTokenSource? _cts;
    public bool Running { get; private set; }
    public int TickMs { get; set; } = 50;
    public long Ticks { get; private set; }

    public BehaviorTreeRunner(BtNode root, BtContext ctx, LoggingService log)
    {
        _root = root; _ctx = ctx; _log = log;
    }

    public void Start()
    {
        if (Running) return;
        Running = true;
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _ = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested && Running)
            {
                try { await _root.TickAsync(_ctx); Ticks++; }
                catch (Exception ex) { _log.Warn($"[BT] tick: {ex.Message}"); }
                try { await Task.Delay(TickMs, ct); } catch { break; }
            }
        });
        _log.Info("[BT] behavior tree avviato.");
    }

    public void Stop() { Running = false; try { _cts?.Cancel(); } catch { } }
    public void Dispose() { Stop(); _cts?.Dispose(); }
}
