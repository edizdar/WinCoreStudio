using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using WinCore.App.Views.Dialogs;
using WinCore.Cleaner.Cleaner;
using WinCore.Cleaner.Models;
using WinCore.Shared;

namespace WinCore.App.Views;

public partial class CleanerView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private List<JunkCategory> _junkCategories = [];
    private List<RegistryCleanCategory> _regCategories = [];
    private List<RegistryIssueItem> _regIssues = [];
    private bool _loadedOnce;

    public CleanerView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Derin Temizlik, Kayıt Defteri & Bakım", "Deep Clean, Registry & Maintenance");
        TxtSub.Text = LocalizationService.T(
            "Çöp dosya/önbellek temizliği, karantina yedekli kayıt defteri temizleyici, DriverStore/WinSxS/TRIM bakımı ve Uzman araçları",
            "Junk & cache cleaner, quarantine-backed registry cleaner, DriverStore/WinSxS/TRIM maintenance & Expert tools");
        TabJunk.Header = LocalizationService.T("Çöp Dosyalar & Önbellek", "Junk & Cache");
        TabRegistry.Header = LocalizationService.T("Kayıt Defteri Temizleyici", "Registry Cleaner");
        TabMaint.Header = LocalizationService.T("Gelişmiş Bakım (DriverStore / WinSxS / TRIM)", "Advanced Maintenance");
        TabExpertTools.Header = LocalizationService.T("Uzman: Öğütücü & İzleyici & Kurallar", "Expert: Shredder, Tracer & Rules");
        TabExpertTools.Visibility = App.Settings.IsExpertMode ? Visibility.Visible : Visibility.Collapsed;
        if (!App.Settings.IsExpertMode && TabExpertTools.IsSelected && TabExpertTools.Parent is TabControl tc)
            tc.SelectedIndex = 0;

        BtnJunkRec.Content = LocalizationService.T("Önerilenler", "Recommended");
        BtnJunkAll.Content = LocalizationService.T("Tümünü Seç", "Select All");
        BtnJunkScan.Content = LocalizationService.T("Seçilenleri Tara", "Scan Selected");
        BtnJunkClean.Content = LocalizationService.T("Seçilenleri Temizle", "Clean Selected");
        BtnRegScan.Content = LocalizationService.T("Kayıt Defterini Tara", "Scan Registry");
        BtnRegClean.Content = LocalizationService.T("Seçili Kayıtları Temizle", "Clean Selected Entries");
    }

    public Task OnNavigatedToAsync()
    {
        if (!_loadedOnce)
        {
            _loadedOnce = true;
            _junkCategories = JunkCleanerService.BuildCategories();
            _regCategories = RegistryCleanerService.BuildCategories();
            GridJunk.ItemsSource = _junkCategories;
            GridRules.ItemsSource = _main.Context.Rules.LoadAllRules();
            GridTraces.ItemsSource = _main.Context.InstallMonitor.ListTraces();
        }
        return Task.CompletedTask;
    }

    private void BtnJunkRec_Click(object sender, RoutedEventArgs e)
    {
        foreach (var c in _junkCategories) c.IsSelected = c.DefaultSelected;
    }

    private void BtnJunkAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var c in _junkCategories) c.IsSelected = true;
    }

    private async void BtnJunkScan_Click(object sender, RoutedEventArgs e)
    {
        _main.SetBusy(true, LocalizationService.T("Çöp dosyalar taranıyor...", "Scanning junk files..."));
        await _main.Context.JunkCleaner.ScanCategoriesAsync(_junkCategories, onlySelected: true);
        long total = _junkCategories.Where(c => c.IsSelected).Sum(c => c.TotalBytes);
        TxtJunkSummary.Text = LocalizationService.Format("Temizlenebilir alan: {0}", "Reclaimable space: {0}", ByteFormatter.FormatBytes(total));
        _main.SetBusy(false, TxtJunkSummary.Text);
    }

    private async void BtnJunkClean_Click(object sender, RoutedEventArgs e)
    {
        _main.SetBusy(true, LocalizationService.T("Temizleniyor...", "Cleaning..."));
        var res = await _main.Context.JunkCleaner.CleanSelectedAsync(_junkCategories);
        var summary = LocalizationService.Format("{0} dosya temizlendi ({1} alan açıldı).", "Cleaned {0} files ({1} freed).", res.DeletedFiles, res.FormattedFreed);
        _main.SetBusy(false, summary);
        StudioLogService.Success("Cleaner", summary);
        MessageBox.Show(summary, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Information);
        await _main.Context.JunkCleaner.ScanCategoriesAsync(_junkCategories, onlySelected: true);
    }

    private async void BtnRegScan_Click(object sender, RoutedEventArgs e)
    {
        _main.SetBusy(true, LocalizationService.T("Kayıt defteri taranıyor...", "Scanning registry..."));
        _regIssues = await _main.Context.RegistryCleaner.ScanAsync(_regCategories);
        GridRegIssues.ItemsSource = _regIssues;
        TxtRegCount.Text = LocalizationService.Format("{0} kayıt defteri artığı bulundu.", "Found {0} registry issues.", _regIssues.Count);
        _main.SetBusy(false, TxtRegCount.Text);
    }

    private async void BtnRegClean_Click(object sender, RoutedEventArgs e)
    {
        var sel = _regIssues.Where(i => i.IsSelected).ToList();
        if (sel.Count == 0) return;

        _main.SetBusy(true, LocalizationService.T("Kayıt defteri temizleniyor...", "Cleaning registry..."));
        var res = await _main.Context.RegistryCleaner.CleanSelectedAsync(sel, backupToQuarantine: ChkRegBackup.IsChecked == true, quarantineManager: _main.Context.Quarantine);
        _main.SetBusy(false, res.Summary);
        StudioLogService.Success("Registry", res.Summary);
        MessageBox.Show(res.Summary, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Information);
        BtnRegScan_Click(sender, e);
    }

    private async void BtnMaintAction_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string actionId) return;
        if (actionId != "icon_cache" && !_main.EnsureAdminOrPrompt()) return;

        _main.SetBusy(true, $"Running {actionId}...");
        var progress = new Progress<string>(l => StudioLogService.Info("Maintenance", l));
        var res = await _main.Context.Boost.RunMaintenanceActionAsync(actionId, progress);
        _main.SetBusy(false, res.Success ? LocalizationService.T("Tamamlandı.", "Done.") : res.StandardError);
        MessageBox.Show(string.IsNullOrWhiteSpace(res.StandardOutput) ? (res.Success ? "OK" : res.StandardError) : res.StandardOutput,
            "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnShredPick_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog();
        if (dlg.ShowDialog() == true) TxtShredTarget.Text = dlg.FileName;
    }

    private async void BtnShredRun_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtShredTarget.Text)) return;
        var ask = MessageBox.Show(
            LocalizationService.Format("'{0}' KALICI olarak yok edilecek ve geri getirilemeyecektir. Emin misiniz?", "'{0}' will be PERMANENTLY shredded and unrecoverable. Continue?", TxtShredTarget.Text),
            "WinCore Studio", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (ask != MessageBoxResult.Yes) return;

        var mode = CmbShredMode.SelectedIndex switch
        {
            0 => ShredPassMode.Fast1Pass,
            2 => ShredPassMode.Maximum7Pass,
            _ => ShredPassMode.Dod3Pass
        };
        _main.SetBusy(true, "Shredding...");
        var res = await _main.Context.FileShredder.ShredAsync([TxtShredTarget.Text], mode);
        _main.SetBusy(false, res.Summary);
        StudioLogService.Warn("Shredder", res.Summary);
        MessageBox.Show(res.Summary, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Information);
        TxtShredTarget.Clear();
    }

    private async void BtnTraceStart_Click(object sender, RoutedEventArgs e)
    {
        var name = string.IsNullOrWhiteSpace(TxtTraceName.Text) ? $"Trace_{DateTime.Now:HHmmss}" : TxtTraceName.Text.Trim();
        await _main.Context.InstallMonitor.StartMonitoringAsync(name);
        BtnTraceStart.IsEnabled = false;
        BtnTraceStop.IsEnabled = true;
        StudioLogService.Info("Tracer", $"Install monitoring started: {name}");
    }

    private async void BtnTraceStop_Click(object sender, RoutedEventArgs e)
    {
        var trace = await _main.Context.InstallMonitor.StopAndSaveAsync();
        BtnTraceStart.IsEnabled = true;
        BtnTraceStop.IsEnabled = false;
        GridTraces.ItemsSource = _main.Context.InstallMonitor.ListTraces();
        StudioLogService.Success("Tracer", $"Trace saved: {trace.TraceName} ({trace.AddedFiles.Count} files, {trace.AddedDirectories.Count} dirs)");
    }

    private void BtnUninstallTrace_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not InstallTrace trace) return;
        var items = WinCore.Cleaner.Tracing.InstallMonitorService.ConvertTraceToLeftovers(trace);
        var review = new LeftoverReviewWindow(_main, trace.TraceName, items, null);
        review.ShowDialog();
    }
}
