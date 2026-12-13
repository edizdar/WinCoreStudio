using WinCore.Optimize.Services;
using WinCore.Shared;
using Xunit;

namespace WinCore.Tests;

public sealed class OptimizeTests
{
    [Fact]
    public void WinUtilCatalog_LoadsAll240AppsAndIconsAnd69Tweaks()
    {
        var svc = new WinUtilCatalogService();
        svc.LoadAll();

        Assert.Equal(240, svc.Applications.Count);
        Assert.All(svc.Applications, a => Assert.True(File.Exists(a.IconPath), $"Missing icon for {a.Id}"));
        Assert.Equal(69, svc.Tweaks.Count);
        Assert.Equal(33, svc.Features.Count);
        Assert.Equal(34, svc.AppxItems.Count);
        Assert.Equal(8, svc.DnsProviders.Count);
        Assert.Equal(4, svc.Presets.Count);
    }

    [Fact]
    public void WinUtilCatalog_AppliesLiveTrEnLocalization()
    {
        var orig = LocalizationService.ConfiguredLanguage;
        try
        {
            var svc = new WinUtilCatalogService();
            LocalizationService.SetLanguage("TR");
            svc.LoadAll();
            var trText = svc.Tweaks.First(t => t.Key == "WPFTweaksActivity").Content;

            LocalizationService.SetLanguage("EN");
            svc.ApplyCurrentLocale();
            var enText = svc.Tweaks.First(t => t.Key == "WPFTweaksActivity").Content;

            Assert.NotEqual(trText, enText);
        }
        finally
        {
            LocalizationService.SetLanguage(orig);
        }
    }

    [Fact]
    public void PerformanceBoost_ParsesBilingualPnputilSupersededDrivers()
    {
        var sample = """
            Yayımlanan Ad:     oem12.inf
            Özgün Ad:          nv_disp.inf
            Sağlayıcı Adı:     NVIDIA
            Sınıf Adı:         Display
            Sürücü Sürümü:     15.10.2025 32.0.15.6603

            Published Name:    oem15.inf
            Original Name:     nv_disp.inf
            Provider Name:     NVIDIA
            Class Name:        Display
            Driver Version:    01/20/2026 32.0.16.2124
            """;

        var obsolete = PerformanceBoostService.FindSupersededDrivers(sample);
        Assert.Single(obsolete);
        Assert.Equal("oem12.inf", obsolete[0]);
    }

    [Fact]
    public void TweakEngine_ImportsBothArrayAndLegacyObjectConfigJson()
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"wincore_cfg_{Guid.NewGuid():N}.json");
        try
        {
            TweakEngineService.ExportConfigJson(["WPFTweaksTelemetry", "WPFTweaksActivity"], tmp);
            var keys = TweakEngineService.ImportConfigJson(tmp);
            Assert.Equal(2, keys.Count);

            File.WriteAllText(tmp, """{"WPFTweaks": ["WPFTweaksTelemetry"], "WPFInstall": ["WPFInstall7zip"]}""");
            var legacy = TweakEngineService.ImportConfigJson(tmp);
            Assert.Contains("WPFTweaksTelemetry", legacy);
            Assert.Contains("WPFInstall7zip", legacy);
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }

    [Fact]
    public void PerformanceBoost_IncludesAll12WintoysSwitches()
    {
        var svc = new PerformanceBoostService();
        var switches = svc.BuildBoostSwitches();
        Assert.Equal(12, switches.Count);
        Assert.Contains(switches, s => s.Id == "sysmain");
        Assert.Contains(switches, s => s.Id == "search_index");
        Assert.Contains(switches, s => s.Id == "bg_apps");
    }

    [Fact]
    public void ServicesManager_ProtectsCriticalKernelServices()
    {
        Assert.True(ServicesManagerService.IsProtectedService("RpcSs"));
        Assert.True(ServicesManagerService.IsProtectedService("DcomLaunch"));
        Assert.False(ServicesManagerService.IsProtectedService("Spooler"));
    }

    [Fact]
    public async Task HardwareTelemetry_CollectsWithoutErrors()
    {
        var svc = new HardwareTelemetryService();
        var hw = await svc.CollectAsync();
        Assert.False(string.IsNullOrWhiteSpace(hw.OsName));
        Assert.True(hw.TotalRamBytes > 0);
        Assert.NotEmpty(hw.Drives);
    }
}
