using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using WinCore.Optimize.Models;
using WinCore.Optimize.Services;
using WinCore.Shared;

namespace WinCore.App.Views;

public partial class AppStoreView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private bool _loadedOnce;

    public AppStoreView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Uygulama Mağazası (240+)", "App Store (240+ Apps)");
        TxtSub.Text = LocalizationService.T(
            "WinGet / Chocolatey ile 240 popüler uygulama kurulumu ve canlı github.com/edizdar açık kaynak kataloğu",
            "Bulk install 240 popular apps via WinGet / Chocolatey plus live github.com/edizdar open-source catalog");
        TabCatalog.Header = LocalizationService.T("Popüler Uygulamalar (240+)", "Popular Apps (240+)");
        TabMyApps.Header = LocalizationService.T("Uygulamalarım (github.com/edizdar)", "My Apps (github.com/edizdar)");
        TxtAppSearch.Tag = LocalizationService.T("Uygulama ara...", "Search apps...");
        BtnDetectInstalled.Content = LocalizationService.T("Kurulu Olanları Tara", "Detect Installed");
        BtnClearApps.Content = LocalizationService.T("Seçimi Temizle", "Clear Selection");
        BtnUninstallApps.Content = LocalizationService.T("Seçilenleri Kaldır", "Uninstall Selected");
        BtnUpgradeApps.Content = LocalizationService.T("Seçilenleri Güncelle", "Upgrade Selected");
        BtnInstallApps.Content = LocalizationService.T("Seçilenleri Kur", "Install Selected");
        BtnFetchMyApps.Content = LocalizationService.T("Kataloğu Yükle / Yenile", "Load / Refresh Catalog");
        TxtMyAppsInfo.Text = LocalizationService.T(
            "Erol Dizdar açık kaynaklı GitHub projeleri (rate-limit olmadan canlı çekilir).",
            "Erol Dizdar open-source GitHub releases (fetched live without API rate limits).");
        ColAppName.Header = LocalizationService.T("Uygulama", "Application");
        ColAppCat.Header = LocalizationService.T("Kategori", "Category");
        ColAppDesc.Header = LocalizationService.T("Açıklama", "Description");
        ColAppInst.Header = LocalizationService.T("Kurulu", "Installed");

        PopulateCategories();
        ApplyFilter();
    }

    public Task OnNavigatedToAsync()
    {
        if (!_loadedOnce)
        {
            _loadedOnce = true;
            PopulateCategories();
            ApplyFilter();
        }

        if (GridMyApps.ItemsSource is null)
        {
            var cached = _main.Context.MyApps.TryGetCached();
            if (cached is { Count: > 0 })
                GridMyApps.ItemsSource = cached;
            else
                _ = LoadMyAppsIntoGridAsync(forceRefresh: false, showBusy: false);
        }

        return Task.CompletedTask;
    }

    private void PopulateCategories()
    {
        var allLabel = LocalizationService.T("Tüm Kategoriler", "All Categories");
        var cats = _main.Context.Catalog.Applications
            .Select(a => a.Category)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .OrderBy(c => c)
            .ToList();
        cats.Insert(0, allLabel);
        CmbAppCategory.ItemsSource = cats;
        if (CmbAppCategory.SelectedIndex < 0) CmbAppCategory.SelectedIndex = 0;
    }

    private void ApplyFilter()
    {
        if (!IsInitialized || GridCatalogApps is null || CmbAppCategory is null || ChkFossOnly is null) return;
        var apps = _main.Context.Catalog.Applications.AsEnumerable();
        var q = TxtAppSearch?.Text?.Trim() ?? string.Empty;
        if (CmbAppCategory.SelectedIndex > 0 && CmbAppCategory.SelectedItem is string cat)
            apps = apps.Where(a => a.Category.Equals(cat, StringComparison.OrdinalIgnoreCase));
        if (ChkFossOnly.IsChecked == true)
            apps = apps.Where(a => a.IsFoss);
        if (!string.IsNullOrWhiteSpace(q))
            apps = apps.Where(a =>
                a.Content.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                a.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                a.WingetId.Contains(q, StringComparison.OrdinalIgnoreCase));

        var list = apps.ToList();
        GridCatalogApps.ItemsSource = list;
        TxtAppsSummary.Text = LocalizationService.Format("{0} uygulama listeleniyor", "Showing {0} apps", list.Count);
    }

    private void FilterChanged(object sender, RoutedEventArgs e) => ApplyFilter();
    private void CmbAppCategory_SelectionChanged(object sender, SelectionChangedEventArgs e) => ApplyFilter();
    private void TxtAppSearch_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();
    private void BtnClearApps_Click(object sender, RoutedEventArgs e) { foreach (var a in _main.Context.Catalog.Applications) a.IsSelected = false; }

    private bool UseChoco => CmbPkgMgr.SelectedIndex == 1;

    private async void BtnDetectInstalled_Click(object sender, RoutedEventArgs e)
    {
        _main.SetBusy(true, LocalizationService.T("Kurulu paketler taranıyor...", "Detecting installed packages..."));
        try
        {
            var found = await _main.Context.AppInstaller.DetectInstalledIdsAsync(_main.Context.Catalog.Applications, UseChoco);
            StudioLogService.Success("Apps", $"Detected {found.Count} installed catalog apps.");
        }
        finally
        {
            _main.SetBusy(false, LocalizationService.T("Tarama tamamlandı.", "Scan complete."));
        }
    }

    private async Task RunPackageBatchAsync(PackageAction action)
    {
        var selected = _main.Context.Catalog.Applications.Where(a => a.IsSelected).ToList();
        if (selected.Count == 0) return;

        _main.SetBusy(true, $"{action} ({selected.Count})...");
        var progress = new Progress<string>(line => StudioLogService.Info("Apps", line));
        var (ok, skipped, failed) = await _main.Context.AppInstaller.ExecuteBatchAsync(selected, action, UseChoco, progress);
        var msg = LocalizationService.Format(
            "Tamamlandı: {0} başarılı, {1} atlandı, {2} hata.",
            "Finished: {0} succeeded, {1} skipped, {2} failed.", ok, skipped, failed);
        _main.SetBusy(false, msg);
        MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void BtnInstallApps_Click(object sender, RoutedEventArgs e) => await RunPackageBatchAsync(PackageAction.Install);
    private async void BtnUpgradeApps_Click(object sender, RoutedEventArgs e) => await RunPackageBatchAsync(PackageAction.Upgrade);
    private async void BtnUninstallApps_Click(object sender, RoutedEventArgs e) => await RunPackageBatchAsync(PackageAction.Uninstall);

    private async void BtnFetchMyApps_Click(object sender, RoutedEventArgs e)
    {
        await LoadMyAppsIntoGridAsync(forceRefresh: true, showBusy: true);
    }

    private async Task LoadMyAppsIntoGridAsync(bool forceRefresh, bool showBusy)
    {
        if (showBusy)
            _main.SetBusy(true, LocalizationService.T("github.com/edizdar kataloğu yükleniyor...", "Loading github.com/edizdar catalog..."));
        try
        {
            var repos = await _main.Context.MyApps.FetchCatalogAsync(forceRefresh: forceRefresh);
            GridMyApps.ItemsSource = repos;
            StudioLogService.Success("MyApps", $"Loaded {repos.Count} repositories from github.com/edizdar.");
        }
        catch (Exception ex)
        {
            if (showBusy)
                MessageBox.Show(ex.Message, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            if (showBusy)
                _main.SetBusy(false, LocalizationService.T("Hazır.", "Ready."));
        }
    }

    private async void BtnDownloadMyApp_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not MyAppRepoItem repo) return;
        _main.SetBusy(true, $"{repo.PreferredAssetName}...");
        try
        {
            var path = await _main.Context.MyApps.DownloadAssetAsync(repo);
            StudioLogService.Success("MyApps", $"Downloaded: {path}");
            var open = MessageBox.Show(
                LocalizationService.Format("İndirildi: {0}\n\nDosya konumunu açmak ister misiniz?", "Downloaded: {0}\n\nOpen file location?", path),
                "WinCore Studio", MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (open == MessageBoxResult.Yes)
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _main.SetBusy(false, LocalizationService.T("Hazır.", "Ready."));
        }
    }

    private void BtnOpenMyAppRepo_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is MyAppRepoItem repo)
            Process.Start(new ProcessStartInfo(repo.RepoUrl) { UseShellExecute = true });
    }
}
