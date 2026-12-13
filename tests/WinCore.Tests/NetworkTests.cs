using WinCore.Network.Models;
using WinCore.Network.Native;
using WinCore.Network.Services;
using Xunit;

namespace WinCore.Tests;

public sealed class NetworkTests
{
    [Fact]
    public void OuiDatabase_IdentifiesVendorsAndRandomizedMac()
    {
        Assert.True(OuiDatabase.Count >= 260);
        Assert.Equal("Apple", OuiDatabase.LookupVendor("00:03:93:11:22:33"));
        Assert.Equal("Huawei", OuiDatabase.LookupVendor("00-18-82-AA-BB-CC"));
        Assert.Equal("Private / Randomized MAC", OuiDatabase.LookupVendor("02:AA:BB:CC:DD:EE"));
    }

    [Fact]
    public void LanScanner_ParsePortSpec_HandlesRangesAndCapsAt2048()
    {
        var common = LanScannerService.ParsePortSpec("common");
        Assert.Equal(25, common.Count);

        var custom = LanScannerService.ParsePortSpec("80, 443, 8000-8002, 80");
        Assert.Equal([80, 443, 8000, 8001, 8002], custom);

        var huge = LanScannerService.ParsePortSpec("1-5000");
        Assert.Equal(2048, huge.Count);
    }

    [Theory]
    [InlineData("8.8.8.8", "ESTABLISHED", "Internet")]
    [InlineData("192.168.1.1", "ESTABLISHED", "Lan")]
    [InlineData("127.0.0.1", "ESTABLISHED", "Loopback")]
    [InlineData("0.0.0.0", "LISTEN", "Listening")]
    public void TrafficMonitor_ClassifiesIpScopes(string ip, string state, string expected)
    {
        Assert.Equal(expected, TrafficMonitorService.ClassifyIpScope(ip, state));
    }

    [Fact]
    public void AuthenticodeNative_VerifiesInboxWindowsNotepadAsSigned()
    {
        var notepad = Path.Combine(Environment.SystemDirectory, "notepad.exe");
        if (!File.Exists(notepad)) return;
        var info = AuthenticodeNative.Inspect(notepad, "notepad.exe");
        Assert.True(info.IsSigned);
        Assert.Contains("Microsoft", info.DisplayPublisher, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void IpHelperNative_ReadsLiveConnections()
    {
        var conns = IpHelperNative.GetAllConnections();
        Assert.NotNull(conns);
        Assert.True(conns.Count > 0);
    }

    [Fact]
    public void AlertManager_DeduplicatesUnsignedAppAlerts()
    {
        var mgr = new AlertManagerService();
        var app = new AppTrafficSummary
        {
            ProcessName = "test.exe",
            ExePath = @"C:\Temp\test.exe",
            InternetCount = 2,
            Publisher = new PublisherInfo { IsSigned = false }
        };
        mgr.ObserveApps([app]);
        mgr.ObserveApps([app]);
        Assert.Single(mgr.GetEvents());
    }

    [Fact]
    public void TrafficMonitor_ExportsUtf8BomCsv()
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"wincore_net_{Guid.NewGuid():N}.csv");
        try
        {
            TrafficMonitorService.ExportConnectionsCsv(tmp, [
                new NetworkConnectionInfo { ProcessName = "chrome.exe", Pid = 100, Protocol = "TCP", Scope = "Internet", LocalIp = "192.168.1.5", LocalPort = 50000, RemoteIp = "1.1.1.1", RemotePort = 443, State = "ESTABLISHED" }
            ]);
            var bytes = File.ReadAllBytes(tmp);
            Assert.True(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }
}
