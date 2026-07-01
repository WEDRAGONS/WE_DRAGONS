namespace DragonAI.Brain.Executive;
public class StateMachineEngine
{
    private readonly LoggingService _log;
    public StateMachineEngine(LoggingService log) { _log = log; }

    private static readonly Dictionary<SessionState, List<SessionState>> _transitions = new()
    {
        [SessionState.Planning] = new() { SessionState.Acting, SessionState.WaitingUserInput, SessionState.Failed, SessionState.Cancelled },
        [SessionState.Acting] = new() { SessionState.Verifying, SessionState.Recovering, SessionState.WaitingUserInput, SessionState.Failed, SessionState.Cancelled, SessionState.Paused },
        [SessionState.Verifying] = new() { SessionState.Acting, SessionState.Recovering, SessionState.Completed, SessionState.WaitingUserInput, SessionState.Failed },
        [SessionState.Recovering] = new() { SessionState.Acting, SessionState.Verifying, SessionState.Failed, SessionState.Cancelled },
        [SessionState.WaitingUserInput] = new() { SessionState.Acting, SessionState.Cancelled },
        [SessionState.Resuming] = new() { SessionState.Planning, SessionState.Acting },
        [SessionState.Running] = new() { SessionState.Acting, SessionState.Verifying, SessionState.Failed, SessionState.Cancelled, SessionState.Paused },
        [SessionState.Paused] = new() { SessionState.Acting, SessionState.Resuming, SessionState.Cancelled }
    };

    public bool CanTransition(SessionState from, SessionState to)
        => _transitions.TryGetValue(from, out var allowed) && allowed.Contains(to);

    public void Transition(WorkSession session, SessionState newState)
    {
        if (!CanTransition(session.State, newState))
        {
            _log.Warn($"[StateMachine] Transizione non valida: {session.State} -> {newState} per sessione {session.Id}");
            return;
        }
        _log.Info($"[StateMachine] {session.State} -> {newState} | Session {session.Id}");
        session.State = newState;
    }

    public List<SessionState> GetAllowedTransitions(SessionState from)
        => _transitions.TryGetValue(from, out var allowed) ? allowed.ToList() : new List<SessionState>();

    public bool IsTerminal(SessionState state)
        => state is SessionState.Completed or SessionState.Failed or SessionState.Cancelled;

    public bool IsActive(SessionState state)
        => state is SessionState.Acting or SessionState.Running or SessionState.Verifying;

    public string GetStateEmoji(SessionState state) => state switch
    {
        SessionState.Planning => "\U0001F5FA",
        SessionState.Acting => "⚡",
        SessionState.Verifying => "\U0001F50D",
        SessionState.Recovering => "\U0001F527",
        SessionState.WaitingUserInput => "⏳",
        SessionState.Paused => "⏸",
        SessionState.Completed => "✅",
        SessionState.Failed => "❌",
        SessionState.Cancelled => "\U0001F6AB",
        SessionState.Running => "\U0001F504",
        _ => "•"
    };

    public bool TryTransition(SessionState from, SessionState to, out string reason)
    {
        if (CanTransition(from, to))
        {
            reason = $"{from} → {to}";
            _log.Debug($"[StateMachine] Transizione: {from} → {to}");
            return true;
        }
        reason = $"Transizione {from} → {to} non consentita";
        _log.Warn($"[StateMachine] {reason}");
        return false;
    }
}
