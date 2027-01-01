using System.Windows;
using System.Windows.Controls;
using WinCore.Shared;
using WinCore.Tools;

namespace WinCore.App.Views;

public partial class HealthCenterView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private List<HealthCheckItem> _healthItems = [];
    private List<PrivacyTraceItem> _traceItems = [];

    public HealthCenterView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
        _traceItems = PrivacyHostsService.BuildDefaultTraceItems();
        GridTraces.ItemsSource = _traceItems;
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Sağlık & Gizlilik Merkezi", "Health & Privacy Center");
        TxtSub.Text = LocalizationService.T(
            "Tek tıkla PC sağlık puanı (0–100), gizlilik izleri ve hosts telemetri engelleyici",
            "One-click PC health score (0–100), privacy traces & hosts telemetry blocker");
        TabHealth.Header = LocalizationService.T("Tek Tık Sağlık Kontrolü", "One-Click Health Check");
        TabPrivacy.Header = LocalizationService.T("Gizlilik İzleri & Hosts", "Privacy Traces & Hosts");
        BtnRunCheck.Content = LocalizationService.T("Analiz Et", "Analyze");
        BtnFixSelected.Content = LocalizationService.T("Seçilenleri Onar", "Fix Selected");
        ColHSel.Header = LocalizationService.T("Seç", "Select");
        ColHCat.Header = LocalizationService.T("Kategori", "Category");
        ColHTitle.Header = LocalizationService.T("Kontrol", "Check");
        ColHDetail.Header = LocalizationService.T("Detay", "Detail");
        ColHStatus.Header = LocalizationService.T("Durum", "Status");
        ColHPen.Header = LocalizationService.T("Puan -", "Score -");

        BtnScanTraces.Content = LocalizationService.T("İzleri Tara", "Scan Traces");
        BtnCleanTraces.Content = LocalizationService.T("Seçilenleri Temizle", "Clean Selected");
        ColPSel.Header = LocalizationService.T("Seç", "Select");
        ColPName.Header = LocalizationService.T("Kategori", "Category");
        ColPDesc.Header = LocalizationService.T("Açıklama", "Description");
        ColPCount.Header = LocalizationService.T("Dosya", "Files");
        LblHostsTitle.Text = LocalizationService.T("Hosts Telemetri Engelleyici", "Hosts Telemetry Blocker");
        BtnHostsBlock.Content = LocalizationService.T("Hosts Engelle", "Block via Hosts");
        BtnHostsRemove.Content = LocalizationService.T("Engeli Kaldır", "Remove Block");
        BtnHostsRestore.Content = LocalizationService.T("Yedeği Geri Yükle", "Restore Backup");
        RefreshHostsStatus();
    }

    public Task OnNavigatedToAsync()
    {
        RefreshHostsStatus();
        return Task.CompletedTask;
    }

    private void RefreshHostsStatus()
    {
        bool blocked = _main.Context.PrivacyHosts.IsTelemetryBlockedInHosts();
        TxtHostsStatus.Text = blocked
            ? LocalizationService.T("Durum: Telemetri alan adları hosts dosyasında ENGELLİ.", "Status: Telemetry domains are BLOCKED in hosts file.")
            : LocalizationService.T("Durum: Hosts dosyasında WinCore engeli yok.", "Status: No WinCore block active in hosts file.");
    }

    private async void BtnRunCheck_Click(object sender, RoutedEventArgs e)
    {
        BtnRunCheck.IsEnabled = false;
        _main.SetBusy(true, LocalizationService.T("Sistem sağlığı analiz ediliyor...", "Analyzing PC health..."));
        try
        {
            var report = await _main.Context.HealthCheck.RunFullCheckAsync();
            _healthItems = report.Items;
            GridHealth.ItemsSource = _healthItems;
            TxtScore.Text = report.Score.ToString();
            TxtHealthStatus.Text = report.Score >= 85
                ? LocalizationService.Format("Harika! Sağlık puanınız: {0}/100", "Great! Health score: {0}/100", report.Score)
                : report.Score >= 60
                    ? LocalizationService.Format("İyileştirme önerilir. Sağlık puanınız: {0}/100", "Optimization recommended. Score: {0}/100", report.Score)
                    : LocalizationService.Format("Dikkat gerekiyor! Sağlık puanınız: {0}/100", "Attention needed! Score: {0}/100", report.Score);
            TxtHealthDetail.Text = LocalizationService.Format(
                "Çöp: {0} ({1} dosya) · Kayıt Defteri: {2} · Etkin Başlangıç: {3}",
                "Junk: {0} ({1} files) · Registry: {2} · Active Startup: {3}",
                ByteFormatter.FormatBytes(report.JunkBytes), report.JunkFiles, report.RegistryIssues, report.StartupCount);
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("HealthCenter", ex.Message);
        }
        finally
        {
            _main.SetBusy(false, LocalizationService.T("Sağlık kontrolü tamamlandı.", "Health check complete."));
            BtnRunCheck.IsEnabled = true;
        }
    }

    private async void BtnFixSelected_Click(object sender, RoutedEventArgs e)
    {
        if (_healthItems.Count == 0) return;
        BtnFixSelected.IsEnabled = false;
        _main.SetBusy(true, LocalizationService.T("Seçili öğeler onarılıyor...", "Fixing selected items..."));
        try
        {
            var (ok, summary) = await _main.Context.HealthCheck.FixSelectedAsync(_healthItems);
            TxtHealthDetail.Text = summary;
            StudioLogService.Info("HealthCenter", summary);
            if (!ok) MessageBox.Show(summary, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _main.SetBusy(false, LocalizationService.T("Onarım tamamlandı.", "Fix complete."));
            BtnFixSelected.IsEnabled = true;
        }
    }

    private async void BtnScanTraces_Click(object sender, RoutedEventArgs e)
    {
        BtnScanTraces.IsEnabled = false;
        _main.SetBusy(true, LocalizationService.T("Gizlilik izleri taranıyor...", "Scanning privacy traces..."));
        try
        {
            _traceItems = PrivacyHostsService.BuildDefaultTraceItems();
            await _main.Context.PrivacyHosts.ScanTracesAsync(_traceItems);
            GridTraces.ItemsSource = null;
            GridTraces.ItemsSource = _traceItems;
            var totalBytes = _traceItems.Sum(i => i.SizeBytes);
            var totalFiles = _traceItems.Sum(i => i.FileCount);
            TxtPrivacySummary.Text = LocalizationService.Format(
                "{0} iz dosyası bulundu ({1}).",
                "{0} trace file(s) found ({1}).",
                totalFiles, ByteFormatter.FormatBytes(totalBytes));
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Privacy", ex.Message);
        }
        finally
        {
            _main.SetBusy(false, LocalizationService.T("Tarama tamamlandı.", "Scan complete."));
            BtnScanTraces.IsEnabled = true;
        }
    }

    private async void BtnCleanTraces_Click(object sender, RoutedEventArgs e)
    {
        BtnCleanTraces.IsEnabled = false;
        _main.SetBusy(true, LocalizationService.T("Gizlilik izleri temizleniyor...", "Cleaning privacy traces..."));
        try
        {
            var (files, bytes) = await _main.Context.PrivacyHosts.CleanTracesAsync(_traceItems);
            TxtPrivacySummary.Text = LocalizationService.Format(
                "{0} dosya silindi ({1} açıldı).",
                "{0} file(s) deleted ({1} freed).",
                files, ByteFormatter.FormatBytes(bytes));
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _main.SetBusy(false, LocalizationService.T("Temizlik tamamlandı.", "Cleanup complete."));
            BtnCleanTraces.IsEnabled = true;
        }
    }

    private void BtnHostsBlock_Click(object sender, RoutedEventArgs e)
    {
        if (!_main.EnsureAdminOrPrompt()) return;
        var (ok, msg) = _main.Context.PrivacyHosts.ApplyTelemetryHostsBlock();
        MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
        RefreshHostsStatus();
    }

    private void BtnHostsRemove_Click(object sender, RoutedEventArgs e)
    {
        if (!_main.EnsureAdminOrPrompt()) return;
        var (ok, msg) = _main.Context.PrivacyHosts.RemoveTelemetryHostsBlock();
        MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
        RefreshHostsStatus();
    }

    private void BtnHostsRestore_Click(object sender, RoutedEventArgs e)
    {
        if (!_main.EnsureAdminOrPrompt()) return;
        var (ok, msg) = _main.Context.PrivacyHosts.RestoreHostsBackup();
        MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
        RefreshHostsStatus();
    }
}
