using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using WinCore.App.Helpers;
using WinCore.App.Views.Dialogs;
using WinCore.Cleaner.Discovery;
using WinCore.Cleaner.Models;
using WinCore.Optimize.Models;
using WinCore.Shared;

namespace WinCore.App.Views;

public sealed class InstalledAppDisplayRow : INotifyPropertyChanged
{
    private bool _isChecked;
    public InstalledApp App { get; }
    public ImageSource? Icon { get; }
    public string FormattedInstallDate => AppExportService.FormatInstallDate(App.InstallDate);
    public bool CanUninstall => !App.IsSystemComponent;
    public string ActionButtonText => CanUninstall
        ? LocalizationService.T("Kaldır", "Uninstall")
        : LocalizationService.T("Korumalı", "Protected");

    public bool IsChecked
    {
        get => _isChecked;
        set { if (_isChecked != value) { _isChecked = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChecked))); } }
    }

    public InstalledAppDisplayRow(InstalledApp app)
    {
        App = app;
        Icon = IconExtractor.GetIconForFile(app.DisplayIcon) ?? IconExtractor.GetIconForFile(app.InstallLocation);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public partial class UninstallerView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private List<InstalledAppDisplayRow> _allRows = [];
    private bool _loadedOnce;

    public UninstallerView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Program Kaldırıcı, Store (AppX) & Tarayıcı Eklentileri", "Program Uninstaller, Store (AppX) & Browser Extensions");
        TxtSub.Text = LocalizationService.T(
            "Win32, MSIX, Scoop ve Chocolatey programlarını kalıntısız kaldırın; yerleşik 34 Store uygulamasını ve tarayıcı eklentilerini yönetin",
            "Cleanly uninstall Win32, MSIX, Scoop & Chocolatey apps; manage 34 built-in Store apps & browser extensions");
        TabInstalled.Header = LocalizationService.T("Yüklü Programlar", "Installed Programs");
        TabAppx.Header = LocalizationService.T("Yerleşik Store / AppX (34)", "Built-in Store / AppX (34)");
        TabBrowsers.Header = LocalizationService.T("Tarayıcı Eklentileri", "Browser Extensions");

        TxtAppSearch.Tag = LocalizationService.T("Program, yapımcı veya sürüm ara...", "Search program, publisher, or version...");
        ChkShowSystem.Content = LocalizationService.T("Sistem Bileşenleri", "System Components");
        BtnExportApps.Content = LocalizationService.T("HTML / CSV Dışa Aktar", "Export HTML / CSV");
        BtnRefreshApps.Content = LocalizationService.T("Yenile", "Refresh");
        ChipAll.Content = LocalizationService.T("Tümü", "All");
        BtnPreviewScan.Content = LocalizationService.T("Artık Tara (Önizleme)", "Preview Leftovers");
        BtnForceUninstall.Content = LocalizationService.T("Zorla Kaldır", "Forced Uninstall");
        BtnBatchUninstall.Content = LocalizationService.T("Seçilenleri Toplu Kaldır", "Batch Uninstall Selected");

        ColName.Header = LocalizationService.T("Program", "Program");
        ColPub.Header = LocalizationService.T("Yayıncı", "Publisher");
        ColVer.Header = LocalizationService.T("Sürüm", "Version");
        ColSize.Header = LocalizationService.T("Boyut", "Size");
        ColDate.Header = LocalizationService.T("Tarih", "Date");
        ColSrc.Header = LocalizationService.T("Kaynak", "Source");
        ColAct.Header = LocalizationService.T("İşlem", "Action");

        BtnAppxPreset.Content = LocalizationService.T("Önerilen Temizlik Seç", "Select Recommended");
        BtnRefreshAppx.Content = LocalizationService.T("Durumu Tara", "Scan Status");
        BtnRemoveAppx.Content = LocalizationService.T("Seçili AppX Uygulamalarını Kaldır", "Remove Selected AppX Apps");
        BtnScanExt.Content = LocalizationService.T("Eklentileri Tara", "Scan Extensions");

        ApplyAppFilter();
    }

    public async Task OnNavigatedToAsync()
    {
        if (!_loadedOnce)
        {
            _loadedOnce = true;
            GridAppx.ItemsSource = _main.Context.Catalog.AppxItems;
            TxtAppxCount.Text = LocalizationService.Format("{0} yerleşik uygulama", "{0} built-in apps", _main.Context.Catalog.AppxItems.Count);
            await RefreshInstalledAppsAsync();
        }
    }

    private async Task RefreshInstalledAppsAsync()
    {
        _main.SetBusy(true, LocalizationService.T("Yüklü programlar taranıyor...", "Scanning installed programs..."));
        try
        {
            var apps = await _main.Context.AppInventory.GetInstalledAppsAsync();
            _allRows = await Task.Run(() => apps.Select(a => new InstalledAppDisplayRow(a)).ToList());
            ApplyAppFilter();
            StudioLogService.Success("Uninstaller", $"Loaded {_allRows.Count} installed programs.");
        }
        finally
        {
            _main.SetBusy(false, LocalizationService.T("Hazır.", "Ready."));
        }
    }

    private void ApplyAppFilter()
    {
        if (!IsInitialized || GridApps is null) return;
        var q = TxtAppSearch?.Text?.Trim() ?? string.Empty;
        bool showSys = ChkShowSystem?.IsChecked == true;
        string srcTag = ChipWin32?.IsChecked == true ? "Win32"
            : ChipMsix?.IsChecked == true ? "Msix"
            : ChipScoop?.IsChecked == true ? "Scoop"
            : ChipChoco?.IsChecked == true ? "Chocolatey"
            : "All";

        var list = _allRows.Where(r =>
        {
            if (!showSys && r.App.IsSystemComponent) return false;
            if (srcTag != "All" && !r.App.Source.ToString().Equals(srcTag, StringComparison.OrdinalIgnoreCase)) return false;
            if (!string.IsNullOrWhiteSpace(q))
            {
                return r.App.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                       r.App.Publisher.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                       r.App.Version.Contains(q, StringComparison.OrdinalIgnoreCase);
            }
            return true;
        }).ToList();

        GridApps.ItemsSource = list;
        TxtAppsCount.Text = LocalizationService.Format("{0} program listeleniyor", "Showing {0} programs", list.Count);
    }

    private void FilterChanged(object sender, RoutedEventArgs e) => ApplyAppFilter();
    private void TxtAppSearch_TextChanged(object sender, TextChangedEventArgs e) => ApplyAppFilter();
    private async void BtnRefreshApps_Click(object sender, RoutedEventArgs e) => await RefreshInstalledAppsAsync();

    private void BtnExportApps_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "HTML Report (*.html)|*.html|CSV (*.csv)|*.csv", FileName = "wincore-programs.html" };
        if (dlg.ShowDialog() != true) return;

        var apps = _allRows.Select(r => r.App).ToList();
        if (dlg.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
            AppExportService.ExportToCsv(apps, dlg.FileName);
        else
            AppExportService.ExportToHtml(apps, dlg.FileName);
        StudioLogService.Success("Uninstaller", $"Exported {apps.Count} programs to {dlg.FileName}");
    }

    private async void BtnInlineUninstall_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not InstalledAppDisplayRow row) return;
        await UninstallSingleWithReviewAsync(row.App);
    }

    public async Task UninstallSingleWithReviewAsync(InstalledApp app)
    {
        var ask = MessageBox.Show(
            LocalizationService.Format("'{0}' programını kaldırıp kalıntılarını taramak istiyor musunuz?", "Uninstall '{0}' and scan for leftovers?", app.Name),
            "WinCore Studio", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (ask != MessageBoxResult.Yes) return;

        _main.SetBusy(true, $"{app.Name}...");
        var res = await WinCore.Cleaner.Uninstall.UninstallExecutor.RunNativeUninstallerAsync(app, preferQuiet: false);
        StudioLogService.Info("Uninstaller", res.Summary);

        if (!res.Success)
        {
            _main.SetBusy(false, res.Summary);
            var fallback = MessageBox.Show(
                $"{res.Summary}\n\n" + LocalizationService.T("Zorla Kaldırma penceresini açmak ister misiniz?", "Open Forced Uninstall instead?"),
                "WinCore Studio", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (fallback == MessageBoxResult.Yes)
                OpenForcedUninstall(app);
            return;
        }

        var allApps = _allRows.Select(r => r.App).ToList();
        var scan = await _main.Context.LeftoverScanner.ScanAsync(app, allApps, new ScanOptions { Depth = ScanDepth.Moderate });
        _main.SetBusy(false, LocalizationService.T("Tarama tamamlandı.", "Scan complete."));

        if (scan.Items.Count > 0)
        {
            var review = new LeftoverReviewWindow(_main, app.Name, scan.Items, app.InstallLocation);
            review.ShowDialog();
        }
        await RefreshInstalledAppsAsync();
    }

    private async void BtnBatchUninstall_Click(object sender, RoutedEventArgs e)
    {
        var selected = _allRows.Where(r => r.IsChecked && r.CanUninstall).Select(r => r.App).ToList();
        if (selected.Count == 0) return;

        var ask = MessageBox.Show(
            LocalizationService.Format("{0} seçili programı toplu olarak kaldırmak istiyor musunuz?", "Batch uninstall {0} selected programs?", selected.Count),
            "WinCore Studio", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (ask != MessageBoxResult.Yes) return;

        var combinedLeftovers = new List<LeftoverItem>();
        var allApps = _allRows.Select(r => r.App).ToList();

        _main.SetBusy(true, LocalizationService.T("Toplu kaldırma çalışıyor...", "Running batch uninstall..."));
        foreach (var app in selected)
        {
            StudioLogService.Command("Uninstaller", $"Batch uninstalling {app.Name}");
            var uninstallRes = await WinCore.Cleaner.Uninstall.UninstallExecutor.RunNativeUninstallerAsync(app, preferQuiet: true);
            if (!uninstallRes.Success)
            {
                StudioLogService.Warn("Uninstaller", $"Skipped leftover scan for {app.Name}: {uninstallRes.Summary}");
                continue;
            }
            var scan = await _main.Context.LeftoverScanner.ScanAsync(app, allApps, new ScanOptions { Depth = ScanDepth.Moderate });
            combinedLeftovers.AddRange(scan.Items);
        }
        _main.SetBusy(false, LocalizationService.T("Toplu kaldırma tamamlandı.", "Batch uninstall complete."));

        if (combinedLeftovers.Count > 0)
        {
            var review = new LeftoverReviewWindow(_main, $"Batch ({selected.Count})", combinedLeftovers, null);
            review.ShowDialog();
        }
        await RefreshInstalledAppsAsync();
    }

    private async void BtnPreviewScan_Click(object sender, RoutedEventArgs e)
    {
        if (GridApps.SelectedItem is not InstalledAppDisplayRow row) return;
        _main.SetBusy(true, $"{row.App.Name}...");
        var scan = await _main.Context.LeftoverScanner.ScanAsync(row.App, _allRows.Select(r => r.App).ToList(), new ScanOptions { Depth = ScanDepth.Moderate });
        _main.SetBusy(false, LocalizationService.T("Önizleme hazır.", "Preview ready."));
        var review = new LeftoverReviewWindow(_main, row.App.Name, scan.Items, row.App.InstallLocation);
        review.ShowDialog();
    }

    private void BtnForceUninstall_Click(object sender, RoutedEventArgs e)
    {
        var selected = (GridApps.SelectedItem as InstalledAppDisplayRow)?.App;
        OpenForcedUninstall(selected);
    }

    private void OpenForcedUninstall(InstalledApp? app)
    {
        var win = new ForcedUninstallWindow(_main, app, _allRows.Select(r => r.App).ToList());
        if (win.ShowDialog() == true)
            _ = RefreshInstalledAppsAsync();
    }

    private async void BtnRefreshAppx_Click(object sender, RoutedEventArgs e)
    {
        _main.SetBusy(true, LocalizationService.T("AppX durumu taranıyor...", "Scanning AppX status..."));
        await _main.Context.AppxCatalog.RefreshInstalledStatusAsync(_main.Context.Catalog.AppxItems);
        _main.SetBusy(false, LocalizationService.T("Hazır.", "Ready."));
    }

    private void BtnAppxPreset_Click(object sender, RoutedEventArgs e)
    {
        if (!_main.Context.Catalog.Presets.TryGetValue("AppxDefault", out var keys)) return;
        var set = new HashSet<string>(keys, StringComparer.OrdinalIgnoreCase);
        foreach (var item in _main.Context.Catalog.AppxItems) item.IsSelected = set.Contains(item.Key);
    }

    private async void BtnRemoveAppx_Click(object sender, RoutedEventArgs e)
    {
        var sel = _main.Context.Catalog.AppxItems.Where(a => a.IsSelected).ToList();
        if (sel.Count == 0) return;
        if (!_main.EnsureAdminOrPrompt()) return;

        _main.SetBusy(true, LocalizationService.T("AppX kaldırılıyor...", "Removing AppX packages..."));
        var progress = new Progress<string>(l => StudioLogService.Info("AppX", l));
        var (ok, fail) = await _main.Context.AppxCatalog.RemoveSelectedAsync(sel, progress);
        _main.SetBusy(false, LocalizationService.Format("{0} kaldırıldı, {1} hata.", "{0} removed, {1} failed.", ok, fail));
    }

    private async void BtnReinstallAppx_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not AppxCatalogItem item) return;
        _main.SetBusy(true, $"Reinstalling {item.Content}...");
        var progress = new Progress<string>(l => StudioLogService.Info("AppX", l));
        var ok = await _main.Context.AppxCatalog.ReinstallItemAsync(item, progress);
        _main.SetBusy(false, ok ? LocalizationService.T("Yeniden kuruldu.", "Reinstalled.") : LocalizationService.T("Kurulamadı.", "Reinstall failed."));
    }

    private async void BtnScanExt_Click(object sender, RoutedEventArgs e)
    {
        _main.SetBusy(true, LocalizationService.T("Tarayıcı eklentileri taranıyor...", "Scanning browser extensions..."));
        var exts = await _main.Context.BrowserExtensions.ScanAllAsync();
        GridExtensions.ItemsSource = exts;
        _main.SetBusy(false, LocalizationService.Format("{0} eklenti bulundu.", "Found {0} extensions.", exts.Count));
    }

    private void BtnRemoveExt_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not BrowserExtension ext) return;
        var ask = MessageBox.Show(
            LocalizationService.Format("'{0}' eklentisini karantina yedeğiyle kaldırmak istiyor musunuz?", "Remove extension '{0}' with quarantine backup?", ext.Name),
            "WinCore Studio", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (ask != MessageBoxResult.Yes) return;

        var res = _main.Context.BrowserExtensions.RemoveExtension(ext, _main.Context.Quarantine);
        StudioLogService.Info("Browsers", res.Summary);
        BtnScanExt_Click(sender, e);
    }
}
