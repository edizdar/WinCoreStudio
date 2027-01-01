using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.Json;
using WinCore.Network.Models;
using WinCore.Network.Native;

namespace WinCore.Network.Services;

public sealed class TrafficMonitorService : IDisposable
{
    private static readonly Dictionary<int, string> WellKnownPorts = new()
    {
        [20] = "FTP-Data", [21] = "FTP", [22] = "SSH", [23] = "Telnet", [25] = "SMTP",
        [53] = "DNS", [67] = "DHCP", [68] = "DHCP", [80] = "HTTP", [110] = "POP3",
        [123] = "NTP", [135] = "RPC", [137] = "NetBIOS", [138] = "NetBIOS", [139] = "SMB",
        [143] = "IMAP", [161] = "SNMP", [389] = "LDAP", [443] = "HTTPS", [445] = "SMB",
        [465] = "SMTPS", [514] = "Syslog", [554] = "RTSP", [587] = "SMTP", [636] = "LDAPS",
        [853] = "DoT", [993] = "IMAPS", [995] = "POP3S", [1433] = "MSSQL", [1883] = "MQTT",
        [3306] = "MySQL", [3389] = "RDP", [5000] = "HTTP-Alt", [5353] = "mDNS", [5355] = "LLMNR",
        [5432] = "PostgreSQL", [5900] = "VNC", [6379] = "Redis", [8000] = "HTTP-Alt",
        [8080] = "HTTP-Proxy", [8443] = "HTTPS-Alt", [8888] = "HTTP-Alt", [9000] = "HTTP-Alt",
        [9100] = "Printer", [27017] = "MongoDB"
    };

    private readonly GeoIpService _geoIp;
    private readonly AlertManagerService _alerts;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _samplerTask;
    private readonly object _historySync = new();
    private readonly Queue<BandwidthSample> _history = new(60);
    private readonly Dictionary<string, (long Recv, long Sent, DateTime Ts)> _prevNicBytes = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (string Host, DateTime Exp)> _rdnsCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte> _rdnsInFlight = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _rdnsSlots = new(8);
    private volatile bool _disposed;
    private HashSet<string> _prevConnectionKeys = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<NetworkInterfaceStats> _latestInterfaces = [];
    private double _currentDownBps;
    private double _currentUpBps;
    private long _totalRecv;
    private long _totalSent;

    public TrafficMonitorService(GeoIpService geoIp, AlertManagerService alerts)
    {
        _geoIp = geoIp;
        _alerts = alerts;
        SampleInterfacesOnce();
        _samplerTask = Task.Run(() => SampleLoopAsync(_cts.Token));
    }

    public (double DownBps, double UpBps, long TotalRecv, long TotalSent) GetLiveRates()
    {
        lock (_historySync)
            return (_currentDownBps, _currentUpBps, _totalRecv, _totalSent);
    }

    public IReadOnlyList<BandwidthSample> GetHistory()
    {
        lock (_historySync)
            return _history.ToArray();
    }

    public IReadOnlyList<NetworkInterfaceStats> GetInterfaces()
    {
        lock (_historySync)
            return _latestInterfaces;
    }

    public TrafficSnapshot CaptureSnapshot()
    {
        var rawSockets = IpHelperNative.GetAllConnections();
        var procCache = new Dictionary<int, (string Name, string Exe, double MemMb, PublisherInfo Pub)>();
        var connections = new List<NetworkConnectionInfo>(rawSockets.Count);
        var currentKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var appsMap = new Dictionary<string, AppTrafficSummary>(StringComparer.OrdinalIgnoreCase);

        foreach (var s in rawSockets)
        {
            if (!procCache.TryGetValue(s.Pid, out var pInfo))
            {
                pInfo = ReadProcessInfo(s.Pid);
                procCache[s.Pid] = pInfo;
            }

            var scope = ClassifyIpScope(s.RemoteIp, s.State);
            var service = ResolveServiceName(s.RemotePort > 0 ? s.RemotePort : s.LocalPort);
            var rdns = scope is "Internet" or "Lan" ? LookupReverseDns(s.RemoteIp) : string.Empty;
            var geo = scope == "Internet" ? _geoIp.Lookup(s.RemoteIp) : null;
            var key = $"{s.Protocol}|{s.LocalIp}:{s.LocalPort}|{s.RemoteIp}:{s.RemotePort}|{s.Pid}";
            currentKeys.Add(key);

            var conn = new NetworkConnectionInfo
            {
                Key = key,
                Pid = s.Pid,
                ProcessName = pInfo.Name,
                ExePath = pInfo.Exe,
                Publisher = pInfo.Pub,
                Protocol = s.Protocol,
                Scope = scope,
                LocalIp = s.LocalIp,
                LocalPort = s.LocalPort,
                RemoteIp = s.RemoteIp,
                RemotePort = s.RemotePort,
                RemoteHost = rdns,
                ServiceName = service,
                State = s.State,
                GeoIp = geo,
                IsNew = _prevConnectionKeys.Count > 0 && !_prevConnectionKeys.Contains(key)
            };
            connections.Add(conn);

            var appKey = !string.IsNullOrWhiteSpace(pInfo.Exe) ? pInfo.Exe : pInfo.Name;
            if (!appsMap.TryGetValue(appKey, out var app))
            {
                app = new AppTrafficSummary
                {
                    Key = appKey,
                    ProcessName = pInfo.Name,
                    ExePath = pInfo.Exe,
                    Publisher = pInfo.Pub
                };
                appsMap[appKey] = app;
            }

            if (!app.Pids.Contains(s.Pid))
            {
                app.Pids.Add(s.Pid);
                app.MemoryMb += pInfo.MemMb;
            }

            switch (scope)
            {
                case "Internet": app.InternetCount++; break;
                case "Lan": app.LanCount++; break;
                case "Listening": app.ListeningCount++; break;
                default: app.LoopbackCount++; break;
            }

            if (s.State == "ESTABLISHED") app.EstablishedCount++;
            if (!string.IsNullOrWhiteSpace(service) && app.Services.Count < 6 && !app.Services.Contains(service))
                app.Services.Add(service);

            var hostLabel = !string.IsNullOrWhiteSpace(rdns) ? rdns : s.RemoteIp;
            if (!string.IsNullOrWhiteSpace(hostLabel) && scope is "Internet" or "Lan" &&
                app.RemoteHosts.Count < 6 && !app.RemoteHosts.Contains(hostLabel))
            {
                app.RemoteHosts.Add(hostLabel);
            }
        }

        _prevConnectionKeys = currentKeys;

        var sortedApps = appsMap.Values
            .OrderByDescending(a => a.InternetCount)
            .ThenByDescending(a => a.EstablishedCount)
            .ThenByDescending(a => a.TotalConnections)
            .ToList();

        var sortedConns = connections
            .OrderBy(c => ScopeRank(c.Scope))
            .ThenBy(c => StateRank(c.State))
            .ThenBy(c => c.ProcessName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        _alerts.ObserveApps(sortedApps);

        var (down, up, totRecv, totSent) = GetLiveRates();
        return new TrafficSnapshot
        {
            Timestamp = DateTime.Now,
            DownloadBps = down,
            UploadBps = up,
            TotalReceived = totRecv,
            TotalSent = totSent,
            InternetConnections = sortedConns.Count(c => c.Scope == "Internet"),
            LanConnections = sortedConns.Count(c => c.Scope == "Lan"),
            ListeningConnections = sortedConns.Count(c => c.Scope == "Listening"),
            EstablishedConnections = sortedConns.Count(c => c.State == "ESTABLISHED"),
            TotalConnections = sortedConns.Count,
            History = GetHistory(),
            Apps = sortedApps,
            Connections = sortedConns,
            Interfaces = GetInterfaces()
        };
    }

    public static string ClassifyIpScope(string? remoteIp, string state)
    {
        if (string.IsNullOrWhiteSpace(remoteIp) || state == "LISTEN" ||
            remoteIp is "0.0.0.0" or "::" or "*")
        {
            return "Listening";
        }

        if (!IPAddress.TryParse(remoteIp, out var addr))
            return "Internet";

        if (IPAddress.IsLoopback(addr))
            return "Loopback";

        return GeoIpService.IsPublicIp(remoteIp) ? "Internet" : "Lan";
    }

    public static (bool Success, string Message) TerminateProcess(int pid)
    {
        if (pid <= 4 || pid == Environment.ProcessId)
            return (false, "Protected system or self process cannot be terminated.");
        try
        {
            using var proc = Process.GetProcessById(pid);
            proc.Kill();
            return (true, $"Process {pid} terminated.");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public static void RevealInExplorer(string? exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath)) return;
        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"/select,\"{Path.GetFullPath(exePath)}\"",
            UseShellExecute = true
        });
    }

    public static void ExportConnectionsCsv(string filePath, IEnumerable<NetworkConnectionInfo> connections)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Process,PID,Publisher,Signed,Protocol,Scope,Local,Remote,Service,Host,GeoIP,State,Path");
        foreach (var c in connections)
        {
            sb.AppendLine(string.Join(",",
                CsvEscape(c.ProcessName),
                c.Pid,
                CsvEscape(c.Publisher.DisplayPublisher),
                c.Publisher.IsSigned ? "Yes" : "No",
                c.Protocol,
                c.Scope,
                CsvEscape(c.LocalEndpoint),
                CsvEscape(c.RemoteEndpoint),
                CsvEscape(c.ServiceName),
                CsvEscape(c.RemoteHost),
                CsvEscape(c.GeoSummary),
                c.State,
                CsvEscape(c.ExePath)));
        }
        File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    public static void ExportConnectionsJson(string filePath, IEnumerable<NetworkConnectionInfo> connections)
    {
        var json = JsonSerializer.Serialize(connections, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(filePath, json, Encoding.UTF8);
    }

    private async Task SampleLoopAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
                SampleInterfacesOnce();
        }
        catch (OperationCanceledException) { }
    }

    private void SampleInterfacesOnce()
    {
        try
        {
            var now = DateTime.UtcNow;
            var nics = NetworkInterface.GetAllNetworkInterfaces();
            var list = new List<NetworkInterfaceStats>(nics.Length);
            var activeNicIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long aggRecv = 0;
            long aggSent = 0;
            double globalDown = 0;
            double globalUp = 0;

            foreach (var nic in nics)
            {
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                activeNicIds.Add(nic.Id);
                try
                {
                    var stats = nic.GetIPStatistics();
                    var ipProps = nic.GetIPProperties();
                    var ipv4 = ipProps.UnicastAddresses
                        .FirstOrDefault(u => u.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)?.Address.ToString() ?? "";
                    var ipv6 = ipProps.UnicastAddresses
                        .FirstOrDefault(u => u.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)?.Address.ToString() ?? "";
                    var macBytes = nic.GetPhysicalAddress().GetAddressBytes();
                    var mac = macBytes.Length == 6 ? string.Join(":", macBytes.Select(b => b.ToString("X2"))) : "";

                    double downBps = 0, upBps = 0;
                    if (_prevNicBytes.TryGetValue(nic.Id, out var prev))
                    {
                        var dt = Math.Max(0.2, (now - prev.Ts).TotalSeconds);
                        downBps = Math.Max(0, (stats.BytesReceived - prev.Recv) / dt);
                        upBps = Math.Max(0, (stats.BytesSent - prev.Sent) / dt);
                    }
                    _prevNicBytes[nic.Id] = (stats.BytesReceived, stats.BytesSent, now);

                    if (nic.OperationalStatus == OperationalStatus.Up)
                    {
                        aggRecv += stats.BytesReceived;
                        aggSent += stats.BytesSent;
                        globalDown += downBps;
                        globalUp += upBps;
                    }

                    list.Add(new NetworkInterfaceStats
                    {
                        Id = nic.Id,
                        Name = nic.Name,
                        Description = nic.Description,
                        IsUp = nic.OperationalStatus == OperationalStatus.Up,
                        IPv4 = ipv4,
                        IPv6 = ipv6,
                        MacAddress = mac,
                        DownloadBps = downBps,
                        UploadBps = upBps,
                        TotalReceived = stats.BytesReceived,
                        TotalSent = stats.BytesSent,
                        SpeedMbps = nic.Speed > 0 ? nic.Speed / 1_000_000 : 0,
                        ErrorsIn = stats.IncomingPacketsWithErrors,
                        ErrorsOut = stats.OutgoingPacketsWithErrors
                    });
                }
                catch { /* skip problematic virtual adapter */ }
            }

            // Clean up removed NICs from _prevNicBytes
            if (_prevNicBytes.Count > activeNicIds.Count)
            {
                var staleIds = _prevNicBytes.Keys.Where(id => !activeNicIds.Contains(id)).ToList();
                foreach (var id in staleIds)
                    _prevNicBytes.Remove(id);
            }

            lock (_historySync)
            {
                _currentDownBps = globalDown;
                _currentUpBps = globalUp;
                _totalRecv = aggRecv;
                _totalSent = aggSent;
                _latestInterfaces = list.OrderByDescending(i => i.IsUp).ThenByDescending(i => i.DownloadBps + i.UploadBps).ToList();
                if (_history.Count >= 60) _history.Dequeue();
                _history.Enqueue(new BandwidthSample(DateTime.Now, globalDown, globalUp));
            }
        }
        catch { /* ignore transient NIC query error */ }
    }

    private (string Name, string Exe, double MemMb, PublisherInfo Pub) ReadProcessInfo(int pid)
    {
        if (pid == 0) return ("System Idle Process", "", 0, AuthenticodeNative.Inspect(null, "System Idle Process", 0));
        if (pid == 4) return ("System", "", 0, AuthenticodeNative.Inspect(null, "System", 4));

        string name = $"PID {pid}";
        string exe = string.Empty;
        double memMb = 0;
        try
        {
            using var proc = Process.GetProcessById(pid);
            name = proc.ProcessName + ".exe";
            memMb = proc.WorkingSet64 / (1024.0 * 1024.0);
            try { exe = proc.MainModule?.FileName ?? string.Empty; } catch { }
        }
        catch { }

        var pub = AuthenticodeNative.Inspect(exe, name, pid);
        return (name, exe, memMb, pub);
    }

    private string LookupReverseDns(string ip)
    {
        if (_disposed || string.IsNullOrWhiteSpace(ip)) return string.Empty;
        if (_rdnsCache.TryGetValue(ip, out var cached) && cached.Exp > DateTime.UtcNow)
            return cached.Host;

        if (_rdnsInFlight.TryAdd(ip, 0))
        {
            var token = _cts.Token;
            _ = Task.Run(async () =>
            {
                var acquired = false;
                try
                {
                    if (_disposed || token.IsCancellationRequested) return;
                    await _rdnsSlots.WaitAsync(token).ConfigureAwait(false);
                    acquired = true;
                    var entry = await Dns.GetHostEntryAsync(ip).WaitAsync(TimeSpan.FromSeconds(2), token).ConfigureAwait(false);
                    var host = entry.HostName == ip ? string.Empty : entry.HostName;
                    _rdnsCache[ip] = (host, DateTime.UtcNow.AddMinutes(10));
                }
                catch (ObjectDisposedException)
                {
                    // Shutting down
                }
                catch (OperationCanceledException)
                {
                    // Shutting down
                }
                catch
                {
                    _rdnsCache[ip] = (string.Empty, DateTime.UtcNow.AddMinutes(5));
                }
                finally
                {
                    _rdnsInFlight.TryRemove(ip, out _);
                    if (acquired)
                    {
                        try { _rdnsSlots.Release(); } catch (ObjectDisposedException) { }
                    }
                }
            });
        }
        return string.Empty;
    }

    private static string ResolveServiceName(int port) =>
        WellKnownPorts.TryGetValue(port, out var name) ? name : string.Empty;

    private static int ScopeRank(string scope) => scope switch
    {
        "Internet" => 0,
        "Lan" => 1,
        "Loopback" => 2,
        _ => 3
    };

    private static int StateRank(string state) => state switch
    {
        "ESTABLISHED" => 0,
        "SYN_SENT" => 1,
        "CLOSE_WAIT" => 2,
        "TIME_WAIT" => 3,
        "LISTEN" => 4,
        _ => 5
    };

    public static string EscapeCsvCell(string? val)
    {
        if (string.IsNullOrEmpty(val)) return "";
        if (val[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
            val = "'" + val;
        if (val.Contains(',') || val.Contains('"') || val.Contains('\n') || val.Contains('\r'))
            return "\"" + val.Replace("\"", "\"\"") + "\"";
        return val;
    }

    private static string CsvEscape(string? val) => EscapeCsvCell(val);

    public void Dispose()
    {
        _disposed = true;
        _cts.Cancel();
        try { _samplerTask.Wait(300); } catch { }
        _cts.Dispose();
        _rdnsSlots.Dispose();
    }
}
