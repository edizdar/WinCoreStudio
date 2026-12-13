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
        LblDiagCard.Text = LocalizationService.T("Ortam Raporu ve Veri Klasörü", "Environment Report & Data Folder");
        TxtDiagDesc.Text = LocalizationService.T(
            "Sistem donanım ve sürüm özetini JSON olarak dışa aktarın veya log/karantina klasörünü açın.",
            "Export a JSON diagnostic environment report or open the local logs & quarantine directory.");
        BtnExportEnv.Content = LocalizationService.T("Ortam Raporu (JSON)", "Export Environment Report");
        BtnOpenDataDir.Content = LocalizationService.T("Veri / Log Klasörünü Aç", "Open Data / Logs Folder");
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
                TxtUpdateStatus.Text = LocalizationService.Format("Yeni sürüm mevcut: v{0} (Mevcut: v{1})", "New version available: v{0} (Current: v{1})", res.LatestVersion, res.CurrentVersion);
                var open = MessageBox.Show(
                    $"{TxtUpdateStatus.Text}\n\n{res.ReleaseNotes}\n\n" +
                    LocalizationService.T("İndirme sayfasını açmak ister misiniz?", "Open the release download page?"),
                    "WinCore Studio", MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (open == MessageBoxResult.Yes)
                    Process.Start(new ProcessStartInfo(res.ReleaseUrl) { UseShellExecute = true });
            }
            else
            {
                TxtUpdateStatus.Text = LocalizationService.Format("Uygulamanız güncel (v{0}).", "Your application is up to date (v{0}).", res.CurrentVersion);
            }
        }
        finally
        {
            BtnCheckUpdates.IsEnabled = true;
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
