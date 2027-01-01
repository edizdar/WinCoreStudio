using System.Text;
using System.Text.Json;
using Albacore.ViVe.NativeEnums;
using WinCore.Cleaner.Cleaner;
using WinCore.Cleaner.Discovery;
using WinCore.Cleaner.Models;
using WinCore.Cleaner.Quarantine;
using WinCore.Cleaner.Scanning;
using WinCore.Cleaner.Startup;
using WinCore.Cleaner.Tools;
using WinCore.Features.Services;
using WinCore.Network.Native;
using WinCore.Network.Services;
using WinCore.Optimize.Services;
using WinCore.Shared;

Console.OutputEncoding = Encoding.UTF8;

var jsonOptions = new JsonSerializerOptions { WriteIndented = true };
bool asJson = args.Any(a => a.Equals("--json", StringComparison.OrdinalIgnoreCase));
var cmdArgs = args.Where(a => !a.Equals("--json", StringComparison.OrdinalIgnoreCase)).ToArray();

if (cmdArgs.Length == 0 || cmdArgs[0] is "--help" or "-h" or "help")
{
    PrintHelp();
    return 0;
}

if (cmdArgs[0] is "--version" or "-v" or "version")
{
    Console.WriteLine($"WinCore Studio CLI v{WinCore.Shared.UpdateCheckService.GetCurrentVersion()} — Erol Dizdar (https://www.eroldizdar.tr)");
    return 0;
}

try
{
    switch (cmdArgs[0].ToLowerInvariant())
    {
        case "list":
        {
            var inv = new AppInventoryService();
            var apps = await inv.GetInstalledAppsAsync();
            var srcFilter = GetOption(cmdArgs, "--source");
            var search = GetOption(cmdArgs, "--search");
            var filtered = apps.Where(a =>
                (string.IsNullOrWhiteSpace(srcFilter) || srcFilter.Equals("all", StringComparison.OrdinalIgnoreCase) || a.Source.ToString().Equals(srcFilter, StringComparison.OrdinalIgnoreCase)) &&
                (string.IsNullOrWhiteSpace(search) || a.Name.Contains(search, StringComparison.OrdinalIgnoreCase))).ToList();
            if (asJson) Console.WriteLine(JsonSerializer.Serialize(filtered, jsonOptions));
            else foreach (var a in filtered) Console.WriteLine($"[{a.Source}] {a.Name} ({a.Version}) — {a.Publisher}");
            return 0;
        }
        case "export":
        {
            if (cmdArgs.Length < 2) { Console.Error.WriteLine("Usage: wincore export <file.html|file.csv>"); return 2; }
            var apps = await new AppInventoryService().GetInstalledAppsAsync();
            if (cmdArgs[1].EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) AppExportService.ExportToCsv(apps, cmdArgs[1]);
            else AppExportService.ExportToHtml(apps, cmdArgs[1]);
            Console.WriteLine($"Exported {apps.Count} programs to {cmdArgs[1]}");
            return 0;
        }
        case "rules":
        {
            var rules = new RuleRepository().LoadAllRules();
            if (asJson) Console.WriteLine(JsonSerializer.Serialize(rules, jsonOptions));
            else foreach (var r in rules) Console.WriteLine($"{r.Id,-18} {r.Name} ({r.Paths.Count} paths, {r.RegistryKeys.Count} reg keys)");
            return 0;
        }
        case "startup":
        {
            var entries = new AutorunService().GetEntries();
            if (asJson) Console.WriteLine(JsonSerializer.Serialize(entries, jsonOptions));
            else foreach (var e in entries) Console.WriteLine($"[{(e.IsEnabled ? "ON " : "OFF")}] [{e.Scope}] {e.Name} -> {e.Command}");
            return 0;
        }
        case "quarantine":
        {
            var qm = new QuarantineManager();
            var sub = cmdArgs.Length > 1 ? cmdArgs[1].ToLowerInvariant() : "list";
            if (sub == "list")
            {
                var sessions = qm.ListSessions();
                if (asJson) Console.WriteLine(JsonSerializer.Serialize(sessions, jsonOptions));
                else foreach (var s in sessions) Console.WriteLine($"{s.SessionId} | {s.AppName} | {s.TotalItemCount} items ({s.FormattedSize})");
                return 0;
            }
            if (sub == "restore" && cmdArgs.Length > 2)
            {
                var res = qm.RestoreSession(cmdArgs[2]);
                Console.WriteLine(res.Summary);
                return res.Success ? 0 : 1;
            }
            if (sub == "purge" && cmdArgs.Length > 2)
            {
                bool ok = qm.PurgeSession(cmdArgs[2]);
                Console.WriteLine(ok ? "Purged." : "Session not found.");
                return ok ? 0 : 1;
            }
            return 2;
        }
        case "registry":
        {
            var svc = new RegistryCleanerService();
            var cats = RegistryCleanerService.BuildCategories();
            var issues = await svc.ScanAsync(cats, onlySelected: false);
            if (asJson) Console.WriteLine(JsonSerializer.Serialize(issues, jsonOptions));
            else Console.WriteLine($"Found {issues.Count} registry issues.");
            return 0;
        }
        case "capabilities":
        {
            var caps = await new WindowsCapabilityService().GetInstalledCapabilitiesAsync();
            if (asJson) Console.WriteLine(JsonSerializer.Serialize(caps, jsonOptions));
            else foreach (var c in caps) Console.WriteLine($"{c.Name} — {c.DisplayName}");
            return 0;
        }
        case "features":
        {
            var vive = new ViVeService();
            vive.LoadFeatureDictionary();
            var sub = cmdArgs.Length > 1 ? cmdArgs[1].ToLowerInvariant() : "lkg";
            if (sub == "lkg")
            {
                var (state, label, desc) = vive.GetLkgStatus();
                var cs = vive.GetChangestamp();
                if (asJson) Console.WriteLine(JsonSerializer.Serialize(new { Changestamp = cs, State = state.ToString(), Label = label, Description = desc, DictionaryCount = vive.DictionaryCount }, jsonOptions));
                else Console.WriteLine($"LKG: {label} ({state}) | Changestamp: {cs} | Dictionary: {vive.DictionaryCount}");
                return 0;
            }
            if (sub == "list")
            {
                var configured = vive.QueryConfiguredFeatures(RTL_FEATURE_CONFIGURATION_TYPE.Runtime);
                if (asJson) Console.WriteLine(JsonSerializer.Serialize(configured.Take(200), jsonOptions));
                else foreach (var f in configured.Take(50)) Console.WriteLine($"{f.FeatureId,-10} {f.StateText,-12} {f.PriorityText,-22} {f.DisplayName}");
                return 0;
            }
            if (sub is "enable" or "disable" or "reset" or "query" && cmdArgs.Length > 2)
            {
                var (ids, _) = vive.ResolveFeatureTargets(cmdArgs[2]);
                var res = sub switch
                {
                    "enable" => vive.SetFeatureStates(ids, RTL_FEATURE_ENABLED_STATE.Enabled),
                    "disable" => vive.SetFeatureStates(ids, RTL_FEATURE_ENABLED_STATE.Disabled),
                    "reset" => vive.ResetFeatures(ids),
                    _ => vive.QueryFeaturesText(ids, RTL_FEATURE_CONFIGURATION_TYPE.Runtime)
                };
                Console.WriteLine(res.Success ? res.StandardOutput : res.StandardError);
                return res.Success ? 0 : 1;
            }
            return 2;
        }
        case "net":
        {
            var sub = cmdArgs.Length > 1 ? cmdArgs[1].ToLowerInvariant() : "interfaces";
            if (sub == "interfaces")
            {
                using var geo = new GeoIpService();
                using var mon = new TrafficMonitorService(geo, new AlertManagerService());
                var ifaces = mon.GetInterfaces();
                try
                {
                    if (asJson) Console.WriteLine(JsonSerializer.Serialize(ifaces, jsonOptions));
                    else foreach (var i in ifaces) Console.WriteLine($"[{(i.IsUp ? "UP  " : "DOWN")}] {i.Name,-22} IPv4={i.IPv4,-15} MAC={i.MacAddress}");
                }
                catch (IOException) { /* downstream pipe closed early */ }
                return 0;
            }
            if (sub == "firewall")
            {
                var fw = new ComFirewallService();
                var rules = fw.ListRules(includeAllWindowsRules: false);
                if (asJson) Console.WriteLine(JsonSerializer.Serialize(rules, jsonOptions));
                else Console.WriteLine($"Managed firewall rules: {rules.Count}");
                return 0;
            }
            if (sub == "diag" && cmdArgs.Length >= 4)
            {
                var diag = new NetworkDiagnosticsService();
                var output = cmdArgs[2].ToLowerInvariant() switch
                {
                    "dns" => await diag.RunDnsLookupAsync(cmdArgs[3]),
                    "tracert" => await diag.RunTracerouteAsync(cmdArgs[3]),
                    _ => await diag.RunPingAsync(cmdArgs[3])
                };
                Console.WriteLine(output);
                return 0;
            }
            return 2;
        }
        case "opt":
        {
            var sub = cmdArgs.Length > 1 ? cmdArgs[1].ToLowerInvariant() : "tweaks";
            var catalog = new WinUtilCatalogService();
            catalog.LoadAll();
            if (sub == "tweaks")
            {
                if (asJson) Console.WriteLine(JsonSerializer.Serialize(catalog.Tweaks.Select(t => new { t.Key, t.Content, t.CategoryDisplay, t.Type }), jsonOptions));
                else foreach (var t in catalog.Tweaks) Console.WriteLine($"{t.Key,-36} [{t.Type}] {t.Content}");
                return 0;
            }
            if (sub == "hardware")
            {
                var hw = await new HardwareTelemetryService().CollectAsync();
                if (asJson) Console.WriteLine(JsonSerializer.Serialize(hw, jsonOptions));
                else Console.WriteLine($"{hw.OsName} ({hw.OsBuild}) | CPU: {hw.CpuName} | RAM: {hw.RamSummary} | GPU: {hw.GpuName}");
                return 0;
            }
            if (sub == "dns")
            {
                var dns = new DnsService();
                await dns.BenchmarkProvidersAsync(catalog.DnsProviders);
                if (asJson) Console.WriteLine(JsonSerializer.Serialize(catalog.DnsProviders, jsonOptions));
                else foreach (var p in catalog.DnsProviders) Console.WriteLine($"{p.DisplayName,-32} {p.Primary,-15} {p.LatencyText}");
                return 0;
            }
            if (sub == "appx")
            {
                if (asJson) Console.WriteLine(JsonSerializer.Serialize(catalog.AppxItems, jsonOptions));
                else foreach (var a in catalog.AppxItems) Console.WriteLine($"{a.PackageId,-38} {a.Content}");
                return 0;
            }
            return 2;
        }
        default:
            PrintHelp();
            return 2;
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Error: {ex.Message}");
    return 1;
}

static string? GetOption(string[] argv, string flag)
{
    for (int i = 0; i < argv.Length - 1; i++)
        if (argv[i].Equals(flag, StringComparison.OrdinalIgnoreCase))
            return argv[i + 1];
    return null;
}

static void PrintHelp()
{
    Console.WriteLine("""
    WinCore Studio CLI (wincore) — Erol Dizdar (https://www.eroldizdar.tr)
    Usage: wincore <command> [args] [--json]

    Cleaner & Uninstaller:
      list [--source all|win32|msix|scoop|choco] [--search <q>]
      export <file.html|file.csv>
      startup
      quarantine list | restore <id> | purge <id>
      registry
      capabilities
      rules

    Windows 11 Features (Albacore.ViVe):
      features lkg | list | query <ids> | enable <ids> | disable <ids> | reset <ids>

    Network (NetScope Native):
      net interfaces | firewall | diag <ping|dns|tracert> <host>

    System Optimization (WinUtil-TR):
      opt hardware | tweaks | dns | appx
    """);
}
