using WinCore.Cleaner.Browsers;
using WinCore.Cleaner.Cleaner;
using WinCore.Cleaner.Discovery;
using WinCore.Cleaner.Quarantine;
using WinCore.Cleaner.Scanning;
using WinCore.Cleaner.Startup;
using WinCore.Cleaner.Tools;
using WinCore.Cleaner.Tracing;
using WinCore.Cleaner.Uninstall;
using WinCore.Features.Services;
using WinCore.Network.Native;
using WinCore.Network.Services;
using WinCore.Optimize.Services;
using WinCore.Shared;
using WinCore.Tools;

namespace WinCore.App.Services;

public sealed class StudioContext : IDisposable
{
    // Cleaner
    public AppInventoryService AppInventory { get; } = new();
    public RuleRepository Rules { get; } = new();
    public LeftoverScanEngine LeftoverScanner { get; }
    public QuarantineManager Quarantine { get; } = new();
    public CleanupExecutor CleanupExecutor { get; }
    public InstallMonitorService InstallMonitor { get; } = new();
    public JunkCleanerService JunkCleaner { get; } = new();
    public RegistryCleanerService RegistryCleaner { get; } = new();
    public FileShredderService FileShredder { get; } = new();
    public AutorunService Autorun { get; } = new();
    public BrowserExtensionService BrowserExtensions { get; } = new();
    public WindowsCapabilityService Capabilities { get; } = new();

    // Features (ViVe)
    public ViVeService ViVe { get; } = new();

    // Network (NetScope)
    public GeoIpService GeoIp { get; } = new();
    public AlertManagerService Alerts { get; } = new();
    public TrafficMonitorService TrafficMonitor { get; }
    public ComFirewallService Firewall { get; } = new();
    public LanScannerService LanScanner { get; } = new();
    public NetworkDiagnosticsService NetDiagnostics { get; } = new();

    // Optimize (WinUtil-TR)
    public WinUtilCatalogService Catalog { get; } = new();
    public TweakEngineService Tweaks { get; } = new();
    public AppInstallerService AppInstaller { get; } = new();
    public AppxCatalogService AppxCatalog { get; } = new();
    public HardwareTelemetryService Hardware { get; } = new();
    public PerformanceBoostService Boost { get; } = new();
    public DnsService Dns { get; } = new();
    public WindowsUpdateProfileService UpdateProfiles { get; } = new();
    public Win11IsoCreatorService IsoCreator { get; } = new();
    public MyAppsGitHubService MyApps { get; } = new();
    public ServicesManagerService ServicesManager { get; } = new();

    // Tools Suite (v1.1.0)
    public HealthCheckService HealthCheck { get; } = new();
    public PrivacyHostsService PrivacyHosts { get; } = new();
    public DiskSpaceService DiskSpace { get; } = new();
    public ContextMenuShortcutService ContextMenuShortcuts { get; } = new();
    public FileUtilitiesService FileUtilities { get; } = new();
    public HardwareDeepService HardwareDeep { get; } = new();
    public SystemManagersService SystemManagers { get; } = new();
    public AutoMaintenanceService AutoMaintenance { get; } = new();

    // Shared
    public WinCore.Shared.UpdateCheckService UpdateChecker { get; } = new();

    public StudioContext()
    {
        LeftoverScanner = new LeftoverScanEngine(Rules);
        CleanupExecutor = new CleanupExecutor(Quarantine);
        TrafficMonitor = new TrafficMonitorService(GeoIp, Alerts);

        ViVe.LoadFeatureDictionary();
        Catalog.LoadAll();
        LocalizationService.LanguageChanged += () => Catalog.ApplyCurrentLocale();
    }

    public void Dispose()
    {
        TrafficMonitor.Dispose();
        GeoIp.Dispose();
        InstallMonitor.Dispose();
    }
}
