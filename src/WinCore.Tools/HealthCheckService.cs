using Microsoft.Win32;
using WinCore.Cleaner.Cleaner;
using WinCore.Cleaner.Startup;
using WinCore.Shared;

namespace WinCore.Tools;

public sealed class HealthCheckItem
{
    public string Id { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public string Status { get; set; } = "OK"; // "OK" | "Warning" | "Risk"
    public int ScorePenalty { get; set; }
    public bool CanFix { get; set; }
    public bool IsSelected { get; set; } = true;
}

public sealed class HealthCheckReport
{
    public int Score { get; set; } = 100;
    public DateTime CheckedAt { get; set; } = DateTime.Now;
    public long JunkBytes { get; set; }
    public int JunkFiles { get; set; }
    public int RegistryIssues { get; set; }
    public int StartupCount { get; set; }
    public List<HealthCheckItem> Items { get; set; } = [];
}

public sealed class HealthCheckService
{
    private readonly JunkCleanerService _junk = new();
    private readonly RegistryCleanerService _reg = new();
    private readonly AutorunService _autorun = new();

    public async Task<HealthCheckReport> RunFullCheckAsync(CancellationToken ct = default)
    {
        var report = new HealthCheckReport { CheckedAt = DateTime.Now };
        int penalty = 0;

        // 1. Junk files
        var junkCats = JunkCleanerService.BuildCategories();
        foreach (var c in junkCats) c.IsSelected = c.DefaultSelected;
        await _junk.ScanCategoriesAsync(junkCats, onlySelected: true, ct).ConfigureAwait(false);
        report.JunkBytes = junkCats.Sum(c => c.TotalBytes);
        report.JunkFiles = junkCats.Sum(c => c.FileCount);

        int junkPenalty = report.JunkBytes switch
        {
            > 2L * 1024 * 1024 * 1024 => 20,
            > 512L * 1024 * 1024 => 12,
            > 100L * 1024 * 1024 => 6,
            _ => 0
        };
        penalty += junkPenalty;
        report.Items.Add(new HealthCheckItem
        {
            Id = "junk",
            Category = LocalizationService.T("Temizlik", "Cleanup"),
            Title = LocalizationService.T("Gereksiz / Önbellek Dosyaları", "Junk & Cache Files"),
            Detail = LocalizationService.Format("{0} dosya, {1}", "{0} files, {1}", report.JunkFiles, ByteFormatter.FormatBytes(report.JunkBytes)),
            Status = junkPenalty >= 12 ? "Risk" : junkPenalty > 0 ? "Warning" : "OK",
            ScorePenalty = junkPenalty,
            CanFix = report.JunkFiles > 0,
            IsSelected = report.JunkFiles > 0
        });

        // 2. Registry issues
        var regCats = RegistryCleanerService.BuildCategories();
        var regIssues = await _reg.ScanAsync(regCats, onlySelected: true, ct).ConfigureAwait(false);
        report.RegistryIssues = regIssues.Count;
        int regPenalty = regIssues.Count switch
        {
            > 50 => 15,
            > 15 => 8,
            > 0 => 4,
            _ => 0
        };
        penalty += regPenalty;
        report.Items.Add(new HealthCheckItem
        {
            Id = "registry",
            Category = LocalizationService.T("Kayıt Defteri", "Registry"),
            Title = LocalizationService.T("Geçersiz Kayıt Defteri Girdileri", "Invalid Registry Entries"),
            Detail = LocalizationService.Format("{0} girdi bulundu", "{0} issues found", regIssues.Count),
            Status = regPenalty >= 8 ? "Warning" : regPenalty > 0 ? "Warning" : "OK",
            ScorePenalty = regPenalty,
            CanFix = regIssues.Count > 0,
            IsSelected = regIssues.Count > 0
        });

        // 3. Startup load
        var startupItems = await Task.Run(() => _autorun.GetEntries(), ct).ConfigureAwait(false);
        var enabledStartup = startupItems.Count(i => i.IsEnabled);
        report.StartupCount = enabledStartup;
        int startupPenalty = enabledStartup switch
        {
            > 18 => 15,
            > 10 => 8,
            _ => 0
        };
        penalty += startupPenalty;
        report.Items.Add(new HealthCheckItem
        {
            Id = "startup",
            Category = LocalizationService.T("Başlangıç", "Startup"),
            Title = LocalizationService.T("Etkin Başlangıç Öğeleri", "Enabled Startup Items"),
            Detail = LocalizationService.Format("{0} etkin başlangıç öğesi", "{0} active startup items", enabledStartup),
            Status = startupPenalty >= 15 ? "Risk" : startupPenalty > 0 ? "Warning" : "OK",
            ScorePenalty = startupPenalty,
            CanFix = false,
            IsSelected = false
        });

        // 4. Security policy checks (UAC, TaskMgr, Regedit)
        CheckPolicyDword(report, ref penalty, "taskmgr",
            @"Software\Microsoft\Windows\CurrentVersion\Policies\System", "DisableTaskMgr",
            LocalizationService.T("Görev Yöneticisi Erişimi", "Task Manager Access"),
            LocalizationService.T("Görev Yöneticisi kilitli!", "Task Manager is disabled!"),
            LocalizationService.T("Kullanılabilir", "Available"), 10);

        CheckPolicyDword(report, ref penalty, "regedit",
            @"Software\Microsoft\Windows\CurrentVersion\Policies\System", "DisableRegistryTools",
            LocalizationService.T("Kayıt Defteri Düzenleyicisi", "Registry Editor Access"),
            LocalizationService.T("Regedit kilitli!", "Registry Editor is disabled!"),
            LocalizationService.T("Kullanılabilir", "Available"), 10);

        // 5. System drive free space
        try
        {
            var sysRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";
            var di = new DriveInfo(sysRoot);
            if (di.IsReady && di.TotalSize > 0)
            {
                double freePct = di.AvailableFreeSpace * 100.0 / di.TotalSize;
                int diskPenalty = freePct < 5 ? 20 : freePct < 12 ? 10 : 0;
                penalty += diskPenalty;
                report.Items.Add(new HealthCheckItem
                {
                    Id = "disk_space",
                    Category = LocalizationService.T("Disk", "Disk"),
                    Title = LocalizationService.Format("{0} Boş Alan", "{0} Free Space", sysRoot),
                    Detail = $"{ByteFormatter.FormatBytes(di.AvailableFreeSpace)} ({freePct:F1}%)",
                    Status = diskPenalty >= 20 ? "Risk" : diskPenalty > 0 ? "Warning" : "OK",
                    ScorePenalty = diskPenalty,
                    CanFix = false,
                    IsSelected = false
                });
            }
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("HealthCheck", $"Disk check skipped: {ex.Message}");
        }

        // 6. Windows Defender real-time check (read-only registry)
        try
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var def = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows Defender\Real-Time Protection", false);
            bool disabled = def?.GetValue("DisableRealtimeMonitoring") is int v && v == 1;
            int defPenalty = disabled ? 15 : 0;
            penalty += defPenalty;
            report.Items.Add(new HealthCheckItem
            {
                Id = "defender",
                Category = LocalizationService.T("Güvenlik", "Security"),
                Title = LocalizationService.T("Windows Defender Gerçek Zamanlı Koruma", "Windows Defender Real-Time Protection"),
                Detail = disabled
                    ? LocalizationService.T("Devre dışı (risk)", "Disabled (at risk)")
                    : LocalizationService.T("Etkin", "Enabled"),
                Status = disabled ? "Risk" : "OK",
                ScorePenalty = defPenalty,
                CanFix = false,
                IsSelected = false
            });
        }
        catch { }

        report.Score = Math.Clamp(100 - penalty, 0, 100);
        return report;
    }

    public async Task<(bool Success, string Summary)> FixSelectedAsync(IEnumerable<HealthCheckItem> selected, CancellationToken ct = default)
    {
        var ids = selected.Where(i => i.IsSelected && i.CanFix).Select(i => i.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var notes = new List<string>();
        bool allOk = true;

        if (ids.Contains("junk"))
        {
            var cats = JunkCleanerService.BuildCategories();
            foreach (var c in cats) c.IsSelected = c.DefaultSelected;
            await _junk.ScanCategoriesAsync(cats, onlySelected: true, ct).ConfigureAwait(false);
            var res = await _junk.CleanSelectedAsync(cats, ct).ConfigureAwait(false);
            notes.Add(LocalizationService.Format(
                "Çöp temizlendi: {0} dosya, {1}",
                "Junk cleaned: {0} files, {1}",
                res.DeletedFiles, ByteFormatter.FormatBytes(res.FreedBytes)));
        }

        if (ids.Contains("registry"))
        {
            var regCats = RegistryCleanerService.BuildCategories();
            var issues = await _reg.ScanAsync(regCats, onlySelected: true, ct).ConfigureAwait(false);
            foreach (var i in issues) i.IsSelected = true;
            var res = await _reg.CleanSelectedAsync(issues, backupToQuarantine: true, dryRun: false, quarantineManager: new WinCore.Cleaner.Quarantine.QuarantineManager(), ct: ct).ConfigureAwait(false);
            allOk &= res.Success;
            notes.Add(res.Summary);
        }

        if (ids.Contains("taskmgr"))
        {
            TryDeleteUserPolicyValue("DisableTaskMgr");
            notes.Add(LocalizationService.T("Görev Yöneticisi kilidi kaldırıldı.", "Task Manager unlocked."));
        }

        if (ids.Contains("regedit"))
        {
            TryDeleteUserPolicyValue("DisableRegistryTools");
            notes.Add(LocalizationService.T("Regedit kilidi kaldırıldı.", "Registry Editor unlocked."));
        }

        return (allOk, notes.Count > 0 ? string.Join(" | ", notes) : LocalizationService.T("Onarılacak seçili öğe yok.", "No fixable items selected."));
    }

    private static void CheckPolicyDword(HealthCheckReport report, ref int penalty, string id,
        string subKey, string valueName, string title, string blockedText, string okText, int pen)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(subKey, false);
            bool blocked = key?.GetValue(valueName) is int v && v == 1;
            if (blocked) penalty += pen;
            report.Items.Add(new HealthCheckItem
            {
                Id = id,
                Category = LocalizationService.T("Güvenlik", "Security"),
                Title = title,
                Detail = blocked ? blockedText : okText,
                Status = blocked ? "Risk" : "OK",
                ScorePenalty = blocked ? pen : 0,
                CanFix = blocked,
                IsSelected = blocked
            });
        }
        catch { }
    }

    private static void TryDeleteUserPolicyValue(string valueName)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Policies\System", writable: true);
            key?.DeleteValue(valueName, throwOnMissingValue: false);
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("HealthCheck", $"Policy unlock failed ({valueName}): {ex.Message}");
        }
    }
}
