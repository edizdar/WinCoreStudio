using System.Text.Json;
using WinCore.Shared;

namespace WinCore.Tools;

public sealed class MaintenanceScheduleConfig
{
    public bool AutoCleanEnabled { get; set; }
    public string Frequency { get; set; } = "Weekly"; // Daily | Weekly | Monthly
    public int RamAutoTrimThresholdPercent { get; set; } = 85;
    public bool MinimizeToTray { get; set; }
    public int DiskWearAlertThresholdPercent { get; set; } = 20;
    public int DiskTempAlertCelsius { get; set; } = 60;
    public bool EnableThermalSensors { get; set; }
    public bool UseFahrenheit { get; set; }
}

public sealed class BrowserNotificationSite
{
    public string Browser { get; set; } = string.Empty;
    public string Origin { get; set; } = string.Empty;
    public string Setting { get; set; } = string.Empty;
}

public sealed class AutoMaintenanceService
{
    public static string ConfigPath => Path.Combine(AppPaths.AppDataDir, "maintenance_config.json");

    public MaintenanceScheduleConfig LoadConfig()
    {
        try
        {
            if (File.Exists(ConfigPath))
                return JsonSerializer.Deserialize<MaintenanceScheduleConfig>(File.ReadAllText(ConfigPath)) ?? new();
        }
        catch { }
        return new MaintenanceScheduleConfig();
    }

    public void SaveConfig(MaintenanceScheduleConfig config)
    {
        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true }));
    }

    public Task<ProcessExecutionResult> ScheduleShutdownAsync(int minutesFromNow, string action = "shutdown")
    {
        int seconds = Math.Max(30, minutesFromNow * 60);
        string flag = action switch
        {
            "restart" => "/r",
            _ => "/s"
        };
        return ProcessRunner.RunAsync("shutdown.exe", $"{flag} /t {seconds} /c \"WinCore Studio scheduled {action}\"", 10_000);
    }

    public Task<ProcessExecutionResult> CancelScheduledShutdownAsync()
    {
        return ProcessRunner.RunAsync("shutdown.exe", "/a", 10_000);
    }

    public List<BrowserNotificationSite> ScanBrowserNotificationSites()
    {
        var list = new List<BrowserNotificationSite>();
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var browsers = new (string Name, string PrefsPath)[]
        {
            ("Chrome", Path.Combine(local, @"Google\Chrome\User Data\Default\Preferences")),
            ("Edge", Path.Combine(local, @"Microsoft\Edge\User Data\Default\Preferences")),
            ("Brave", Path.Combine(local, @"BraveSoftware\Brave-Browser\User Data\Default\Preferences")),
            ("Vivaldi", Path.Combine(local, @"Vivaldi\User Data\Default\Preferences"))
        };

        foreach (var (name, path) in browsers)
        {
            if (!File.Exists(path)) continue;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                if (doc.RootElement.TryGetProperty("profile", out var profile) &&
                    profile.TryGetProperty("content_settings", out var cs) &&
                    cs.TryGetProperty("exceptions", out var exc) &&
                    exc.TryGetProperty("notifications", out var notifs) &&
                    notifs.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in notifs.EnumerateObject())
                    {
                        var settingVal = prop.Value.TryGetProperty("setting", out var s) && s.TryGetInt32(out var sv)
                            ? (sv == 1 ? "Allow" : sv == 2 ? "Block" : $"Code {sv}")
                            : "Unknown";
                        list.Add(new BrowserNotificationSite { Browser = name, Origin = prop.Name, Setting = settingVal });
                    }
                }
            }
            catch { }
        }
        return list.OrderBy(s => s.Browser).ThenBy(s => s.Origin).ToList();
    }
}
