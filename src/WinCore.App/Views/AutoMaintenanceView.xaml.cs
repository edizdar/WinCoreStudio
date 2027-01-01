using System.Windows;
using System.Windows.Controls;
using WinCore.Shared;
using WinCore.Tools;

namespace WinCore.App.Views;

public partial class AutoMaintenanceView : UserControl, IStudioView
{
    private readonly MainWindow _main;

    public AutoMaintenanceView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
        LoadConfigToUi();
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Otomatik Bakım & Zamanlayıcı", "Auto Maintenance & Scheduler");
        TxtSub.Text = LocalizationService.T(
            "Periyodik bakım tercihleri, otomatik kapatma zamanlayıcısı, disk eşik izleme ve tarayıcı bildirimleri",
            "Scheduled maintenance options, auto-shutdown timer, disk threshold alerts & browser notifications");
        LblSchedule.Text = LocalizationService.T("Otomatik Bakım & Eşik Ayarları", "Auto Maintenance & Thresholds");
        ChkAutoClean.Content = LocalizationService.T("Periyodik otomatik temizlik etkin", "Enable periodic auto-cleaning");
        ChkTray.Content = LocalizationService.T("Kapatınca sistem tepsisine (tray) küçült", "Minimize to system tray on close");
        ChkFahrenheit.Content = LocalizationService.T("Sıcaklıkları Fahrenheit (°F) olarak göster", "Display temperatures in Fahrenheit (°F)");
        LblRamThr.Text = LocalizationService.T("RAM otomatik temizleme eşiği (%):", "RAM auto-trim threshold (%):");
        LblDiskTemp.Text = LocalizationService.T("Disk sıcaklık uyarı eşiği (°C):", "Disk temp alert threshold (°C):");
        BtnSaveConfig.Content = LocalizationService.T("Ayarları Kaydet", "Save Settings");
        LblShutdown.Text = LocalizationService.T("Otomatik Kapatma / Yeniden Başlatma", "Auto Shutdown / Restart");
        LblMinutes.Text = LocalizationService.T("Dakika:", "Minutes:");
        BtnSchedShut.Content = LocalizationService.T("Kapatmayı Zamanla", "Schedule Shutdown");
        BtnSchedRest.Content = LocalizationService.T("Yeniden Başlatmayı Zamanla", "Schedule Restart");
        BtnCancelShut.Content = LocalizationService.T("İptal Et", "Cancel Timer");
        LblNotifs.Text = LocalizationService.T("Tarayıcı Web Bildirim İzinleri", "Browser Notification Permissions");
        BtnScanNotifs.Content = LocalizationService.T("Bildirim İzinlerini Tara", "Scan Notifications");
    }

    public Task OnNavigatedToAsync() => Task.CompletedTask;

    private void LoadConfigToUi()
    {
        var cfg = _main.Context.AutoMaintenance.LoadConfig();
        ChkAutoClean.IsChecked = cfg.AutoCleanEnabled;
        ChkTray.IsChecked = cfg.MinimizeToTray;
        ChkFahrenheit.IsChecked = cfg.UseFahrenheit;
        TxtRamThr.Text = cfg.RamAutoTrimThresholdPercent.ToString();
        TxtDiskTemp.Text = cfg.DiskTempAlertCelsius.ToString();
    }

    private void BtnSaveConfig_Click(object sender, RoutedEventArgs e)
    {
        var cfg = _main.Context.AutoMaintenance.LoadConfig();
        cfg.AutoCleanEnabled = ChkAutoClean.IsChecked == true;
        cfg.MinimizeToTray = ChkTray.IsChecked == true;
        cfg.UseFahrenheit = ChkFahrenheit.IsChecked == true;
        if (int.TryParse(TxtRamThr.Text, out var ram)) cfg.RamAutoTrimThresholdPercent = Math.Clamp(ram, 40, 99);
        if (int.TryParse(TxtDiskTemp.Text, out var tmp)) cfg.DiskTempAlertCelsius = Math.Clamp(tmp, 35, 95);
        _main.Context.AutoMaintenance.SaveConfig(cfg);
        MessageBox.Show(LocalizationService.T("Bakım ayarları kaydedildi.", "Maintenance settings saved."), "WinCore Studio");
    }

    private async void BtnSchedShut_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TxtMinutes.Text, out var min) || min < 1) return;
        var res = await _main.Context.AutoMaintenance.ScheduleShutdownAsync(min, "shutdown");
        MessageBox.Show(res.Success
            ? LocalizationService.Format("{0} dakika sonra kapanacak.", "Shutdown scheduled in {0} min.", min)
            : res.StandardError, "WinCore Studio");
    }

    private async void BtnSchedRest_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TxtMinutes.Text, out var min) || min < 1) return;
        var res = await _main.Context.AutoMaintenance.ScheduleShutdownAsync(min, "restart");
        MessageBox.Show(res.Success
            ? LocalizationService.Format("{0} dakika sonra yeniden başlatılacak.", "Restart scheduled in {0} min.", min)
            : res.StandardError, "WinCore Studio");
    }

    private async void BtnCancelShut_Click(object sender, RoutedEventArgs e)
    {
        var res = await _main.Context.AutoMaintenance.CancelScheduledShutdownAsync();
        MessageBox.Show(res.Success
            ? LocalizationService.T("Zamanlanmış kapatma iptal edildi.", "Scheduled shutdown cancelled.")
            : res.StandardError, "WinCore Studio");
    }

    private void BtnScanNotifs_Click(object sender, RoutedEventArgs e)
    {
        GridNotifs.ItemsSource = _main.Context.AutoMaintenance.ScanBrowserNotificationSites();
    }
}
