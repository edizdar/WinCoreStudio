using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;
using Microsoft.Win32;
using WinCore.Shared;

namespace WinCore.App.Views;

public partial class AboutSettingsView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private UpdateCheckResult? _availableUpdate;

    public AboutSettingsView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
        TxtAppTitle.Text = $"WinCore Studio v{UpdateCheckService.GetCurrentVersion()}";
    }

    public void ApplyLocalization()
    {
        TxtAppDesc.Text = LocalizationService.T(
            "WinUtil-TR, CleanSweep, WinFeatureLab ve NetScope projelerini %100 yerleşik .NET 10 WPF mimarisinde tek çatı altında birleştiren kapsamlı Windows yönetim stüdyosu.",
            "Comprehensive Windows management studio unifying WinUtil-TR, CleanSweep, WinFeatureLab, and NetScope into a 100% native .NET 10 WPF application.");
        LblDev.Text = LocalizationService.T("Geliştirici: ", "Developer: ");
        LblUpdCard.Text = LocalizationService.T("Sürüm ve Güncelleme Kontrolü", "Version & Update Check");
        BtnCheckUpdates.Content = LocalizationService.T("Güncellemeleri Kontrol Et", "Check for Updates");
        BtnApplyUpdate.Content = LocalizationService.T("İndir & Kur", "Download & Apply");
        LblDiagCard.Text = LocalizationService.T("Ortam Raporu ve Veri Klasörü", "Environment Report & Data Folder");
        var modeText = AppPaths.IsPortableMode()
            ? LocalizationService.T("Mod: Portable (yerel data\\)", "Mode: Portable (local data\\)")
            : LocalizationService.T("Mod: Kurulumlu (%LOCALAPPDATA%)", "Mode: Installed (%LOCALAPPDATA%)");
        TxtDiagDesc.Text = LocalizationService.Format(
            "{0} — Sistem özetini JSON dışa aktarın, ayarları yedekleyin/geri yükleyin veya log klasörünü açın.",
            "{0} — Export JSON diagnostics, back up/restore settings, or open the logs directory.",
            modeText);
        BtnExportEnv.Content = LocalizationService.T("Ortam Raporu (JSON)", "Export Environment Report");
        BtnOpenDataDir.Content = LocalizationService.T("Veri / Log Klasörünü Aç", "Open Data / Logs Folder");
        BtnBackupSettings.Content = LocalizationService.T("Ayarları Yedekle", "Backup Settings");
        BtnRestoreSettings.Content = LocalizationService.T("Ayarları Geri Yükle", "Restore Settings");
        LblEnginesTitle.Text = LocalizationService.T("Birleştirilen Modüller ve Kısayollar", "Unified Engines & Shortcuts");
        TxtEnginesInfo.Text = LocalizationService.T(
            "• WinUtil-TR: 240+ WinGet/Choco Uygulaması, 69 İnce Ayar, Donanım/S.M.A.R.T./Pil, Oyun Boost, Güncelleme Profilleri, Win11 ISO/USB, Uygulamalarım\n" +
            "• CleanSweep: Win32/MSIX/Scoop/Choco Kaldırıcı, Toplu/Zorla Kaldırma, Avcı Modu, Atomik Karantina, Kurulum İzleyici, Kayıt Defteri & Çöp Temizleyici, Öğütücü\n" +
            "• WinFeatureLab: Yerleşik Albacore.ViVe Motoru, 22 Popüler Özellik Kataloğu, 17.000+ Sözlük, JSON Yedekleme ve LKG Onarımı\n" +
            "• NetScope (Native C#): Canlı Ağ Trafiği & 60sn Grafik, WinVerifyTrust+Catalog İmza Doğrulama, GeoIP, COM Güvenlik Duvarı, Async LAN/Port Tarayıcı\n\n" +
            "Kısayollar: F5 — Aktif ekranı yenile.",
            "• WinUtil-TR: 240+ WinGet/Choco Apps, 69 Tweaks, Hardware/S.M.A.R.T./Battery, Gaming Boost, Update Profiles, Win11 ISO/USB, My Apps\n" +
            "• CleanSweep: Win32/MSIX/Scoop/Choco Uninstaller, Batch/Forced Uninstall, Hunter Mode, Atomic Quarantine, Install Tracer, Registry & Junk Cleaner, Shredder\n" +
            "• WinFeatureLab: Native Albacore.ViVe Engine, 22 Curated Features, 17,000+ Dictionary, JSON Backup & LKG Repair\n" +
            "• NetScope (Native C#): Live Traffic & 60s Graph, WinVerifyTrust+Catalog Signature Check, GeoIP, COM Firewall, Async LAN/Port Scanner\n\n" +
            "Shortcuts: F5 — Refresh active view.");
    }

    public Task OnNavigatedToAsync() => Task.CompletedTask;

    private async void BtnCheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        BtnCheckUpdates.IsEnabled = false;
        TxtUpdateStatus.Text = LocalizationService.T("GitHub Releases kontrol ediliyor...", "Checking GitHub Releases...");
        try
        {
            var res = await _main.Context.UpdateChecker.CheckForUpdatesAsync();
            if (!res.Success)
            {
                TxtUpdateStatus.Text = LocalizationService.Format("Güncelleme sunucusuna ulaşılamadı ({0}).", "Could not reach update endpoint ({0}).", res.ErrorMessage);
                return;
            }

            if (res.IsUpdateAvailable)
            {
                _availableUpdate = res;
                BtnApplyUpdate.Visibility = Visibility.Visible;
                TxtUpdateStatus.Text = LocalizationService.Format(
                    "Yeni sürüm mevcut: v{0} (Mevcut: v{1}). Uygulama içinden indirmek için 'İndir & Kur'a tıklayın.",
                    "New version available: v{0} (Current: v{1}). Click 'Download & Apply' to update in-app.",
                    res.LatestVersion, res.CurrentVersion);
            }
            else
            {
                _availableUpdate = null;
                BtnApplyUpdate.Visibility = Visibility.Collapsed;
                TxtUpdateStatus.Text = LocalizationService.Format("Uygulamanız güncel (v{0}).", "Your application is up to date (v{0}).", res.CurrentVersion);
            }
        }
        finally
        {
            BtnCheckUpdates.IsEnabled = true;
        }
    }

    private async void BtnApplyUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_availableUpdate is null) return;
        BtnApplyUpdate.IsEnabled = false;
        PrgUpdate.Visibility = Visibility.Visible;
        try
        {
            var prog = new Progress<double>(p => PrgUpdate.Value = p);
            var (ok, msg) = await UpdateInstaller.DownloadAndApplyAsync(_availableUpdate, prog, CancellationToken.None);
            TxtUpdateStatus.Text = msg;
            MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        finally
        {
            PrgUpdate.Visibility = Visibility.Collapsed;
            BtnApplyUpdate.IsEnabled = true;
        }
    }

    private void BtnBackupSettings_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "JSON (*.json)|*.json", FileName = "wincore-settings-backup.json" };
        if (dlg.ShowDialog() == true)
        {
            try
            {
                App.Settings.ExportBackup(dlg.FileName);
                MessageBox.Show(LocalizationService.T("Ayarlar yedeklendi.", "Settings backed up."), "WinCore Studio");
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
    }

    private void BtnRestoreSettings_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "JSON (*.json)|*.json" };
        if (dlg.ShowDialog() == true)
        {
            try
            {
                var loaded = StudioSettings.ImportBackup(dlg.FileName);
                loaded.Save();
                App.Settings.Language = loaded.Language;
                App.Settings.Theme = loaded.Theme;
                App.Settings.IsExpertMode = loaded.IsExpertMode;
                App.Settings.FontScale = loaded.FontScale;
                App.ApplyTheme(loaded.Theme);
                LocalizationService.SetLanguage(loaded.Language);
                MessageBox.Show(LocalizationService.T("Ayarlar geri yüklendi.", "Settings restored."), "WinCore Studio");
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
    }

    private async void BtnExportEnv_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "JSON (*.json)|*.json", FileName = "wincore-environment-report.json" };
        if (dlg.ShowDialog() == true)
        {
            await _main.Context.Hardware.ExportEnvironmentReportAsync(dlg.FileName);
            StudioLogService.Success("About", $"Environment report exported: {dlg.FileName}");
        }
    }

    private void BtnOpenDataDir_Click(object sender, RoutedEventArgs e)
    {
        Process.Start(new ProcessStartInfo("explorer.exe", AppPaths.AppDataDir) { UseShellExecute = true });
    }

    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }
}
