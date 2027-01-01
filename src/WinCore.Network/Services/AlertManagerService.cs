using WinCore.Network.Models;

namespace WinCore.Network.Services;

public sealed class AlertManagerService
{
    private const int MaxEvents = 200;
    private const int MaxSeenApps = 5000;
    private readonly object _sync = new();
    private readonly LinkedList<SecurityAlertEvent> _events = new();
    private readonly HashSet<string> _seenUnsignedApps = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _seenInternetApps = new(StringComparer.OrdinalIgnoreCase);
    private bool _baselineCaptured;

    public event Action<SecurityAlertEvent>? AlertAdded;

    public void AddEvent(string code, string severity, string titleTr, string titleEn, string detail, string target = "")
    {
        var ev = new SecurityAlertEvent
        {
            Code = code,
            Severity = severity,
            TitleTr = titleTr,
            TitleEn = titleEn,
            Detail = detail,
            Target = target
        };

        lock (_sync)
        {
            _events.AddFirst(ev);
            while (_events.Count > MaxEvents)
                _events.RemoveLast();
        }

        AlertAdded?.Invoke(ev);
    }

    public void ObserveApps(IEnumerable<AppTrafficSummary> apps)
    {
        var toEmit = new List<SecurityAlertEvent>();
        lock (_sync)
        {
            foreach (var app in apps)
            {
                if (app.InternetCount <= 0) continue;

                var key = !string.IsNullOrWhiteSpace(app.ExePath) ? app.ExePath : app.ProcessName;
                if (_seenUnsignedApps.Count >= MaxSeenApps) _seenUnsignedApps.Clear();
                if (_seenInternetApps.Count >= MaxSeenApps) _seenInternetApps.Clear();

                if (!app.Publisher.IsSigned && _seenUnsignedApps.Add(key))
                {
                    toEmit.Add(new SecurityAlertEvent
                    {
                        Code = "unsigned_internet",
                        Severity = "warn",
                        TitleTr = $"İmzasız uygulama internete bağlandı: {app.ProcessName}",
                        TitleEn = $"Unsigned app accessed the Internet: {app.ProcessName}",
                        Detail = string.IsNullOrWhiteSpace(app.ExePath) ? app.HostsSummary : app.ExePath,
                        Target = key
                    });
                }

                if (_seenInternetApps.Add(key) && _baselineCaptured)
                {
                    toEmit.Add(new SecurityAlertEvent
                    {
                        Code = "new_internet_app",
                        Severity = "info",
                        TitleTr = $"Yeni internet bağlantısı: {app.ProcessName}",
                        TitleEn = $"New Internet-active app: {app.ProcessName}",
                        Detail = app.Publisher.DisplayPublisher,
                        Target = key
                    });
                }
            }

            _baselineCaptured = true;
            foreach (var ev in toEmit)
            {
                _events.AddFirst(ev);
                while (_events.Count > MaxEvents)
                    _events.RemoveLast();
            }
        }

        foreach (var ev in toEmit)
            AlertAdded?.Invoke(ev);
    }

    public IReadOnlyList<SecurityAlertEvent> GetEvents()
    {
        lock (_sync)
        {
            return _events.ToList();
        }
    }

    public int Count
    {
        get
        {
            lock (_sync) return _events.Count;
        }
    }

    public void Clear()
    {
        lock (_sync) _events.Clear();
    }
}
