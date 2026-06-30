namespace DragonAI.Services;
public class LoggingService
{
    private readonly DragonConfig _cfg;
    private readonly object _lock = new();
    private readonly System.Collections.Concurrent.ConcurrentQueue<LogEntry> _buffer = new();
    private const int _maxBuffer = 1000;
    public event Action<LogLevel, string>? OnLog;
    public event EventHandler<LogEntry>? OnLogEntry;
    public LoggingService(DragonConfig cfg) { _cfg = cfg; }

    public void Log(LogLevel level, string message, Exception? ex = null)
    {
        if (level < _cfg.MinLogLevel) return;
        var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level}] {message}";
        if (ex != null) line += $"\n  Exception: {ex.GetType().Name}: {ex.Message}\n  Stack: {ex.StackTrace}";
        OnLog?.Invoke(level, line);
        Emit(level, ex != null ? $"{message} \u2014 {ex.Message}" : message);
        if (_cfg.EnableFileLogging)
        {
            lock (_lock)
            {
                try { File.AppendAllText(PathHelper.GetLogPath(), line + Environment.NewLine); }
                catch (Exception fileEx) { Console.Error.WriteLine($"Log file error: {fileEx.Message}"); }
            }
        }
    }

    public void Debug(string msg) => Log(LogLevel.Debug, msg);
    public void Info(string msg) => Log(LogLevel.Info, msg);
    public void Warn(string msg) => Log(LogLevel.Warn, msg);
    public void Error(string msg, Exception? ex = null) => Log(LogLevel.Error, msg, ex);
    public void Critical(string message, Exception? ex = null) => Log(LogLevel.Critical, message, ex);

    private void Emit(LogLevel level, string message)
    {
        var entry = new LogEntry { Level = level, Message = message, Timestamp = DateTime.Now };
        _buffer.Enqueue(entry);
        while (_buffer.Count > _maxBuffer && _buffer.TryDequeue(out _)) { }
        OnLogEntry?.Invoke(this, entry);
    }

    public void Clear() { while (_buffer.TryDequeue(out _)) { } }
    public IReadOnlyList<LogEntry> GetRecent(int count = 100) => _buffer.TakeLast(count).ToList();
    public IReadOnlyList<LogEntry> GetByLevel(LogLevel level, int count = 50)
        => _buffer.Where(e => e.Level == level).TakeLast(count).ToList();
}

public class LogEntry
{
    public LogLevel Level { get; set; }
    public string Message { get; set; } = "";
    public DateTime Timestamp { get; set; }
    public string LevelEmoji => Level switch
    {
        LogLevel.Debug => "🔍",
        LogLevel.Info => "ℹ️",
        LogLevel.Warn => "⚠️",
        LogLevel.Error => "❌",
        LogLevel.Critical => "💀",
        _ => "•"
    };
    public string Formatted => $"[{Timestamp:HH:mm:ss}] {LevelEmoji} {Message}";
}

public enum LogLevel { Debug, Info, Warn, Error, Critical }
