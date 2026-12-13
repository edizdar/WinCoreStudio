using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using WinCore.Optimize.Models;
using WinCore.Shared;

namespace WinCore.Optimize.Services;

public sealed partial class PerformanceBoostService
{
    [DllImport("psapi.dll")]
    private static extern bool EmptyWorkingSet(IntPtr hProcess);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    private const uint KeyEventFKeyUp = 0x0002;
    private const byte VkLWin = 0x5B;
    private const byte VkLControl = 0xA2;
    private const byte VkLShift = 0xA0;
    private const byte VkB = 0x42;

    public List<PerformanceSwitchItem> BuildBoostSwitches()
    {
        var items = new List<PerformanceSwitchItem>
        {
            new() { Id = "hags", Group = "Boost", TitleTr = "Donanım Hızlandırmalı GPU Zamanlama (HAGS)", TitleEn = "Hardware-Accelerated GPU Scheduling (HAGS)", DescriptionTr = "GPU bellek yönetimini ekran kartına aktararak oyun gecikmesini azaltır.", DescriptionEn = "Offloads GPU scheduling to hardware to reduce frame latency." },
            new() { Id = "vbs", Group = "Boost", TitleTr = "Sanallaştırma Tabanlı Güvenlik (VBS / HVCI)", TitleEn = "Virtualization-Based Security (VBS / HVCI)", DescriptionTr = "Kapatıldığında bazı oyunlarda %5-10 FPS artışı sağlayabilir (güvenlik korumasını azaltır).", DescriptionEn = "Disabling can boost gaming FPS by 5-10% (reduces kernel isolation)." },
            new() { Id = "fast_startup", Group = "Boost", TitleTr = "Hızlı Başlatma (Fast Startup)", TitleEn = "Fast Startup (Hiberboot)", DescriptionTr = "Kapatma sırasında çekirdek durumunu kaydederek açılışı hızlandırır.", DescriptionEn = "Saves kernel state on shutdown for faster boot times." },
            new() { Id = "game_mode", Group = "Boost", TitleTr = "Windows Oyun Modu", TitleEn = "Windows Game Mode", DescriptionTr = "Oyun sırasında arka plan güncellemelerini ve bildirimleri sınırlar.", DescriptionEn = "Prioritizes gaming performance and suppresses background tasks." },
            new() { Id = "windowed_opt", Group = "Boost", TitleTr = "Pencereli Oyun Optimizasyonu (Win11)", TitleEn = "Optimizations for Windowed Games (Win11)", DescriptionTr = "Pencereli/çerçevesiz oyunlarda Flip Model ile giriş gecikmesini düşürür.", DescriptionEn = "Reduces input latency in windowed and borderless games." },
            new() { Id = "mpo_disable", Group = "Boost", TitleTr = "MPO Devre Dışı Bırak (Takılma Düzeltme)", TitleEn = "Disable MPO (Stutter / Flicker Fix)", DescriptionTr = "Çoklu monitör ve tarayıcı video oynatımındaki siyah ekran/takılmaları giderir.", DescriptionEn = "Fixes multi-monitor flicker and video playback stutter on some GPUs." },
            new() { Id = "animations", Group = "Boost", TitleTr = "Windows Pencere Animasyonları", TitleEn = "Window Animations", DescriptionTr = "Kapatıldığında pencere geçişleri anında ve daha akıcı hissedilir.", DescriptionEn = "Disable for snappier window transitions." },
            new() { Id = "transparency", Group = "Boost", TitleTr = "Saydamlık Efektleri (Mica / Acrylic)", TitleEn = "Transparency Effects (Mica / Acrylic)", DescriptionTr = "Kapatıldığında GPU ve pil tüketimini azaltır.", DescriptionEn = "Disable to reduce GPU and battery usage." },
            new() { Id = "hibernation", Group = "Boost", TitleTr = "Hazırda Bekletme (hiberfil.sys)", TitleEn = "Hibernation (hiberfil.sys)", DescriptionTr = "Kapatıldığında C: sürücüsünde GB'larca disk alanı açar.", DescriptionEn = "Disabling frees gigabytes of disk space on C:." },
            new() { Id = "sysmain", Group = "Boost", TitleTr = "SysMain (Superfetch) Hizmeti", TitleEn = "SysMain (Superfetch) Service", DescriptionTr = "NVMe SSD sistemlerde gereksiz arka plan önbellekleme ve disk kullanımını azaltmak için kapatılabilir.", DescriptionEn = "Can be disabled on NVMe SSDs to reduce background preloading & disk I/O." },
            new() { Id = "search_index", Group = "Boost", TitleTr = "Windows Arama Dizin Oluşturma (WSearch)", TitleEn = "Windows Search Indexing (WSearch)", DescriptionTr = "Kapatıldığında arka plan CPU ve disk yazma yükünü azaltır.", DescriptionEn = "Disabling reduces background CPU and disk indexing activity." },
            new() { Id = "bg_apps", Group = "Boost", TitleTr = "Arka Plan Store Uygulamaları", TitleEn = "Background Store Apps", DescriptionTr = "Kapatıldığında UWP/Store uygulamalarının arka planda çalışmasını durdurup RAM ve pil tasarrufu sağlar.", DescriptionEn = "Disabling prevents Store apps from running in the background, saving RAM & battery." }
        };
        RefreshSwitchStates(items);
        return items;
    }

    public List<PerformanceSwitchItem> BuildQuickSettings()
    {
        var items = new List<PerformanceSwitchItem>
        {
            new() { Id = "qs_thispc", Group = "QuickSetting", TitleTr = "Masaüstünde 'Bu Bilgisayar' Simgesi", TitleEn = "Show 'This PC' Icon on Desktop", DescriptionTr = "Masaüstünde Bu Bilgisayar kısayolunu görünür yapar.", DescriptionEn = "Displays the This PC icon on Desktop." },
            new() { Id = "qs_seconds", Group = "QuickSetting", TitleTr = "Görev Çubuğu Saatinde Saniye Göster", TitleEn = "Show Seconds in System Tray Clock", DescriptionTr = "Sistem saatinin yanında saniyeleri canlı gösterir.", DescriptionEn = "Displays live seconds in the taskbar clock." },
            new() { Id = "qs_compact", Group = "QuickSetting", TitleTr = "Dosya Gezgini Kompakt Görünüm", TitleEn = "File Explorer Compact View", DescriptionTr = "Klasör ve dosya satırları arasındaki boşluğu daraltır.", DescriptionEn = "Reduces padding between items in File Explorer." },
            new() { Id = "qs_launch_thispc", Group = "QuickSetting", TitleTr = "Gezgini 'Bu Bilgisayar' ile Aç", TitleEn = "Open File Explorer to 'This PC'", DescriptionTr = "Giriş yerine doğrudan sürücülerin olduğu Bu Bilgisayar ekranını açar.", DescriptionEn = "Opens This PC instead of Quick Access / Home." },
            new() { Id = "qs_extensions", Group = "QuickSetting", TitleTr = "Dosya Uzantılarını Göster", TitleEn = "Show File Extensions", DescriptionTr = "Tüm dosyaların .exe, .pdf gibi uzantılarını görünür yapar.", DescriptionEn = "Always display file name extensions." },
            new() { Id = "qs_hidden", Group = "QuickSetting", TitleTr = "Gizli Dosyaları Göster", TitleEn = "Show Hidden Files", DescriptionTr = "Gizli dosya ve klasörleri Dosya Gezgini'nde gösterir.", DescriptionEn = "Show hidden files and folders in Explorer." },
            new() { Id = "qs_classic_menu", Group = "QuickSetting", TitleTr = "Klasik Windows 10 Sağ Tık Menüsü", TitleEn = "Classic Windows 10 Context Menu", DescriptionTr = "'Daha fazla seçenek göster' adımını kaldırıp tam sağ tık menüsünü açar.", DescriptionEn = "Restores full classic right-click menu in Windows 11." },
            new() { Id = "qs_clipboard", Group = "QuickSetting", TitleTr = "Pano Geçmişi (Win+V)", TitleEn = "Clipboard History (Win+V)", DescriptionTr = "Birden fazla kopyalanan metni ve görseli saklar.", DescriptionEn = "Keeps multiple copied items accessible via Win+V." },
            new() { Id = "qs_lock_ads", Group = "QuickSetting", TitleTr = "Kilit Ekranı Önerilerini Kapat", TitleEn = "Disable Lock Screen Tips & Ads", DescriptionTr = "Kilit ekranındaki Microsoft ipuçlarını ve tanıtımlarını gizler.", DescriptionEn = "Hides fun facts, tips, and promotional text on lock screen." },
            new() { Id = "qs_win_tips", Group = "QuickSetting", TitleTr = "Windows İpuçları ve Önerilerini Kapat", TitleEn = "Disable Windows Tips & Suggestions", DescriptionTr = "Sistem genelindeki reklam ve öneri bildirimlerini kapatır.", DescriptionEn = "Disables Windows promotional suggestions and notifications." }
        };
        RefreshSwitchStates(items);
        return items;
    }

    public void RefreshSwitchStates(IEnumerable<PerformanceSwitchItem> switches)
    {
        foreach (var s in switches)
            s.IsEnabled = ReadSwitchState(s.Id);
    }

    public bool ReadSwitchState(string id) => id switch
    {
        "hags" => ReadDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode") == 2,
        "vbs" => ReadDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\DeviceGuard", "EnableVirtualizationBasedSecurity") == 1,
        "fast_startup" => ReadDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled") == 1,
        "game_mode" => ReadDword(Registry.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1) == 1,
        "windowed_opt" => (Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences")?.GetValue("DirectXUserGlobalSettings")?.ToString() ?? "").Contains("SwapEffectUpgradeEnable=1", StringComparison.OrdinalIgnoreCase),
        "mpo_disable" => ReadDword(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode") == 5,
        "animations" => ReadDword(Registry.CurrentUser, @"Control Panel\Desktop\WindowMetrics", "MinAnimate", 1) != 0,
        "transparency" => ReadDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 1) == 1,
        "hibernation" => File.Exists(@"C:\hiberfil.sys") || ReadDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power", "HibernateEnabled") == 1,
        "sysmain" => ReadDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Services\SysMain", "Start", 2) != 4,
        "search_index" => ReadDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Services\WSearch", "Start", 2) != 4,
        "bg_apps" => ReadDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 0) == 0,
        "qs_thispc" => ReadDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel", "{20D04FE0-3AEA-1069-A2D8-08002B30309D}", 1) == 0,
        "qs_seconds" => ReadDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSecondsInSystemClock") == 1,
        "qs_compact" => ReadDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "UseCompactMode") == 1,
        "qs_launch_thispc" => ReadDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "LaunchTo") == 1,
        "qs_extensions" => ReadDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", 1) == 0,
        "qs_hidden" => ReadDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Hidden", 2) == 1,
        "qs_classic_menu" => Registry.CurrentUser.OpenSubKey(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32") != null,
        "qs_clipboard" => ReadDword(Registry.CurrentUser, @"Software\Microsoft\Clipboard", "EnableClipboardHistory") == 1,
        "qs_lock_ads" => ReadDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338387Enabled", 1) == 0,
        "qs_win_tips" => ReadDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338389Enabled", 1) == 0,
        _ => false
    };

    public async Task<bool> ApplySwitchAsync(string id, bool enable, CancellationToken ct = default)
    {
        try
        {
            switch (id)
            {
                case "hags": WriteDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", enable ? 2 : 1); break;
                case "vbs":
                    WriteDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\DeviceGuard", "EnableVirtualizationBasedSecurity", enable ? 1 : 0);
                    WriteDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", enable ? 1 : 0);
                    break;
                case "fast_startup": WriteDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", enable ? 1 : 0); break;
                case "game_mode": WriteDword(Registry.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", enable ? 1 : 0); break;
                case "windowed_opt":
                    using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences"))
                        k.SetValue("DirectXUserGlobalSettings", enable ? "SwapEffectUpgradeEnable=1;" : "SwapEffectUpgradeEnable=0;", RegistryValueKind.String);
                    break;
                case "mpo_disable":
                    if (enable) WriteDword(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode", 5);
                    else DeleteValue(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode");
                    break;
                case "animations":
                    using (var k = Registry.CurrentUser.CreateSubKey(@"Control Panel\Desktop\WindowMetrics"))
                        k.SetValue("MinAnimate", enable ? "1" : "0", RegistryValueKind.String);
                    break;
                case "transparency": WriteDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", enable ? 1 : 0); break;
                case "hibernation":
                    var hr = await ProcessRunner.RunAsync("powercfg.exe", enable ? "/hibernate on" : "/hibernate off", 10_000, null, null, ct).ConfigureAwait(false);
                    return hr.Success;
                case "sysmain":
                    var smRes = await ProcessRunner.RunAsync("sc.exe", $"config SysMain start= {(enable ? "auto" : "disabled")}", 10_000, null, null, ct).ConfigureAwait(false);
                    if (enable) await ProcessRunner.RunAsync("sc.exe", "start SysMain", 10_000, null, null, ct).ConfigureAwait(false);
                    else await ProcessRunner.RunAsync("sc.exe", "stop SysMain", 10_000, null, null, ct).ConfigureAwait(false);
                    return smRes.Success;
                case "search_index":
                    var wsRes = await ProcessRunner.RunAsync("sc.exe", $"config WSearch start= {(enable ? "delayed-auto" : "disabled")}", 10_000, null, null, ct).ConfigureAwait(false);
                    if (enable) await ProcessRunner.RunAsync("sc.exe", "start WSearch", 10_000, null, null, ct).ConfigureAwait(false);
                    else await ProcessRunner.RunAsync("sc.exe", "stop WSearch", 10_000, null, null, ct).ConfigureAwait(false);
                    return wsRes.Success;
                case "bg_apps":
                    WriteDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", enable ? 0 : 1);
                    break;
                case "qs_thispc": WriteDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel", "{20D04FE0-3AEA-1069-A2D8-08002B30309D}", enable ? 0 : 1); break;
                case "qs_seconds": WriteDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSecondsInSystemClock", enable ? 1 : 0); break;
                case "qs_compact": WriteDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "UseCompactMode", enable ? 1 : 0); break;
                case "qs_launch_thispc": WriteDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "LaunchTo", enable ? 1 : 2); break;
                case "qs_extensions": WriteDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", enable ? 0 : 1); break;
                case "qs_hidden": WriteDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Hidden", enable ? 1 : 2); break;
                case "qs_classic_menu":
                    const string clsid = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
                    if (enable)
                    {
                        using var k = Registry.CurrentUser.CreateSubKey(clsid + @"\InprocServer32");
                        k.SetValue("", "", RegistryValueKind.String);
                        k.SetValue("WinCoreStudioMarker", 1, RegistryValueKind.DWord);
                    }
                    else
                    {
                        Registry.CurrentUser.DeleteSubKeyTree(clsid, throwOnMissingSubKey: false);
                    }
                    break;
                case "qs_clipboard": WriteDword(Registry.CurrentUser, @"Software\Microsoft\Clipboard", "EnableClipboardHistory", enable ? 1 : 0); break;
                case "qs_lock_ads": WriteDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338387Enabled", enable ? 0 : 1); break;
                case "qs_win_tips": WriteDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338389Enabled", enable ? 0 : 1); break;
                default: return false;
            }
            TweakEngineService.BroadcastSettingChange();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<List<PowerPlanItem>> GetPowerPlansAsync(CancellationToken ct = default)
    {
        var list = new List<PowerPlanItem>();
        var res = await ProcessRunner.RunAsync("powercfg.exe", "/list", 10_000, null, null, ct).ConfigureAwait(false);
        foreach (var line in res.StandardOutput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var m = PowerPlanRegex().Match(line);
            if (!m.Success) continue;
            list.Add(new PowerPlanItem
            {
                Guid = m.Groups[1].Value,
                Name = m.Groups[2].Value.Trim(),
                IsActive = line.Contains('*')
            });
        }
        return list;
    }

    public async Task<bool> SetPowerPlanAsync(string guid, CancellationToken ct = default)
    {
        var res = await ProcessRunner.RunAsync("powercfg.exe", $"/setactive {guid}", 10_000, null, null, ct).ConfigureAwait(false);
        return res.Success;
    }

    public (int TrimmedProcesses, long FreedBytesApprox) CleanRamWorkingSets()
    {
        var beforeAvail = GC.GetTotalMemory(false);
        int trimmed = 0;
        long reclaimed = 0;
        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                if (proc.Id <= 4) continue;
                long before = proc.WorkingSet64;
                if (EmptyWorkingSet(proc.Handle))
                {
                    trimmed++;
                    proc.Refresh();
                    long diff = before - proc.WorkingSet64;
                    if (diff > 0) reclaimed += diff;
                }
            }
            catch { }
            finally { proc.Dispose(); }
        }
        GC.Collect();
        GC.WaitForPendingFinalizers();
        _ = beforeAvail;
        return (trimmed, reclaimed);
    }

    public void RestartGpuDriver()
    {
        keybd_event(VkLWin, 0, 0, UIntPtr.Zero);
        keybd_event(VkLControl, 0, 0, UIntPtr.Zero);
        keybd_event(VkLShift, 0, 0, UIntPtr.Zero);
        keybd_event(VkB, 0, 0, UIntPtr.Zero);
        keybd_event(VkB, 0, KeyEventFKeyUp, UIntPtr.Zero);
        keybd_event(VkLShift, 0, KeyEventFKeyUp, UIntPtr.Zero);
        keybd_event(VkLControl, 0, KeyEventFKeyUp, UIntPtr.Zero);
        keybd_event(VkLWin, 0, KeyEventFKeyUp, UIntPtr.Zero);
    }

    public void RestartExplorer()
    {
        foreach (var p in Process.GetProcessesByName("explorer"))
        {
            try { p.Kill(); } catch { }
            finally { p.Dispose(); }
        }
        Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true });
    }

    public Task<ProcessExecutionResult> FlushDnsAsync(CancellationToken ct = default) =>
        ProcessRunner.RunAsync("ipconfig.exe", "/flushdns", 10_000, null, null, ct);

    public Task<ProcessExecutionResult> RunMaintenanceActionAsync(
        string actionId, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        StudioLogService.Command("Maintenance", $"Running action: {actionId}");
        return actionId switch
        {
            "wu_cache" => PowerShellRunner.RunScriptAsync(
                "Stop-Service wuauserv,BITS -Force -ErrorAction SilentlyContinue; Remove-Item 'C:\\Windows\\SoftwareDistribution\\Download\\*' -Recurse -Force -ErrorAction SilentlyContinue; Start-Service BITS,wuauserv -ErrorAction SilentlyContinue; Write-Output 'Windows Update cache cleared.'",
                60_000, progress, ct),
            "driverstore" => CleanOldDriversAsync(progress, ct),
            "winsxs" => ProcessRunner.RunAsync("dism.exe", "/Online /Cleanup-Image /StartComponentCleanup", 300_000, null, progress, ct),
            "ssd_trim" => PowerShellRunner.RunScriptAsync(
                "Start-Service defragsvc -ErrorAction SilentlyContinue; Optimize-Volume -DriveLetter C -ReTrim -Verbose",
                120_000, progress, ct),
            "dism_sfc" => PowerShellRunner.RunScriptAsync(
                "Write-Output '--- CHKDSK ---'; chkdsk C: /scan /perf; Write-Output '--- SFC ---'; sfc /scannow; Write-Output '--- DISM ---'; dism /Online /Cleanup-Image /RestoreHealth",
                600_000, progress, ct),
            "defender_quick" => PowerShellRunner.RunScriptAsync("Start-MpScan -ScanType QuickScan; Write-Output 'Defender Quick Scan complete.'", 300_000, progress, ct),
            "wsreset" => ProcessRunner.RunAsync("wsreset.exe", "", 30_000, null, progress, ct),
            "icon_cache" => PowerShellRunner.RunScriptAsync(
                "Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue; Start-Sleep 1; Remove-Item \"$env:LOCALAPPDATA\\Microsoft\\Windows\\Explorer\\iconcache*.db\" -Force -ErrorAction SilentlyContinue; Start-Process explorer.exe; Write-Output 'Icon cache rebuilt.'",
                30_000, progress, ct),
            "wu_repair" => PowerShellRunner.RunScriptAsync(
                "Stop-Service BITS,wuauserv,cryptsvc -Force -ErrorAction SilentlyContinue; Remove-Item \"$env:ALLUSERSPROFILE\\Application Data\\Microsoft\\Network\\Downloader\\qmgr*.dat\" -Force -ErrorAction SilentlyContinue; Rename-Item 'C:\\Windows\\SoftwareDistribution' \"SoftwareDistribution.bak.$(Get-Date -Format yyyyMMddHHmmss)\" -ErrorAction SilentlyContinue; netsh winsock reset; Start-Service cryptsvc,BITS,wuauserv -ErrorAction SilentlyContinue; Write-Output 'Windows Update components reset.'",
                90_000, progress, ct),
            "net_reset" => PowerShellRunner.RunScriptAsync("netsh winsock reset; netsh int ip reset; ipconfig /flushdns; Write-Output 'Network stack reset. Reboot recommended.'", 30_000, progress, ct),
            "ntp_pool" => PowerShellRunner.RunScriptAsync("w32tm /config /manualpeerlist:'pool.ntp.org,0x8' /syncfromflags:manual /reliable:YES /update; w32tm /resync /force", 25_000, progress, ct),
            "openssh" => PowerShellRunner.RunScriptAsync("Add-WindowsCapability -Online -Name OpenSSH.Server~~~~0.0.1.0; Start-Service sshd; Set-Service -Name sshd -StartupType Automatic; New-NetFirewallRule -Name sshd -DisplayName 'OpenSSH Server (sshd)' -Enabled True -Direction Inbound -Protocol TCP -Action Allow -LocalPort 22 -ErrorAction SilentlyContinue; Write-Output 'OpenSSH Server configured.'", 120_000, progress, ct),
            "autologon" => LaunchAutologonAsync(progress, ct),
            _ => Task.FromResult(new ProcessExecutionResult(1, "", $"Unknown maintenance action: {actionId}"))
        };
    }

    public async Task<ProcessExecutionResult> EnableWindowsFeaturesAsync(
        IEnumerable<WindowsFeatureItem> items, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var allFeatures = items.SelectMany(i => i.Features).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var scripts = items.SelectMany(i => i.InvokeScripts).Where(s => !string.IsNullOrWhiteSpace(s)).ToList();

        var sb = new System.Text.StringBuilder();
        foreach (var feat in allFeatures)
        {
            var safe = feat.Replace("'", "''");
            sb.AppendLine($"Write-Output 'Enabling feature: {safe}'; Enable-WindowsOptionalFeature -Online -FeatureName '{safe}' -All -NoRestart -ErrorAction Continue | Out-Null");
        }
        foreach (var s in scripts) sb.AppendLine(s);

        if (sb.Length == 0)
            return new ProcessExecutionResult(0, "No features selected.", "");

        return await PowerShellRunner.RunScriptAsync(sb.ToString(), 300_000, progress, ct).ConfigureAwait(false);
    }

    public async Task<ProcessExecutionResult> CleanOldDriversAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var enumRes = await ProcessRunner.RunAsync("pnputil.exe", "/enum-drivers", 25_000, null, null, ct).ConfigureAwait(false);
        var obsolete = FindSupersededDrivers(enumRes.StandardOutput);
        if (obsolete.Count == 0)
            return new ProcessExecutionResult(0, LocalizationService.T("Silinecek eski sürücü paketi bulunamadı.", "No superseded driver packages found."), "");

        int removed = 0;
        foreach (var oem in obsolete)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report($"Deleting old driver {oem}...");
            var del = await ProcessRunner.RunAsync("pnputil.exe", $"/delete-driver {oem}", 20_000, null, progress, ct).ConfigureAwait(false);
            if (del.Success) removed++;
        }
        return new ProcessExecutionResult(0, LocalizationService.Format("{0}/{1} eski sürücü paketi temizlendi.", "Cleaned {0}/{1} superseded driver packages.", removed, obsolete.Count), "");
    }

    public static List<string> FindSupersededDrivers(string pnputilOutput)
    {
        var entries = new List<(string OemInf, string GroupKey, Version Ver, DateTime Date)>();
        string? oem = null, orig = null, provider = null, cls = null, verLine = null;

        void Flush()
        {
            if (string.IsNullOrWhiteSpace(oem) || string.IsNullOrWhiteSpace(orig) || string.IsNullOrWhiteSpace(verLine))
                return;
            var (date, ver) = ParseDriverDateAndVersion(verLine);
            if (ver is null) return;
            var groupKey = $"{orig}|{provider}|{cls}".ToLowerInvariant();
            entries.Add((oem, groupKey, ver, date));
        }

        foreach (var rawLine in pnputilOutput.Split(['\r', '\n']))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line)) { Flush(); oem = orig = provider = cls = verLine = null; continue; }
            var idx = line.IndexOf(':');
            if (idx <= 0) continue;
            var key = line[..idx].Trim().ToLowerInvariant();
            var val = line[(idx + 1)..].Trim();

            if (key.Contains("published name") || key.Contains("yayımlanan ad")) oem = val;
            else if (key.Contains("original name") || key.Contains("özgün ad")) orig = val;
            else if (key.Contains("provider name") || key.Contains("sağlayıcı adı")) provider = val;
            else if (key.Contains("class name") || key.Contains("sınıf adı")) cls = val;
            else if (key.Contains("driver version") || key.Contains("sürücü sürümü")) verLine = val;
        }
        Flush();

        var obsolete = new List<string>();
        foreach (var g in entries.GroupBy(e => e.GroupKey))
        {
            var ordered = g.OrderByDescending(x => x.Ver).ThenByDescending(x => x.Date).ToList();
            for (int i = 1; i < ordered.Count; i++)
                obsolete.Add(ordered[i].OemInf);
        }
        return obsolete;
    }

    private static (DateTime Date, Version? Ver) ParseDriverDateAndVersion(string raw)
    {
        var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        DateTime date = DateTime.MinValue;
        Version? ver = null;
        foreach (var p in parts)
        {
            if (DateTime.TryParseExact(p, ["MM/dd/yyyy", "dd.MM.yyyy", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                date = d;
            else if (Version.TryParse(p, out var v))
                ver = v;
        }
        return (date, ver);
    }

    private async Task<ProcessExecutionResult> LaunchAutologonAsync(IProgress<string>? progress, CancellationToken ct)
    {
        try
        {
            var dest = Path.Combine(AppPaths.ToolsCacheDir, "Autologon.exe");
            if (!File.Exists(dest))
            {
                progress?.Report("Downloading Sysinternals Autologon...");
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
                var bytes = await http.GetByteArrayAsync("https://live.sysinternals.com/Autologon.exe", ct).ConfigureAwait(false);
                await File.WriteAllBytesAsync(dest, bytes, ct).ConfigureAwait(false);
            }
            Process.Start(new ProcessStartInfo(dest, "/accepteula") { UseShellExecute = true });
            return new ProcessExecutionResult(0, "Autologon launched.", "");
        }
        catch (Exception ex)
        {
            return new ProcessExecutionResult(1, "", ex.Message);
        }
    }

    private static int ReadDword(RegistryKey root, string subKey, string name, int fallback = 0)
    {
        try
        {
            using var k = root.OpenSubKey(subKey, false);
            if (k?.GetValue(name) is int v) return v;
            if (k?.GetValue(name) is string s && int.TryParse(s, out var parsed)) return parsed;
        }
        catch { }
        return fallback;
    }

    private static void WriteDword(RegistryKey root, string subKey, string name, int value)
    {
        using var k = root.CreateSubKey(subKey, true);
        k.SetValue(name, value, RegistryValueKind.DWord);
    }

    private static void DeleteValue(RegistryKey root, string subKey, string name)
    {
        using var k = root.OpenSubKey(subKey, true);
        k?.DeleteValue(name, false);
    }

    [GeneratedRegex(@"([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})\s+\(([^)]+)\)")]
    private static partial Regex PowerPlanRegex();
}
