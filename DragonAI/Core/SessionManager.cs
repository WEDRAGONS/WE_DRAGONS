namespace DragonAI.Core;
public class SessionManager
{
    private readonly ConcurrentDictionary<string, WorkSession> _sessions = new();
    private readonly string _sessionDir;
    private readonly NotificationService _notify;
    private readonly LoggingService _log;
    public SessionManager(NotificationService notify, LoggingService log)
    {
        _notify = notify; _log = log;
        _sessionDir = PathHelper.GetSessionsPath();
        Directory.CreateDirectory(_sessionDir);
    }
    public WorkSession CreateSession(string goal, string originalRequest)
    {
        var session = new WorkSession { Goal = goal, OriginalRequest = originalRequest, State = SessionState.Planning };
        _sessions[session.Id] = session;
        SaveSession(session);
        _notify.Notify("Sessione", $"Creata: {session.Id}", NotificationType.Info);
        return session;
    }
    public void UpdateSession(WorkSession session)
    {
        session.LastUpdated = DateTime.Now;
        _sessions[session.Id] = session;
        SaveSession(session);
    }
    public void AddAction(WorkSession session, SessionAction action)
    {
        session.Actions.Add(action);
        session.CompletedSteps = session.Actions.Count(a => a.Status == "success");
        session.CurrentStep = action.Description;
        if (session.TotalSteps > 0)
            session.Progress = (session.CompletedSteps * 100.0) / session.TotalSteps;
        UpdateSession(session);
    }
    private void SaveSession(WorkSession session)
    {
        try
        {
            var path = Path.Combine(_sessionDir, $"{session.Id}.json");
            File.WriteAllText(path, JsonSerializer.Serialize(session, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { _log.Error("SaveSession fallito", ex); }
    }
    public async Task LoadAllSessionsAsync()
    {
        foreach (var file in Directory.GetFiles(_sessionDir, "*.json").Where(f => !Path.GetFileName(f).StartsWith("chat_")))
        {
            try
            {
                var session = JsonSerializer.Deserialize<WorkSession>(await File.ReadAllTextAsync(file));
                if (session != null) _sessions[session.Id] = session;
            }
            catch (Exception ex)
            {
                _log.Error($"LoadAllSessions fallito per {file}", ex);
            }
        }
        _notify.Notify("Sessioni", $"Caricate {_sessions.Count}", NotificationType.Info);
    }
    public IReadOnlyList<WorkSession> GetAll() => _sessions.Values.OrderByDescending(s => s.LastUpdated).ToList();
    public IReadOnlyList<WorkSession> GetActive() =>
        _sessions.Values.Where(s => s.State == SessionState.Running || s.State == SessionState.Acting ||
                                     s.State == SessionState.Paused || s.State == SessionState.Recovering ||
                                     s.State == SessionState.WaitingUserInput || s.State == SessionState.Resuming).ToList();
    public WorkSession? Get(string id) => _sessions.GetValueOrDefault(id);
    public void Complete(string id, string result)
    {
        if (_sessions.TryGetValue(id, out var s))
        {
            s.State = SessionState.Completed;
            s.CompletedAt = DateTime.Now;
            s.Progress = 100;
            s.FinalResult = result;
            UpdateSession(s);
            _notify.Notify("Completato", s.Goal, NotificationType.Success);
        }
    }
    public void Fail(string id, string error)
    {
        if (_sessions.TryGetValue(id, out var s))
        {
            s.State = SessionState.Failed;
            s.LastError = error;
            UpdateSession(s);
            _notify.Notify("Fallito", $"{s.Goal}: {error}", NotificationType.Error);
        }
    }
    public IEnumerable<WorkSession> GetPendingForResume() =>
        _sessions.Values.Where(s => s.State == SessionState.Running || s.State == SessionState.Paused || s.State == SessionState.Resuming);


    // ── Chat sessions (DragonSession) ─────────────────────────────
    public DragonSession CreateChatSession(string? title = null)
    {
        var s = new DragonSession { Title = title ?? "Nuova conversazione" };
        lock (_lock) { _dragonSessions[s.Id] = s; _currentSessionId = s.Id; }
        return s;
    }

    public void AddMessage(string sessionId, ChatMessage message)
    {
        lock (_lock)
        {
            if (!_dragonSessions.TryGetValue(sessionId, out var session)) return;
            session.Messages.Add(message);
            session.LastActivity = DateTime.Now;
            session.TotalTokensUsed += message.Tokens;
        }
        _ = SaveAllSessionsAsync();
    }

    public async Task DeleteSessionAsync(string sessionId)
    {
        lock (_lock) _dragonSessions.Remove(sessionId);
        var path = Path.Combine(_sessionDir, $"chat_{sessionId}.json");
        if (File.Exists(path)) File.Delete(path);
        _log.Info($"[Sessions] Eliminata chat {sessionId[..Math.Min(8, sessionId.Length)]}");
    }

    public DragonSession? GetCurrent()
    {
        lock (_lock)
        {
            if (_currentSessionId != null && _dragonSessions.TryGetValue(_currentSessionId, out var s)) return s;
            return _dragonSessions.Values.OrderByDescending(x => x.LastActivity).FirstOrDefault();
        }
    }

    public DragonSession GetOrCreateCurrent(string? title = null) => GetCurrent() ?? CreateChatSession(title);

    public IReadOnlyList<DragonSession> GetAllChats()
    {
        lock (_lock) return _dragonSessions.Values.OrderByDescending(x => x.LastActivity).ToList();
    }

    public async Task SaveAllSessionsAsync()
    {
        List<DragonSession> toSave;
        lock (_lock) toSave = _dragonSessions.Values.ToList();
        foreach (var ses in toSave) await SaveDragonSessionAsync(ses);
        _log.Debug($"[Sessions] Salvate {toSave.Count} chat");
    }

    private async Task SaveDragonSessionAsync(DragonSession session)
    {
        try
        {
            var path = Path.Combine(_sessionDir, $"chat_{session.Id}.json");
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(session));
        }
        catch (Exception ex) { _log.Warn($"[Sessions] Save chat fallito: {ex.Message}"); }
    }

    public async Task LoadAllChatsAsync()
    {
        foreach (var file in Directory.GetFiles(_sessionDir, "chat_*.json"))
        {
            try
            {
                var ses = JsonSerializer.Deserialize<DragonSession>(await File.ReadAllTextAsync(file));
                if (ses != null) lock (_lock) _dragonSessions[ses.Id] = ses;
            }
            catch (Exception ex) { _log.Warn($"[Sessions] Load chat fallito {file}: {ex.Message}"); }
        }
    }

    public bool SwitchTo(string sessionId)
    {
        lock (_lock)
        {
            if (!_dragonSessions.ContainsKey(sessionId)) return false;
            _currentSessionId = sessionId;
            return true;
        }
    }

    public void UpdateState(string sessionId, SessionState state)
    {
        lock (_lock)
        {
            if (_dragonSessions.TryGetValue(sessionId, out var s)) { s.State = state; s.LastActivity = DateTime.Now; }
        }
    }
}
