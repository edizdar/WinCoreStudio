using WinCore.Shared;

namespace WinCore.Network.Models;

public sealed record BandwidthSample(DateTime Timestamp, double DownloadBps, double UploadBps);

public sealed class PublisherInfo
{
    public string Company { get; init; } = string.Empty;
    public string Product { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Version { get; init; } = string.Empty;
    public string Signer { get; init; } = string.Empty;
    public bool IsSigned { get; init; }
    public string VerificationSource { get; init; } = "Unsigned"; // Embedded | Catalog | System | Unsigned

    public string DisplayPublisher =>
        !string.IsNullOrWhiteSpace(Signer) ? Signer :
        !string.IsNullOrWhiteSpace(Company) ? Company :
        LocalizationService.T("Bilinmeyen", "Unknown");
}

public sealed class GeoIpInfo
{
    public string Ip { get; init; } = string.Empty;
    public string Country { get; init; } = string.Empty;
    public string CountryCode { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
    public string Isp { get; init; } = string.Empty;
    public string Org { get; init; } = string.Empty;

    public string DisplaySummary =>
        string.IsNullOrWhiteSpace(CountryCode)
            ? string.Empty
            : string.IsNullOrWhiteSpace(Isp)
                ? $"[{CountryCode}] {Country}"
                : $"[{CountryCode}] {Country} · {Isp}";
}

public sealed class NetworkConnectionInfo
{
    public string Key { get; init; } = string.Empty;
    public int Pid { get; init; }
    public string ProcessName { get; init; } = string.Empty;
    public string ExePath { get; init; } = string.Empty;
    public PublisherInfo Publisher { get; init; } = new();
    public string Protocol { get; init; } = "TCP";
    public string Scope { get; init; } = "Internet"; // Internet | Lan | Loopback | Listening
    public string LocalIp { get; init; } = string.Empty;
    public int LocalPort { get; init; }
    public string RemoteIp { get; init; } = string.Empty;
    public int RemotePort { get; init; }
    public string RemoteHost { get; init; } = string.Empty;
    public string ServiceName { get; init; } = string.Empty;
    public string State { get; init; } = string.Empty;
    public GeoIpInfo? GeoIp { get; init; }
    public bool IsNew { get; set; }

    public string LocalEndpoint => $"{LocalIp}:{LocalPort}";
    public string RemoteEndpoint => string.IsNullOrWhiteSpace(RemoteIp) || RemotePort == 0 ? "—" : $"{RemoteIp}:{RemotePort}";
    public string GeoSummary => GeoIp?.DisplaySummary ?? string.Empty;
    public bool CanKillTcp => Protocol == "TCP" && State == "ESTABLISHED" && !RemoteIp.Contains(':');
    public bool CanBlockIp => !string.IsNullOrWhiteSpace(RemoteIp) && Scope is "Internet" or "Lan";
}

public sealed class AppTrafficSummary
{
    public string Key { get; init; } = string.Empty;
    public string ProcessName { get; init; } = string.Empty;
    public string ExePath { get; init; } = string.Empty;
    public List<int> Pids { get; init; } = [];
    public PublisherInfo Publisher { get; init; } = new();
    public int InternetCount { get; set; }
    public int LanCount { get; set; }
    public int ListeningCount { get; set; }
    public int LoopbackCount { get; set; }
    public int EstablishedCount { get; set; }
    public int TotalConnections => InternetCount + LanCount + ListeningCount + LoopbackCount;
    public double MemoryMb { get; set; }
    public double IoBps { get; set; }
    public List<string> RemoteHosts { get; init; } = [];
    public List<string> Services { get; init; } = [];

    public string ServicesSummary => string.Join(", ", Services.Take(5));
    public string HostsSummary => string.Join(", ", RemoteHosts.Take(4));
    public string MemoryDisplay => $"{MemoryMb:0.#} MB";
    public string IoDisplay => ByteFormatter.FormatSpeed(IoBps);
    public string PidsText => string.Join(", ", Pids);
    public bool CanBlockApp => !string.IsNullOrWhiteSpace(ExePath) && File.Exists(ExePath);
}

public sealed class NetworkInterfaceStats
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public bool IsUp { get; init; }
    public string IPv4 { get; init; } = string.Empty;
    public string IPv6 { get; init; } = string.Empty;
    public string MacAddress { get; init; } = string.Empty;
    public double DownloadBps { get; init; }
    public double UploadBps { get; init; }
    public long TotalReceived { get; init; }
    public long TotalSent { get; init; }
    public long SpeedMbps { get; init; }
    public long ErrorsIn { get; init; }
    public long ErrorsOut { get; init; }

    public string DownloadSpeedText => ByteFormatter.FormatSpeed(DownloadBps);
    public string UploadSpeedText => ByteFormatter.FormatSpeed(UploadBps);
    public string TotalReceivedText => ByteFormatter.FormatBytes(TotalReceived);
    public string TotalSentText => ByteFormatter.FormatBytes(TotalSent);
}

public sealed class TrafficSnapshot
{
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public double DownloadBps { get; init; }
    public double UploadBps { get; init; }
    public long TotalReceived { get; init; }
    public long TotalSent { get; init; }
    public int InternetConnections { get; init; }
    public int LanConnections { get; init; }
    public int ListeningConnections { get; init; }
    public int EstablishedConnections { get; init; }
    public int TotalConnections { get; init; }
    public IReadOnlyList<BandwidthSample> History { get; init; } = [];
    public IReadOnlyList<AppTrafficSummary> Apps { get; init; } = [];
    public IReadOnlyList<NetworkConnectionInfo> Connections { get; init; } = [];
    public IReadOnlyList<NetworkInterfaceStats> Interfaces { get; init; } = [];
}

public sealed class ManagedFirewallRule
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string RuleType { get; init; } = "App"; // App | IP | System
    public string Target { get; init; } = string.Empty;
    public string Direction { get; init; } = "IN / OUT";
    public string Action { get; init; } = "Block";
    public bool Enabled { get; set; } = true;
    public bool IsManagedByStudio { get; init; }
}

public sealed class LanNetworkInfo
{
    public string LocalIp { get; init; } = string.Empty;
    public string SubnetMask { get; init; } = "255.255.255.0";
    public string Cidr { get; init; } = string.Empty;
    public string GatewayIp { get; init; } = string.Empty;
    public string LocalMac { get; init; } = string.Empty;
    public string InterfaceName { get; init; } = string.Empty;
}

public sealed class OpenPortInfo
{
    public int Port { get; init; }
    public string Service { get; init; } = string.Empty;
    public string Banner { get; init; } = string.Empty;
    public string ActionType { get; init; } = "copy"; // http | https | smb | rdp | ssh | ftp | copy
    public string ActionLabel => ActionType switch
    {
        "http" or "https" => "Web ↗",
        "smb" => "SMB ↗",
        "rdp" => "RDP ↗",
        "ssh" => "SSH ↗",
        "ftp" => "FTP ↗",
        _ => LocalizationService.T("Kopyala", "Copy")
    };
}

public sealed class LanDevice
{
    public string Ip { get; init; } = string.Empty;
    public string Hostname { get; set; } = string.Empty;
    public string Mac { get; set; } = string.Empty;
    public string Vendor { get; set; } = string.Empty;
    public double? RttMs { get; set; }
    public bool IsGateway { get; init; }
    public bool IsThisPc { get; init; }
    public string DeviceType { get; set; } = "device"; // router | this_pc | printer | camera | computer | server | device
    public List<OpenPortInfo> OpenPorts { get; set; } = [];

    public string DisplayTitle => !string.IsNullOrWhiteSpace(Hostname) ? Hostname : Ip;
    public string RttText => RttMs.HasValue ? $"{RttMs.Value:0} ms" : "ARP";
    public string TypeGlyph => DeviceType switch
    {
        "router" => "\uE968",
        "this_pc" => "\uE7F4",
        "printer" => "\uE749",
        "camera" => "\uE722",
        "computer" => "\uE7F8",
        "server" => "\uE83B",
        _ => "\uE8CE"
    };
}

public sealed record LanScanProgress(int Percent, string Stage, string Message);

public sealed class SecurityAlertEvent
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..8];
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public string Severity { get; init; } = "info"; // info | warn | danger | success
    public string Code { get; init; } = string.Empty;
    public string TitleTr { get; init; } = string.Empty;
    public string TitleEn { get; init; } = string.Empty;
    public string Detail { get; init; } = string.Empty;
    public string Target { get; init; } = string.Empty;

    public string Title => LocalizationService.IsTurkish ? TitleTr : TitleEn;
    public string TimeText => Timestamp.ToString("HH:mm:ss");
}
