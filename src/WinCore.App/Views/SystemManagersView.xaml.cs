using System.IO;
using System.Windows;
using System.Windows.Controls;
using WinCore.Shared;
using WinCore.Tools;

namespace WinCore.App.Views;

public partial class SystemManagersView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private List<ShortcutItem> _shortcuts = [];

    public SystemManagersView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Sistem Yöneticileri & Tanılama", "System Managers & Diagnostics");
        TxtSub.Text = LocalizationService.T(
            "İşlem yöneticisi, bağlam menüsü, kısayollar, fontlar, çökme/önyükleme analizi, geri yükleme ve benchmark",
            "Process manager, context menu, shortcuts, fonts, crash/boot analyzer, restore points & benchmark");
        TabProc.Header = LocalizationService.T("İşlem Yöneticisi", "Process Manager");
        TabCtx.Header = LocalizationService.T("Bağlam Menüsü & Kısayollar", "Context Menu & Shortcuts");
        TabDiag.Header = LocalizationService.T("Çökme, Önyükleme & Geri Yükleme", "Crash, Boot & Restore");
        TabBench.Header = LocalizationService.T("Benchmark, Güç & Simgeler", "Benchmark, Power & Icons");
        BtnRefreshProc.Content = LocalizationService.T("Yenile", "Refresh");
        BtnKillProc.Content = LocalizationService.T("Sonlandır (Ağaç)", "Kill Tree");
        BtnSuspendProc.Content = LocalizationService.T("Askıya Al", "Suspend");
        BtnResumeProc.Content = LocalizationService.T("Devam Et", "Resume");
        BtnLoadCtx.Content = LocalizationService.T("Sağ Tık Tara", "Scan Context Menu");
        BtnToggleCtx.Content = LocalizationService.T("Aç / Kapat", "Toggle");
        BtnScanLnk.Content = LocalizationService.T("Kırık Kısayolları Tara", "Scan Broken Shortcuts");
        BtnDelLnk.Content = LocalizationService.T("Seçilenleri Sil", "Delete Selected");
        BtnLoadCrashes.Content = LocalizationService.T("Çökmeleri Tara", "Scan Crashes");
        BtnLoadBoot.Content = LocalizationService.T("Açılış Süresi", "Boot Times");
        BtnLoadRestore.Content = LocalizationService.T("Geri Yükleme Noktaları", "Restore Points");
        BtnLoadAssoc.Content = LocalizationService.T("Dosya İlişkileri", "File Associations");
        BtnLoadFonts.Content = LocalizationService.T("Yazı Tipleri", "Fonts");
        LblBench.Text = LocalizationService.T("CPU / RAM / Disk Hızlı Benchmark", "CPU / RAM / Disk Quick Benchmark");
        BtnRunBench.Content = LocalizationService.T("Benchmark Başlat", "Run Benchmark");
        LblPower.Text = LocalizationService.T("Güç Planı Zaman Aşımları (dakika)", "Power Plan Timeouts (minutes)");
        BtnApplyPower.Content = LocalizationService.T("Uygula", "Apply");
        LblIcons.Text = LocalizationService.T("Masaüstü Öğe / Simge Yedeği", "Desktop Icon Layout Backup");
        BtnSaveIcons.Content = LocalizationService.T("Mevcut Düzeni Kaydet", "Save Current Layout");
        TxtIconStatus.Text = LocalizationService.Format(
            "Kayıtlı öğe: {0}", "Saved items: {0}", _main.Context.FileUtilities.LoadSavedDesktopIconCount());
    }

    public Task OnNavigatedToAsync()
    {
        RefreshProcesses();
        return Task.CompletedTask;
    }

    private void RefreshProcesses()
    {
        try { GridProcs.ItemsSource = _main.Context.SystemManagers.ListProcesses(); }
        catch (Exception ex) { StudioLogService.Warn("ProcessMgr", ex.Message); }
    }

    private void BtnRefreshProc_Click(object sender, RoutedEventArgs e) => RefreshProcesses();

    private void BtnKillProc_Click(object sender, RoutedEventArgs e)
    {
        if (GridProcs.SelectedItem is not ProcessEntry p) return;
        var ask = MessageBox.Show(
            LocalizationService.Format("{0} (PID {1}) sonlandırılsın mı?", "Terminate {0} (PID {1})?", p.Name, p.Pid),
            "WinCore Studio", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (ask != MessageBoxResult.Yes) return;
        var (ok, msg) = _main.Context.SystemManagers.KillProcessTree(p.Pid);
        StudioLogService.Info("ProcessMgr", msg);
        if (!ok) MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
        RefreshProcesses();
    }

    private void BtnSuspendProc_Click(object sender, RoutedEventArgs e)
    {
        if (GridProcs.SelectedItem is not ProcessEntry p) return;
        var (_, msg) = _main.Context.SystemManagers.ToggleSuspend(p.Pid, true);
        StudioLogService.Info("ProcessMgr", msg);
    }

    private void BtnResumeProc_Click(object sender, RoutedEventArgs e)
    {
        if (GridProcs.SelectedItem is not ProcessEntry p) return;
        var (_, msg) = _main.Context.SystemManagers.ToggleSuspend(p.Pid, false);
        StudioLogService.Info("ProcessMgr", msg);
    }

    private void BtnLoadCtx_Click(object sender, RoutedEventArgs e)
    {
        GridCtx.ItemsSource = _main.Context.ContextMenuShortcuts.ListContextMenuItems();
    }

    private void BtnToggleCtx_Click(object sender, RoutedEventArgs e)
    {
        if (GridCtx.SelectedItem is not ContextMenuItem item) return;
        if (!_main.EnsureAdminOrPrompt()) return;
        var (ok, msg) = _main.Context.ContextMenuShortcuts.SetContextMenuEnabled(item, !item.IsEnabled);
        if (!ok) MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
        GridCtx.ItemsSource = _main.Context.ContextMenuShortcuts.ListContextMenuItems();
    }

    private async void BtnScanLnk_Click(object sender, RoutedEventArgs e)
    {
        _main.SetBusy(true, LocalizationService.T("Kısayollar taranıyor...", "Scanning shortcuts..."));
        try
        {
            _shortcuts = await Task.Run(() => _main.Context.ContextMenuShortcuts.ScanShortcuts());
            GridLnk.ItemsSource = _shortcuts;
        }
        finally { _main.SetBusy(false, LocalizationService.T("Hazır.", "Ready.")); }
    }

    private void BtnDelLnk_Click(object sender, RoutedEventArgs e)
    {
        var sel = _shortcuts.Where(s => s.IsSelected && File.Exists(s.ShortcutPath)).ToList();
        foreach (var s in sel)
        {
            try { File.Delete(s.ShortcutPath); } catch { }
        }
        _shortcuts.RemoveAll(s => s.IsSelected && !File.Exists(s.ShortcutPath));
        GridLnk.ItemsSource = null;
        GridLnk.ItemsSource = _shortcuts;
    }

    private void BtnLoadCrashes_Click(object sender, RoutedEventArgs e)
    {
        GridDiagTop.ItemsSource = _main.Context.SystemManagers.ScanCrashes();
    }

    private void BtnLoadBoot_Click(object sender, RoutedEventArgs e)
    {
        GridDiagBottom.ItemsSource = _main.Context.SystemManagers.ScanBootTimes();
    }

    private async void BtnLoadRestore_Click(object sender, RoutedEventArgs e)
    {
        _main.SetBusy(true, LocalizationService.T("Geri yükleme noktaları alınıyor...", "Loading restore points..."));
        try { GridDiagBottom.ItemsSource = await _main.Context.SystemManagers.ListRestorePointsAsync(); }
        finally { _main.SetBusy(false, LocalizationService.T("Hazır.", "Ready.")); }
    }

    private void BtnLoadAssoc_Click(object sender, RoutedEventArgs e)
    {
        GridDiagTop.ItemsSource = _main.Context.ContextMenuShortcuts.ListFileAssociations();
    }

    private void BtnLoadFonts_Click(object sender, RoutedEventArgs e)
    {
        GridDiagBottom.ItemsSource = _main.Context.ContextMenuShortcuts.ListFonts();
    }

    private async void BtnRunBench_Click(object sender, RoutedEventArgs e)
    {
        BtnRunBench.IsEnabled = false;
        _main.SetBusy(true, LocalizationService.T("Benchmark çalışıyor...", "Running benchmark..."));
        try
        {
            var prog = new Progress<string>(s => StudioLogService.Info("Benchmark", s));
            var r = await _main.Context.SystemManagers.RunBenchmarkAsync(prog);
            TxtBenchResult.Text = LocalizationService.Format(
                "Genel Skor: {0} | CPU: {1:N0} ops/s | RAM: {2:F1} MB/s | Disk Yazma: {3:F1} MB/s | Disk Okuma: {4:F1} MB/s",
                "Overall Score: {0} | CPU: {1:N0} ops/s | RAM: {2:F1} MB/s | Disk Write: {3:F1} MB/s | Disk Read: {4:F1} MB/s",
                r.OverallScore, r.CpuOpsPerSec, r.RamMbPerSec, r.DiskWriteMbPerSec, r.DiskReadMbPerSec);
        }
        finally
        {
            _main.SetBusy(false, LocalizationService.T("Benchmark tamamlandı.", "Benchmark complete."));
            BtnRunBench.IsEnabled = true;
        }
    }

    private async void BtnApplyPower_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TxtMonAc.Text, out var ma) ||
            !int.TryParse(TxtSlpAc.Text, out var sa) ||
            !int.TryParse(TxtMonDc.Text, out var md) ||
            !int.TryParse(TxtSlpDc.Text, out var sd))
            return;
        var res = await _main.Context.SystemManagers.SetPowerTimeoutsAsync(ma, sa, md, sd);
        MessageBox.Show(res.Success ? LocalizationService.T("Güç ayarları güncellendi.", "Power timeouts updated.") : res.StandardError, "WinCore Studio");
    }

    private void BtnSaveIcons_Click(object sender, RoutedEventArgs e)
    {
        var (_, msg) = _main.Context.FileUtilities.SaveDesktopIconLayout();
        TxtIconStatus.Text = msg;
    }
}
