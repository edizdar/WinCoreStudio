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
    private static readonly object Sync = new();
    private static readonly Queue<StudioLogEntry> Buffer = new(MaxEntries);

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
            var path = Path.Combine(AppPaths.LogsDir, $"wincore_{DateTime.Now:yyyyMMdd}.log");
            File.AppendAllText(path, entry.FormattedLine + Environment.NewLine, Encoding.UTF8);
        }
        catch
        {
            // Ignore file logging I/O issues
        }
    }
}
