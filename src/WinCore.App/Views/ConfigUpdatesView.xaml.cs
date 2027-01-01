using System.Windows;
using System.Windows.Controls;
using WinCore.Cleaner.Tools;
using WinCore.Optimize.Services;
using WinCore.Shared;

namespace WinCore.App.Views;

public partial class ConfigUpdatesView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private readonly IReadOnlyList<WindowsToolItem> _allTools;
    private List<WinCore.Optimize.Models.WindowsServiceItem> _allServices = [];
    private bool _loadedOnce;

    public ConfigUpdatesView(MainWindow main)
    {
        _main = main;
        _allTools = WindowsToolsCatalog.GetAll();
        InitializeComponent();
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Yapılandırma, Güncelleme & Windows Araçları", "Configuration, Updates & Windows Tools");
        TxtSub.Text = LocalizationService.T(
            "İsteğe bağlı Windows bileşenleri (DISM), Güncelleme Profilleri, sistem onarımları ve 42+ yerleşik Windows aracı",
            "Optional Windows features (DISM), Update Profiles, system repairs, and 42+ built-in Windows tools");
        TabFeatures.Header = LocalizationService.T("Windows Özellikleri & DISM", "Windows Features & DISM");
        TabUpdates.Header = LocalizationService.T("Windows Update Profilleri", "Windows Update Profiles");
        TabTools.Header = LocalizationService.T("Onarımlar & 42+ Windows Aracı", "Repairs & 42+ Windows Tools");
        TabServices.Header = LocalizationService.T("Hizmetler (Wintoys)", "Services (Wintoys)");
        BtnLoadServices.Content = LocalizationService.T("Hizmetleri Tara", "Scan Services");
        TxtSvcSearch.Tag = LocalizationService.T("Hizmet adı veya görünen ad ara...", "Search service name or display name...");
        BtnSvcStart.Content = LocalizationService.T("Başlat", "Start");
        BtnSvcStop.Content = LocalizationService.T("Durdur", "Stop");
        BtnSvcRestart.Content = LocalizationService.T("Yeniden Başlat", "Restart");
        BtnSvcAuto.Content = LocalizationService.T("Otomatik", "Auto");
        BtnSvcManual.Content = LocalizationService.T("Elle", "Manual");
        BtnSvcDisable.Content = LocalizationService.T("Devre Dışı", "Disable");

        LblGameDvr.Text = LocalizationService.T("Xbox Game Bar / GameDVR Arka Plan Kaydı", "Xbox Game Bar / GameDVR Background Capture");
        LblOptFeat.Text = LocalizationService.T("İsteğe Bağlı Windows Özellikleri (WSL, Hyper-V, .NET, Sandbox...)", "Optional Windows Features (WSL, Hyper-V, .NET, Sandbox...)");
        BtnEnableWinFeatures.Content = LocalizationService.T("Seçili Özellikleri Etkinleştir", "Enable Selected Features");
        LblDismCaps.Text = LocalizationService.T("Kaldırılabilir Gömülü Windows Bileşenleri (DISM)", "Removable Windows Capabilities (DISM)");
        BtnLoadCaps.Content = LocalizationService.T("DISM Bileşenlerini Tara", "Scan DISM Capabilities");

        LblUpdSecTitle.Text = LocalizationService.T("Güvenlik Profili (Önerilen)", "Security Profile (Recommended)");
        LblUpdDefTitle.Text = LocalizationService.T("Varsayılan Ayarlar", "Default Settings");
        LblUpdDisTitle.Text = LocalizationService.T("Güncellemeleri Devre Dışı Bırak", "Disable Updates");
        BtnUpdSecurity.Content = LocalizationService.T("Güvenlik Profilini Uygula", "Apply Security Profile");
        BtnUpdDefault.Content = LocalizationService.T("Varsayılana Sıfırla", "Reset to Default");
        BtnUpdDisable.Content = LocalizationService.T("Güncellemeleri Kapat", "Disable Updates");

        TxtToolSearch.Tag = LocalizationService.T("42+ Windows aracı ve klasik panel içinde ara...", "Search 42+ Windows tools & legacy panels...");
        BtnGodMode.Content = LocalizationService.T("★ God Mode Oluştur", "★ Create God Mode");
        FilterTools();
    }

    public Task OnNavigatedToAsync()
    {
        if (!_loadedOnce)
        {
            _loadedOnce = true;
            GridWinFeatures.ItemsSource = _main.Context.Catalog.Features
                .Where(f => f.Type.Equals("Checkbox", StringComparison.OrdinalIgnoreCase))
                .ToList();
            RefreshGameDvrStatus();
            FilterTools();
        }
        return Task.CompletedTask;
    }

    private void RefreshGameDvrStatus()
    {
        var st = GameDvrService.GetStatus();
        TglGameDvr.IsChecked = st.IsEnabled;
        TxtGameDvrStatus.Text = st.Details;
    }

    private void TglGameDvr_Click(object sender, RoutedEventArgs e)
    {
        bool want = TglGameDvr.IsChecked == true;
        var res = GameDvrService.SetEnabled(want);
        StudioLogService.Info("GameDVR", res.Message);
        RefreshGameDvrStatus();
    }

    private async void BtnEnableWinFeatures_Click(object sender, RoutedEventArgs e)
    {
        if (!_main.EnsureAdminOrPrompt()) return;
        var sel = _main.Context.Catalog.Features.Where(f => f.IsSelected).ToList();
        if (sel.Count == 0) return;

        _main.SetBusy(true, LocalizationService.T("Windows özellikleri etkinleştiriliyor...", "Enabling Windows features..."));
        var progress = new Progress<string>(l => StudioLogService.Info("Features", l));
        var res = await _main.Context.Boost.EnableWindowsFeaturesAsync(sel, progress);
        _main.SetBusy(false, res.Success ? LocalizationService.T("Tamamlandı.", "Done.") : res.StandardError);
        if (res.Success) _main.ShowRebootBanner();
    }

    private async void BtnLoadCaps_Click(object sender, RoutedEventArgs e)
    {
        _main.SetBusy(true, LocalizationService.T("DISM bileşenleri taranıyor...", "Scanning DISM capabilities..."));
        try
        {
            var caps = await _main.Context.Capabilities.GetInstalledCapabilitiesAsync();
            GridCapabilities.ItemsSource = caps;
            StudioLogService.Success("DISM", $"Found {caps.Count} removable Windows capabilities.");
        }
        finally
        {
            _main.SetBusy(false, LocalizationService.T("Hazır.", "Ready."));
        }
    }

    private async void BtnRemoveCap_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not WindowsCapabilityItem cap) return;
        if (!_main.EnsureAdminOrPrompt()) return;

        var ask = MessageBox.Show(
            LocalizationService.Format("'{0}' bileşenini kaldırmak istiyor musunuz?", "Remove Windows capability '{0}'?", cap.DisplayName),
            "WinCore Studio", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (ask != MessageBoxResult.Yes) return;

        _main.SetBusy(true, $"DISM removing {cap.Name}...");
        var res = await _main.Context.Capabilities.RemoveCapabilityAsync(cap.Name);
        _main.SetBusy(false, res.Summary);
        StudioLogService.Info("DISM", res.Summary);
        if (res.Success) BtnLoadCaps_Click(sender, e);
    }

    private async Task ApplyUpdateProfileAsync(WindowsUpdateProfile profile)
    {
        if (!_main.EnsureAdminOrPrompt()) return;
        _main.SetBusy(true, $"Windows Update -> {profile}...");
        var progress = new Progress<string>(l => StudioLogService.Info("Updates", l));
        var res = await _main.Context.UpdateProfiles.ApplyProfileAsync(profile, progress);
        _main.SetBusy(false, res.Success ? res.StandardOutput : res.StandardError);
        MessageBox.Show(string.IsNullOrWhiteSpace(res.StandardOutput) ? res.StandardError : res.StandardOutput,
            "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void BtnUpdSecurity_Click(object sender, RoutedEventArgs e) => await ApplyUpdateProfileAsync(WindowsUpdateProfile.SecurityRecommended);
    private async void BtnUpdDefault_Click(object sender, RoutedEventArgs e) => await ApplyUpdateProfileAsync(WindowsUpdateProfile.Default);
    private async void BtnUpdDisable_Click(object sender, RoutedEventArgs e)
    {
        var ask = MessageBox.Show(
            LocalizationService.T("Windows Update servislerini devre dışı bırakmak istediğinize emin misiniz?", "Are you sure you want to disable Windows Update services?"),
            "WinCore Studio", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (ask == MessageBoxResult.Yes)
            await ApplyUpdateProfileAsync(WindowsUpdateProfile.Disabled);
    }

    private async void BtnRepair_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string actionId) return;
        if (actionId != "autologon" && !_main.EnsureAdminOrPrompt()) return;

        _main.SetBusy(true, $"Running {actionId}...");
        var progress = new Progress<string>(l => StudioLogService.Info("Repair", l));
        var res = await _main.Context.Boost.RunMaintenanceActionAsync(actionId, progress);
        _main.SetBusy(false, res.Success ? LocalizationService.T("Tamamlandı.", "Done.") : res.StandardError);
        MessageBox.Show(string.IsNullOrWhiteSpace(res.StandardOutput) ? (res.Success ? "OK" : res.StandardError) : res.StandardOutput,
            "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnGodMode_Click(object sender, RoutedEventArgs e)
    {
        var path = WindowsToolsCatalog.CreateGodModeFolder();
        StudioLogService.Success("Tools", $"God Mode created: {path}");
        MessageBox.Show(
            LocalizationService.Format("Masaüstünde God Mode klasörü oluşturuldu:\n{0}", "God Mode folder created on Desktop:\n{0}", path),
            "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void FilterTools()
    {
        if (!IsInitialized || ListTools is null || TxtToolsCount is null) return;
        var q = TxtToolSearch?.Text?.Trim() ?? string.Empty;
        var filtered = string.IsNullOrWhiteSpace(q)
            ? _allTools
            : _allTools.Where(t =>
                t.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                t.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                t.Category.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

        ListTools.ItemsSource = filtered;
        TxtToolsCount.Text = LocalizationService.Format("{0} araç", "{0} tools", filtered.Count);
    }

    private void TxtToolSearch_TextChanged(object sender, TextChangedEventArgs e) => FilterTools();

    private void BtnLaunchTool_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is WindowsToolItem tool)
        {
            try { WindowsToolsCatalog.Launch(tool); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }
    }

    private async void BtnLoadServices_Click(object sender, RoutedEventArgs e)
    {
        _main.SetBusy(true, LocalizationService.T("Windows hizmetleri okunuyor...", "Querying Windows services..."));
        try
        {
            _allServices = await _main.Context.ServicesManager.GetServicesAsync();
            FilterServices();
            StudioLogService.Success("Services", $"Loaded {_allServices.Count} Windows services.");
        }
        finally
        {
            _main.SetBusy(false, LocalizationService.T("Hazır.", "Ready."));
        }
    }

    private void FilterServices()
    {
        if (!IsInitialized || GridServices is null || TxtSvcCount is null) return;
        var q = TxtSvcSearch?.Text?.Trim() ?? "";
        int mode = CmbSvcFilter?.SelectedIndex ?? 0;
        var filtered = _allServices.Where(s =>
        {
            if (mode == 1 && !s.Status.Equals("Running", StringComparison.OrdinalIgnoreCase)) return false;
            if (mode == 2 && !s.Status.Equals("Stopped", StringComparison.OrdinalIgnoreCase)) return false;
            if (!string.IsNullOrWhiteSpace(q))
            {
                return s.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                       s.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase);
            }
            return true;
        }).ToList();

        GridServices.ItemsSource = filtered;
        TxtSvcCount.Text = LocalizationService.Format("{0} hizmet", "{0} services", filtered.Count);
    }

    private void TxtSvcSearch_TextChanged(object sender, TextChangedEventArgs e) => FilterServices();
    private void SvcFilterChanged(object sender, SelectionChangedEventArgs e) => FilterServices();

    private async Task RunServiceActionAsync(Func<string, Task<(bool Success, string Message)>> action)
    {
        if (GridServices.SelectedItem is not WinCore.Optimize.Models.WindowsServiceItem svc) return;
        if (!_main.EnsureAdminOrPrompt()) return;
        var (ok, msg) = await action(svc.Name);
        StudioLogService.Info("Services", msg);
        if (!ok) MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
        else BtnLoadServices_Click(this, new RoutedEventArgs());
    }

    private async void BtnSvcStart_Click(object sender, RoutedEventArgs e) => await RunServiceActionAsync(n => _main.Context.ServicesManager.StartServiceAsync(n));
    private async void BtnSvcStop_Click(object sender, RoutedEventArgs e) => await RunServiceActionAsync(n => _main.Context.ServicesManager.StopServiceAsync(n));
    private async void BtnSvcRestart_Click(object sender, RoutedEventArgs e) => await RunServiceActionAsync(n => _main.Context.ServicesManager.RestartServiceAsync(n));
    private async void BtnSvcAuto_Click(object sender, RoutedEventArgs e) => await RunServiceActionAsync(n => _main.Context.ServicesManager.SetStartupTypeAsync(n, "auto"));
    private async void BtnSvcManual_Click(object sender, RoutedEventArgs e) => await RunServiceActionAsync(n => _main.Context.ServicesManager.SetStartupTypeAsync(n, "demand"));
    private async void BtnSvcDisable_Click(object sender, RoutedEventArgs e) => await RunServiceActionAsync(n => _main.Context.ServicesManager.SetStartupTypeAsync(n, "disabled"));
}
