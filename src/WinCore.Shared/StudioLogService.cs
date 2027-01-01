using System.Text;

namespace WinCore.Shared;

public enum StudioLogLevel
{
    Info,
    Success,
    Warning,
    Error,
    Command
}

public sealed record StudioLogEntry(
    DateTime Timestamp,
    StudioLogLevel Level,
    string Module,
    string Message)
{
    public string FormattedLine =>
        $"[{Timestamp:HH:mm:ss}] [{Module}] {LevelPrefix}{Message}";

    private string LevelPrefix => Level switch
    {
        StudioLogLevel.Error => "[ERR] ",
        StudioLogLevel.Warning => "[WARN] ",
        StudioLogLevel.Success => "[OK] ",
        StudioLogLevel.Command => "> ",
        _ => string.Empty
    };
}

public static class StudioLogService
{
    private const int MaxEntries = 1000;
    private const int LogRetentionDays = 14;
    private static readonly object Sync = new();
    private static readonly Queue<StudioLogEntry> Buffer = new(MaxEntries);
    private static DateTime _lastPruneDate = DateTime.MinValue;

    public static event Action<StudioLogEntry>? LogAdded;

    public static void Log(string module, string message, StudioLogLevel level = StudioLogLevel.Info)
    {
        if (string.IsNullOrWhiteSpace(message)) return;

        var entry = new StudioLogEntry(DateTime.Now, level, module, message.TrimEnd());
        lock (Sync)
        {
            if (Buffer.Count >= MaxEntries)
                Buffer.Dequeue();
            Buffer.Enqueue(entry);
            TryAppendToFile(entry);
        }

        LogAdded?.Invoke(entry);
    }

    public static void Info(string module, string message) => Log(module, message, StudioLogLevel.Info);
    public static void Success(string module, string message) => Log(module, message, StudioLogLevel.Success);
    public static void Warn(string module, string message) => Log(module, message, StudioLogLevel.Warning);
    public static void Error(string module, string message) => Log(module, message, StudioLogLevel.Error);
    public static void Command(string module, string message) => Log(module, message, StudioLogLevel.Command);

    public static IReadOnlyList<StudioLogEntry> GetRecent()
    {
        lock (Sync)
        {
            return Buffer.ToArray();
        }
    }

    public static void Clear()
    {
        lock (Sync)
        {
            Buffer.Clear();
        }
    }

    private static void TryAppendToFile(StudioLogEntry entry)
    {
        try
        {
            var logsDir = AppPaths.LogsDir;
            var today = DateTime.Now.Date;
            if (_lastPruneDate != today)
            {
                _lastPruneDate = today;
                PruneOldLogs(logsDir, today.AddDays(-LogRetentionDays));
            }

            var path = Path.Combine(logsDir, $"wincore_{DateTime.Now:yyyyMMdd}.log");
            File.AppendAllText(path, entry.FormattedLine + Environment.NewLine, Encoding.UTF8);
        }
        catch
        {
            // Ignore file logging I/O issues
        }
    }

    public static void PruneOldLogs(string logsDir, DateTime cutoffDate)
    {
        try
        {
            if (!Directory.Exists(logsDir)) return;
            foreach (var file in Directory.EnumerateFiles(logsDir, "wincore_*.log"))
            {
                try
                {
                    var fi = new FileInfo(file);
                    if (fi.LastWriteTime.Date < cutoffDate.Date)
                        fi.Delete();
                }
                catch
                {
                    // Skip locked or inaccessible log files
                }
            }
        }
        catch
        {
            // Ignore directory enumeration failures
        }
    }
}
