using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using WinCore.Cleaner.Models;
using WinCore.Shared;

namespace WinCore.App.Views;

public partial class StartupView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private List<AutorunEntry> _entries = [];
    private bool _loadedOnce;

    public StartupView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Birleşik Başlangıç Yöneticisi", "Unified Startup Manager");
        TxtSub.Text = LocalizationService.T(
            "Kayıt Defteri (Run/RunOnce/Policies), Başlangıç Klasörleri, MSIX Görevleri ve Zamanlanmış Görevler — Görev Yöneticisi uyumlu",
            "Registry (Run/RunOnce/Policies), Startup Folders, MSIX Startup Tasks & Scheduled Tasks — Task Manager compatible");
        BtnRefresh.Content = LocalizationService.T("Yenile", "Refresh");
        TxtSearch.Tag = LocalizationService.T("Başlangıç öğesi ara...", "Search startup items...");
        ColToggle.Header = LocalizationService.T("Durum", "Status");
        ColName.Header = LocalizationService.T("Program", "Program");
        ColScope.Header = LocalizationService.T("Kaynak", "Source");
        ColCmd.Header = LocalizationService.T("Komut / Yol", "Command / Path");
        ColActions.Header = LocalizationService.T("İşlem", "Action");
        ApplyFilter();
    }

    public async Task OnNavigatedToAsync()
    {
        if (!_loadedOnce)
        {
            _loadedOnce = true;
            await RefreshAsync();
        }
    }

    private async Task RefreshAsync()
    {
        _main.SetBusy(true, LocalizationService.T("Başlangıç öğeleri taranıyor...", "Scanning startup items..."));
        _entries = (await Task.Run(() => _main.Context.Autorun.GetEntries())).ToList();
        ApplyFilter();
        _main.SetBusy(false, LocalizationService.T("Hazır.", "Ready."));
    }

    private void ApplyFilter()
    {
        if (!IsInitialized || GridStartup is null || TxtCount is null) return;
        var q = TxtSearch?.Text?.Trim() ?? string.Empty;
        var filtered = string.IsNullOrWhiteSpace(q)
            ? _entries
            : _entries.Where(e => e.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                  e.Command.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        GridStartup.ItemsSource = filtered;
        TxtCount.Text = LocalizationService.Format("{0} başlangıç öğesi", "{0} startup items", filtered.Count);
    }

    private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();
    private async void BtnRefresh_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    private void ToggleStartup_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton tb || tb.Tag is not AutorunEntry entry) return;
        bool want = tb.IsChecked == true;
        bool ok = _main.Context.Autorun.SetEnabled(entry, want);
        if (!ok)
        {
            tb.IsChecked = !want;
            MessageBox.Show(LocalizationService.T("Başlangıç durumu değiştirilemedi (Yönetici yetkisi gerekebilir).", "Failed to toggle startup entry (Admin may be required)."), "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        else
        {
            StudioLogService.Success("Startup", $"{entry.Name} -> {(want ? "Enabled" : "Disabled")}");
        }
    }

    private async void BtnDeleteStartup_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not AutorunEntry entry) return;
        var ask = MessageBox.Show(
            LocalizationService.Format("'{0}' başlangıç kaydını kalıcı olarak silmek istiyor musunuz?", "Permanently delete startup entry '{0}'?", entry.Name),
            "WinCore Studio", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (ask != MessageBoxResult.Yes) return;

        bool deleted = _main.Context.Autorun.DeleteEntry(entry);
        StudioLogService.Info("Startup", deleted ? $"Deleted: {entry.Name}" : $"Failed to delete: {entry.Name}");
        await RefreshAsync();
    }
}
