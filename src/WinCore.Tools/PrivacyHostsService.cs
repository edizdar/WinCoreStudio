using WinCore.Shared;

namespace WinCore.Tools;

public sealed class PrivacyTraceItem
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public List<string> Paths { get; set; } = [];
    public int FileCount { get; set; }
    public long SizeBytes { get; set; }
    public bool IsSelected { get; set; } = true;
}

public sealed class PrivacyHostsService
{
    private const string HostsMarkerStart = "# >>> WinCore Studio Telemetry Block >>>";
    private const string HostsMarkerEnd = "# <<< WinCore Studio Telemetry Block <<<";

    private static readonly string[] TelemetryDomains =
    [
        "vortex.data.microsoft.com",
        "vortex-win.data.microsoft.com",
        "telecommand.telemetry.microsoft.com",
        "telecommand.telemetry.microsoft.com.nsatc.net",
        "oca.telemetry.microsoft.com",
        "oca.telemetry.microsoft.com.nsatc.net",
        "sqm.telemetry.microsoft.com",
        "sqm.telemetry.microsoft.com.nsatc.net",
        "watson.telemetry.microsoft.com",
        "watson.telemetry.microsoft.com.nsatc.net",
        "redir.metaservices.microsoft.com",
        "choice.microsoft.com",
        "choice.microsoft.com.nsatc.net",
        "df.telemetry.microsoft.com",
        "reports.wes.df.telemetry.microsoft.com",
        "wes.df.telemetry.microsoft.com",
        "services.wes.df.telemetry.microsoft.com",
        "settings-sandbox.data.microsoft.com",
        "vortex-sandbox.data.microsoft.com",
        "survey.watson.microsoft.com",
        "watson.live.com",
        "watson.microsoft.com",
        "statsfe2.ws.microsoft.com",
        "diagnostics.support.microsoft.com",
        "corp.sts.microsoft.com",
        "compatexchange.cloudapp.net",
        "a-0001.a-msedge.net",
        "feedback.windows.com",
        "feedback.microsoft-hohm.com",
        "feedback.search.microsoft.com",
        "rad.msn.com",
        "preview.msn.com",
        "adnexus.net",
        "adnxs.com",
        "telemetry.appex.bing.net",
        "telemetry.urs.microsoft.com"
    ];

    public static string HostsPath => Path.Combine(Environment.SystemDirectory, "drivers", "etc", "hosts");
    public static string HostsBackupPath => Path.Combine(AppPaths.AppDataDir, "hosts.backup");

    public static List<PrivacyTraceItem> BuildDefaultTraceItems()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return
        [
            new PrivacyTraceItem
            {
                Id = "recent",
                Name = LocalizationService.T("Son Kullanılan Dosyalar (Recent)", "Recent Files History"),
                Description = LocalizationService.T("Windows son açılan belge ve klasör kısayolları", "Shortcuts to recently opened files and folders"),
                Paths = [Path.Combine(appData, "Microsoft", "Windows", "Recent")]
            },
            new PrivacyTraceItem
            {
                Id = "jumplists",
                Name = LocalizationService.T("Atlama Listeleri (Jump Lists)", "Jump Lists"),
                Description = LocalizationService.T("Görev çubuğu ve Başlat menüsü uygulama geçmişi", "Taskbar and Start menu app activity lists"),
                Paths =
                [
                    Path.Combine(appData, "Microsoft", "Windows", "Recent", "AutomaticDestinations"),
                    Path.Combine(appData, "Microsoft", "Windows", "Recent", "CustomDestinations")
                ]
            },
            new PrivacyTraceItem
            {
                Id = "explorer_thumbs",
                Name = LocalizationService.T("Gezgin Küçük Resim Önbelleği", "Explorer Thumbnail Cache"),
                Description = LocalizationService.T("Görüntülenen resim ve video önizleme izleri", "Cached preview traces of viewed images and videos"),
                Paths = [Path.Combine(localAppData, "Microsoft", "Windows", "Explorer")]
            },
            new PrivacyTraceItem
            {
                Id = "wer",
                Name = LocalizationService.T("Windows Hata Raporları (WER)", "Windows Error Reports (WER)"),
                Description = LocalizationService.T("Uygulama çökme raporları ve arşivleri", "Application crash report queues and archives"),
                Paths =
                [
                    Path.Combine(localAppData, "Microsoft", "Windows", "WER"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft", "Windows", "WER")
                ]
            },
            new PrivacyTraceItem
            {
                Id = "sys_slim_samples",
                Name = LocalizationService.T("Sistem Hafifletme: Eski Güncelleme Kalıntıları", "System Slimming: Old Update & Help Cache"),
                Description = LocalizationService.T("SoftwareDistribution indirme önbelleği ve gereksiz günlükler", "Windows Update download cache and stale installer logs"),
                Paths =
                [
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SoftwareDistribution", "Download"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Logs", "CBS")
                ],
                IsSelected = false
            }
        ];
    }

    public async Task ScanTracesAsync(IReadOnlyList<PrivacyTraceItem> items, CancellationToken ct = default)
    {
        await Task.Run(() =>
        {
            var opts = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                IgnoreInaccessible = true
            };

            foreach (var item in items)
            {
                item.FileCount = 0;
                item.SizeBytes = 0;
                foreach (var dir in item.Paths)
                {
                    if (!Directory.Exists(dir)) continue;
                    try
                    {
                        foreach (var f in Directory.EnumerateFiles(dir, item.Id == "explorer_thumbs" ? "thumbcache_*.db" : "*", opts))
                        {
                            ct.ThrowIfCancellationRequested();
                            try
                            {
                                item.FileCount++;
                                item.SizeBytes += new FileInfo(f).Length;
                            }
                            catch { }
                        }
                    }
                    catch { }
                }
            }
        }, ct).ConfigureAwait(false);
    }

    public async Task<(int DeletedFiles, long FreedBytes)> CleanTracesAsync(IEnumerable<PrivacyTraceItem> items, CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            int deleted = 0;
            long freed = 0;
            var opts = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                IgnoreInaccessible = true
            };

            foreach (var item in items.Where(i => i.IsSelected))
            {
                foreach (var dir in item.Paths)
                {
                    if (!Directory.Exists(dir)) continue;
                    foreach (var f in Directory.EnumerateFiles(dir, item.Id == "explorer_thumbs" ? "thumbcache_*.db" : "*", opts))
                    {
                        ct.ThrowIfCancellationRequested();
                        try
                        {
                            var fi = new FileInfo(f);
                            long len = fi.Length;
                            fi.Attributes = FileAttributes.Normal;
                            fi.Delete();
                            deleted++;
                            freed += len;
                        }
                        catch { }
                    }
                }
            }
            return (deleted, freed);
        }, ct).ConfigureAwait(false);
    }

    public bool IsTelemetryBlockedInHosts()
    {
        try
        {
            if (!File.Exists(HostsPath)) return false;
            var text = File.ReadAllText(HostsPath);
            return text.Contains(HostsMarkerStart, StringComparison.Ordinal);
        }
        catch { return false; }
    }

    public (bool Success, string Message) ApplyTelemetryHostsBlock()
    {
        if (!PrivilegeHelper.IsRunningAsAdministrator())
            return (false, LocalizationService.T("Yönetici yetkisi gerekir.", "Administrator privileges required."));

        try
        {
            var current = File.Exists(HostsPath) ? File.ReadAllText(HostsPath) : string.Empty;
            if (!File.Exists(HostsBackupPath) && File.Exists(HostsPath))
                File.Copy(HostsPath, HostsBackupPath, overwrite: true);

            var cleaned = RemoveBlockSection(current).TrimEnd();
            var block = $"{HostsMarkerStart}{Environment.NewLine}" +
                        string.Join(Environment.NewLine, TelemetryDomains.Select(d => $"0.0.0.0 {d}")) +
                        $"{Environment.NewLine}{HostsMarkerEnd}{Environment.NewLine}";

            File.WriteAllText(HostsPath, cleaned + Environment.NewLine + Environment.NewLine + block);
            return (true, LocalizationService.Format(
                "{0} telemetri alan adı hosts dosyasında engellendi (yedek alındı).",
                "{0} telemetry domains blocked in hosts file (backup saved).",
                TelemetryDomains.Length));
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public (bool Success, string Message) RemoveTelemetryHostsBlock()
    {
        if (!PrivilegeHelper.IsRunningAsAdministrator())
            return (false, LocalizationService.T("Yönetici yetkisi gerekir.", "Administrator privileges required."));

        try
        {
            if (!File.Exists(HostsPath))
                return (true, LocalizationService.T("Hosts dosyası boş.", "Hosts file not found."));

            var current = File.ReadAllText(HostsPath);
            var cleaned = RemoveBlockSection(current).TrimEnd() + Environment.NewLine;
            File.WriteAllText(HostsPath, cleaned);
            return (true, LocalizationService.T("WinCore Studio telemetri engeli hosts dosyasından kaldırıldı.", "WinCore Studio telemetry block removed from hosts file."));
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public (bool Success, string Message) RestoreHostsBackup()
    {
        if (!PrivilegeHelper.IsRunningAsAdministrator())
            return (false, LocalizationService.T("Yönetici yetkisi gerekir.", "Administrator privileges required."));
        if (!File.Exists(HostsBackupPath))
            return (false, LocalizationService.T("Yedek hosts dosyası bulunamadı.", "Hosts backup file not found."));

        try
        {
            File.Copy(HostsBackupPath, HostsPath, overwrite: true);
            return (true, LocalizationService.T("Hosts dosyası yedekten geri yüklendi.", "Hosts file restored from backup."));
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static string RemoveBlockSection(string text)
    {
        int start = text.IndexOf(HostsMarkerStart, StringComparison.Ordinal);
        if (start < 0) return text;
        int end = text.IndexOf(HostsMarkerEnd, start, StringComparison.Ordinal);
        if (end < 0) return text[..start];
        return text[..start] + text[(end + HostsMarkerEnd.Length)..];
    }
}
