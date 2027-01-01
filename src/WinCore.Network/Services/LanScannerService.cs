using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using WinCore.Network.Models;
using WinCore.Network.Native;
using WinCore.Shared;

namespace WinCore.Network.Services;

public sealed partial class LanScannerService
{
    public static readonly int[] CommonLanPorts =
    [
        21, 22, 23, 53, 80, 135, 139, 443, 445, 554, 1433, 1883,
        3000, 3306, 3389, 5000, 5432, 5900, 6379, 8000, 8080, 8443, 8888, 9000, 9100
    ];

    private static readonly HashSet<int> HttpPorts = [80, 81, 3000, 5000, 8000, 8008, 8080, 8081, 8888, 9000];
    private static readonly HashSet<int> HttpsPorts = [443, 8443, 9443];
    private static readonly HashSet<int> BannerPorts = [21, 22, 23, 25, 110, 143, 5900];

    public static LanNetworkInfo GetLocalNetworkInfo()
    {
        string localIp = "192.168.1.100";
        try
        {
            using var sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            sock.Connect("8.8.8.8", 80);
            if (sock.LocalEndPoint is IPEndPoint ep)
                localIp = ep.Address.ToString();
        }
        catch { }

        string mask = "255.255.255.0";
        string gateway = string.Empty;
        string mac = string.Empty;
        string nicName = string.Empty;

        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up) continue;
            var props = nic.GetIPProperties();
            var match = props.UnicastAddresses.FirstOrDefault(u =>
                u.Address.AddressFamily == AddressFamily.InterNetwork &&
                u.Address.ToString() == localIp);
            if (match is null) continue;

            mask = match.IPv4Mask?.ToString() ?? "255.255.255.0";
            gateway = props.GatewayAddresses
                .FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString() ?? "";
            var macBytes = nic.GetPhysicalAddress().GetAddressBytes();
            if (macBytes.Length == 6)
                mac = string.Join(":", macBytes.Select(b => b.ToString("X2")));
            nicName = nic.Name;
            break;
        }

        int prefixLen = Math.Max(24, MaskToPrefixLength(mask));
        var netBase = ComputeNetworkBase(localIp, prefixLen);
        return new LanNetworkInfo
        {
            LocalIp = localIp,
            SubnetMask = mask,
            Cidr = $"{netBase}/{prefixLen}",
            GatewayIp = gateway,
            LocalMac = mac,
            InterfaceName = nicName
        };
    }

    public static List<int> ParsePortSpec(string spec)
    {
        if (string.IsNullOrWhiteSpace(spec) || spec.Equals("common", StringComparison.OrdinalIgnoreCase))
            return [.. CommonLanPorts];
        if (spec.Equals("top1024", StringComparison.OrdinalIgnoreCase))
            return Enumerable.Range(1, 1024).ToList();

        var ports = new SortedSet<int>();
        foreach (var part in spec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (part.Contains('-'))
            {
                var bounds = part.Split('-', 2);
                if (int.TryParse(bounds[0], out int start) && int.TryParse(bounds[1], out int end))
                {
                    start = Math.Clamp(start, 1, 65535);
                    end = Math.Clamp(end, 1, 65535);
                    if (start > end) (start, end) = (end, start);
                    for (int p = start; p <= end && ports.Count < 2048; p++)
                        ports.Add(p);
                }
            }
            else if (int.TryParse(part, out int single) && single is >= 1 and <= 65535)
            {
                ports.Add(single);
            }

            if (ports.Count >= 2048) break;
        }
        return ports.ToList();
    }

    public async Task<(LanNetworkInfo Network, List<LanDevice> Devices)> ScanSubnetAsync(
        string? customCidr,
        IProgress<LanScanProgress>? progress = null,
        CancellationToken ct = default)
    {
        progress?.Report(new LanScanProgress(5, "detecting", LocalizationService.T("Yerel ağ algılanıyor...", "Detecting local network...")));
        var netInfo = GetLocalNetworkInfo();
        var cidr = string.IsNullOrWhiteSpace(customCidr) ? netInfo.Cidr : customCidr.Trim();
        var hosts = EnumerateCidrHosts(cidr);
        if (hosts.Count == 0 || hosts.Count > 512)
            throw new ArgumentException(LocalizationService.T("Geçersiz alt ağ veya 512 cihaz sınırı aşıldı (/23 - /30 kullanın).", "Invalid subnet or >512 hosts (use /23 to /30)."));

        var aliveRtt = new ConcurrentDictionary<string, double?>();
        var macs = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(netInfo.LocalIp))
        {
            aliveRtt[netInfo.LocalIp] = 0;
            if (!string.IsNullOrWhiteSpace(netInfo.LocalMac)) macs[netInfo.LocalIp] = netInfo.LocalMac;
        }
        if (!string.IsNullOrWhiteSpace(netInfo.GatewayIp))
            aliveRtt.TryAdd(netInfo.GatewayIp, null);

        // Stage 1: Parallel native Ping + bounded SendARP
        int done = 0;
        using var pingGate = new SemaphoreSlim(64);
        using var arpGate = new SemaphoreSlim(16);
        var pingTasks = hosts.Select(async ip =>
        {
            await pingGate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                ct.ThrowIfCancellationRequested();
                using var ping = new Ping();
                try
                {
                    var reply = await ping.SendPingAsync(ip, 250).ConfigureAwait(false);
                    if (reply.Status == IPStatus.Success)
                        aliveRtt[ip] = reply.RoundtripTime;
                }
                catch { }

                await arpGate.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    if (!ct.IsCancellationRequested)
                    {
                        var arpMac = await Task.Run(() =>
                        {
                            ct.ThrowIfCancellationRequested();
                            return IpHelperNative.ResolveMacViaSendArp(ip);
                        }, ct).ConfigureAwait(false);
                        if (!string.IsNullOrWhiteSpace(arpMac))
                        {
                            macs[ip] = arpMac;
                            aliveRtt.TryAdd(ip, null);
                        }
                    }
                }
                finally
                {
                    arpGate.Release();
                }
            }
            finally
            {
                var c = Interlocked.Increment(ref done);
                if (c % 16 == 0 || c == hosts.Count)
                {
                    int pct = 10 + (int)(45.0 * c / hosts.Count);
                    progress?.Report(new LanScanProgress(pct, "pinging",
                        LocalizationService.Format("Cihazlar taranıyor ({0}/{1})...", "Scanning hosts ({0}/{1})...", c, hosts.Count)));
                }
                pingGate.Release();
            }
        });
        await Task.WhenAll(pingTasks).ConfigureAwait(false);

        // Stage 2: Merge OS ARP table
        var arpTable = IpHelperNative.GetArpTable();
        var hostSet = new HashSet<string>(hosts, StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in arpTable)
        {
            if (hostSet.Contains(kvp.Key))
            {
                macs.TryAdd(kvp.Key, kvp.Value);
                aliveRtt.TryAdd(kvp.Key, null);
            }
        }

        // Stage 3: Inspect discovered devices (reverse DNS, OUI, common ports)
        var discoveredIps = aliveRtt.Keys.ToList();
        var devices = new ConcurrentBag<LanDevice>();
        int inspected = 0;
        using var devGate = new SemaphoreSlim(12);

        var inspectTasks = discoveredIps.Select(async ip =>
        {
            await devGate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                macs.TryGetValue(ip, out var mac);
                var vendor = OuiDatabase.LookupVendor(mac);
                string hostname = string.Empty;
                try
                {
                    var dnsTask = Dns.GetHostEntryAsync(ip);
                    if (await Task.WhenAny(dnsTask, Task.Delay(500, ct)).ConfigureAwait(false) == dnsTask)
                    {
                        var host = (await dnsTask.ConfigureAwait(false)).HostName;
                        if (!string.Equals(host, ip, StringComparison.OrdinalIgnoreCase))
                            hostname = host;
                    }
                }
                catch { }

                var openPorts = await ScanHostPortsAsync(ip, "common", ct).ConfigureAwait(false);
                bool isGateway = string.Equals(ip, netInfo.GatewayIp, StringComparison.OrdinalIgnoreCase);
                bool isSelf = string.Equals(ip, netInfo.LocalIp, StringComparison.OrdinalIgnoreCase);

                devices.Add(new LanDevice
                {
                    Ip = ip,
                    Hostname = hostname,
                    Mac = mac ?? string.Empty,
                    Vendor = vendor,
                    RttMs = aliveRtt[ip],
                    IsGateway = isGateway,
                    IsThisPc = isSelf,
                    DeviceType = ClassifyDeviceType(isGateway, isSelf, openPorts),
                    OpenPorts = openPorts
                });
            }
            finally
            {
                var c = Interlocked.Increment(ref inspected);
                int pct = 58 + (int)(40.0 * c / Math.Max(1, discoveredIps.Count));
                progress?.Report(new LanScanProgress(pct, "arp_ports",
                    LocalizationService.Format("Portlar ve servisler inceleniyor ({0}/{1})...", "Inspecting ports & services ({0}/{1})...", c, discoveredIps.Count)));
                devGate.Release();
            }
        });
        await Task.WhenAll(inspectTasks).ConfigureAwait(false);

        var sorted = devices
            .OrderByDescending(d => d.IsGateway)
            .ThenByDescending(d => d.IsThisPc)
            .ThenBy(d => IpToUInt(d.Ip))
            .ToList();

        progress?.Report(new LanScanProgress(100, "done",
            LocalizationService.Format("{0} cihaz bulundu.", "Found {0} devices.", sorted.Count)));
        return (netInfo, sorted);
    }

    public async Task<List<OpenPortInfo>> ScanHostPortsAsync(string ip, string portModeOrSpec, CancellationToken ct = default)
    {
        if (!IPAddress.TryParse(ip, out var addr) || GeoIpService.IsPublicIp(ip))
            throw new ArgumentException("Only local/private IPv4 hosts can be scanned.");

        var ports = ParsePortSpec(portModeOrSpec);
        var found = new ConcurrentBag<OpenPortInfo>();
        using var gate = new SemaphoreSlim(40);

        var tasks = ports.Select(async port =>
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                using var tcp = new TcpClient();
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeoutCts.CancelAfter(350);
                try
                {
                    await tcp.ConnectAsync(addr, port, timeoutCts.Token).ConfigureAwait(false);
                }
                catch
                {
                    return;
                }

                var banner = await GrabBannerAsync(ip, port, ct).ConfigureAwait(false);
                found.Add(new OpenPortInfo
                {
                    Port = port,
                    Service = MapLanPortService(port),
                    Banner = banner,
                    ActionType = MapPortAction(port)
                });
            }
            finally
            {
                gate.Release();
            }
        });

        await Task.WhenAll(tasks).ConfigureAwait(false);
        return found.OrderBy(p => p.Port).ToList();
    }

    public static void LaunchNativeService(string actionType, string ip, int port, string? username = null)
    {
        if (!IPAddress.TryParse(ip, out var parsed) || GeoIpService.IsPublicIp(ip))
            throw new ArgumentException("Only local/private hosts are supported.");

        var uriHost = parsed.AddressFamily == AddressFamily.InterNetworkV6 ? $"[{parsed}]" : parsed.ToString();
        var cleanUser = string.IsNullOrWhiteSpace(username)
            ? string.Empty
            : Regex.Replace(username.Trim(), "[^a-zA-Z0-9._-]", "");

        switch (actionType.ToLowerInvariant())
        {
            case "http":
                Process.Start(new ProcessStartInfo($"http://{uriHost}{(port == 80 ? "" : ":" + port)}") { UseShellExecute = true });
                break;
            case "https":
                Process.Start(new ProcessStartInfo($"https://{uriHost}{(port == 443 ? "" : ":" + port)}") { UseShellExecute = true });
                break;
            case "smb":
                Process.Start(new ProcessStartInfo("explorer.exe", $@"\\{parsed}") { UseShellExecute = true });
                break;
            case "rdp":
                Process.Start(new ProcessStartInfo("mstsc.exe", $"/v:{uriHost}{(port == 3389 ? "" : ":" + port)}") { UseShellExecute = true });
                break;
            case "ftp":
                Process.Start(new ProcessStartInfo("explorer.exe", $"ftp://{uriHost}{(port == 21 ? "" : ":" + port)}") { UseShellExecute = true });
                break;
            case "ssh":
                var target = string.IsNullOrEmpty(cleanUser) ? parsed.ToString() : $"{cleanUser}@{parsed}";
                var portArg = port == 22 ? "" : $"-p {port} ";
                Process.Start(new ProcessStartInfo("powershell.exe", $"-NoExit -Command \"ssh {portArg}{target}\"") { UseShellExecute = true });
                break;
        }
    }

    private static string CsvEsc(string? s)
    {
        var val = s ?? string.Empty;
        if (val.Length > 0 && (val[0] is '=' or '+' or '-' or '@' or '\t' or '\r'))
            val = "'" + val;
        return val.Replace("\"", "\"\"");
    }

    public static void ExportLanCsv(string filePath, IEnumerable<LanDevice> devices)
    {
        var sb = new StringBuilder();
        sb.AppendLine("IP,Hostname,MAC,Vendor,RTT_ms,Type,OpenPorts");
        foreach (var d in devices)
        {
            var ports = string.Join("; ", d.OpenPorts.Select(p => $"{p.Port}/{p.Service}"));
            sb.AppendLine($"\"{CsvEsc(d.Ip)}\",\"{CsvEsc(d.Hostname)}\",\"{CsvEsc(d.Mac)}\",\"{CsvEsc(d.Vendor)}\",\"{CsvEsc(d.RttText)}\",\"{CsvEsc(d.DeviceType)}\",\"{CsvEsc(ports)}\"");
        }
        File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(true));
    }

    public static void ExportLanJson(string filePath, IEnumerable<LanDevice> devices)
    {
        var json = JsonSerializer.Serialize(devices, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(filePath, json, Encoding.UTF8);
    }

    private static async Task<string> GrabBannerAsync(string ip, int port, CancellationToken ct)
    {
        if (!HttpPorts.Contains(port) && !HttpsPorts.Contains(port) && !BannerPorts.Contains(port))
            return string.Empty;

        try
        {
            using var tcp = new TcpClient();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(600);
            await tcp.ConnectAsync(ip, port, cts.Token).ConfigureAwait(false);
            Stream stream = tcp.GetStream();
            SslStream? ssl = null;
            try
            {
                if (HttpsPorts.Contains(port))
                {
                    ssl = new SslStream(stream, false, (_, _, _, _) => true);
                    await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = ip }, cts.Token).ConfigureAwait(false);
                    stream = ssl;
                }

                if (HttpPorts.Contains(port) || HttpsPorts.Contains(port))
            {
                var req = Encoding.ASCII.GetBytes($"GET / HTTP/1.0\r\nHost: {ip}\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(req, cts.Token).ConfigureAwait(false);
                var buf = new byte[4096];
                int read = await stream.ReadAsync(buf, cts.Token).ConfigureAwait(false);
                var text = Encoding.UTF8.GetString(buf, 0, read);
                var titleMatch = TitleRegex().Match(text);
                if (titleMatch.Success)
                    return Truncate(Regex.Replace(titleMatch.Groups[1].Value, @"\s+", " ").Trim(), 64);
                var srvMatch = ServerHeaderRegex().Match(text);
                if (srvMatch.Success)
                    return Truncate(srvMatch.Groups[1].Value.Trim(), 64);
                return string.Empty;
            }
            else
            {
                var buf = new byte[256];
                int read = await stream.ReadAsync(buf, cts.Token).ConfigureAwait(false);
                var line = Encoding.ASCII.GetString(buf, 0, read).Split('\n').FirstOrDefault()?.Trim() ?? "";
                return Truncate(line, 64);
            }
            }
            finally
            {
                ssl?.Dispose();
            }
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string ClassifyDeviceType(bool isGateway, bool isSelf, List<OpenPortInfo> ports)
    {
        if (isGateway) return "router";
        if (isSelf) return "this_pc";
        var set = ports.Select(p => p.Port).ToHashSet();
        if (set.Contains(9100)) return "printer";
        if (set.Contains(554)) return "camera";
        if (set.Contains(3389) || set.Contains(445) || set.Contains(135)) return "computer";
        if (set.Contains(22) || set.Contains(80) || set.Contains(443)) return "server";
        return "device";
    }

    private static string MapLanPortService(int port) => port switch
    {
        21 => "FTP", 22 => "SSH", 23 => "Telnet", 53 => "DNS", 80 => "HTTP",
        135 => "RPC", 139 => "NetBIOS", 443 => "HTTPS", 445 => "SMB", 554 => "RTSP",
        1433 => "MSSQL", 1883 => "MQTT", 3000 => "Web", 3306 => "MySQL", 3389 => "RDP",
        5000 => "Web", 5432 => "PostgreSQL", 5900 => "VNC", 6379 => "Redis",
        8000 => "HTTP", 8080 => "HTTP-Alt", 8443 => "HTTPS-Alt", 8888 => "HTTP", 9000 => "Web",
        9100 => "Printer", _ => $"TCP/{port}"
    };

    private static string MapPortAction(int port) => port switch
    {
        80 or 81 or 3000 or 5000 or 8000 or 8008 or 8080 or 8081 or 8888 or 9000 => "http",
        443 or 8443 or 9443 => "https",
        445 => "smb",
        3389 => "rdp",
        22 => "ssh",
        21 => "ftp",
        _ => "copy"
    };

    private static List<string> EnumerateCidrHosts(string cidr)
    {
        var parts = cidr.Split('/');
        if (parts.Length != 2 || !IPAddress.TryParse(parts[0], out var ip) ||
            ip.AddressFamily != AddressFamily.InterNetwork ||
            !int.TryParse(parts[1], out int prefix) || prefix is < 23 or > 30)
        {
            return [];
        }

        uint ipVal = IpToUInt(ip.ToString());
        uint mask = prefix == 0 ? 0 : 0xFFFFFFFFu << (32 - prefix);
        uint network = ipVal & mask;
        uint broadcast = network | ~mask;

        var hosts = new List<string>();
        for (uint curr = network + 1; curr < broadcast; curr++)
            hosts.Add(UIntToIp(curr));
        return hosts;
    }

    private static int MaskToPrefixLength(string mask)
    {
        if (!IPAddress.TryParse(mask, out var addr)) return 24;
        uint m = IpToUInt(addr.ToString());
        int bits = 0;
        while ((m & 0x80000000u) != 0)
        {
            bits++;
            m <<= 1;
        }
        return bits is >= 8 and <= 30 ? bits : 24;
    }

    private static string ComputeNetworkBase(string ip, int prefix)
    {
        uint ipVal = IpToUInt(ip);
        uint mask = 0xFFFFFFFFu << (32 - prefix);
        return UIntToIp(ipVal & mask);
    }

    private static uint IpToUInt(string ip)
    {
        var b = IPAddress.Parse(ip).GetAddressBytes();
        return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
    }

    private static string UIntToIp(uint val) =>
        $"{(val >> 24) & 0xFF}.{(val >> 16) & 0xFF}.{(val >> 8) & 0xFF}.{val & 0xFF}";

    private static string Truncate(string s, int max) =>
        s.Length <= max ? s : s[..max] + "...";

    [GeneratedRegex(@"<title[^>]*>([^<]+)</title>", RegexOptions.IgnoreCase)]
    private static partial Regex TitleRegex();

    [GeneratedRegex(@"^Server:\s*(.+)$", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex ServerHeaderRegex();
}
