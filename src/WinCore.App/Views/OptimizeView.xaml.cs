using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Microsoft.Win32;
using WinCore.Optimize.Models;
using WinCore.Optimize.Services;
using WinCore.Shared;

namespace WinCore.App.Views;

public partial class OptimizeView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private List<PerformanceSwitchItem> _boostSwitches = [];
    private List<PerformanceSwitchItem> _quickSettings = [];
    private List<TweakDefinition> _checkboxTweaks = [];
    private List<TweakDefinition> _toggleTweaks = [];
    private bool _loadedOnce;

    public OptimizeView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Performans & İnce Ayarlar", "Performance & Tweaks");
        TxtSub.Text = LocalizationService.T(
            "Wintoys oyun/performans anahtarları, 69 Windows ince ayarı, hazır profiller ve canlı sistem tercihleri",
            "Gaming/performance boost switches, 69 Windows tweaks, presets, and live system preferences");

        TabBoost.Header = LocalizationService.T("Performans & Oyun Boost", "Performance & Gaming Boost");
        TabTweaks.Header = LocalizationService.T("İnce Ayarlar & Profiller (69)", "Tweaks & Presets (69)");
        TabQuickPrefs.Header = LocalizationService.T("Hızlı Sistem Tercihleri", "Quick System Preferences");

        LblPowerPlan.Text = LocalizationService.T("Güç Planı:", "Power Plan:");
        BtnApplyPowerPlan.Content = LocalizationService.T("Uygula", "Apply");
        BtnUltPerf.Content = LocalizationService.T("+ Nihai Performans", "+ Ultimate Perf");
        BtnCleanRam.Content = LocalizationService.T("Anlık RAM Temizle", "Clean RAM Now");
        BtnResetGpu.Content = LocalizationService.T("GPU Sürücüsünü Yenile", "Restart GPU Driver");
        BtnRestartExplorer.Content = LocalizationService.T("Explorer Yenile", "Restart Explorer");
        BtnFlushDns.Content = LocalizationService.T("DNS Temizle", "Flush DNS");

        TxtTweakSearch.Tag = LocalizationService.T("İnce ayar ara...", "Search tweaks...");
        BtnPresetStandard.Content = LocalizationService.T("Standart Profil", "Standard Preset");
        BtnPresetMinimal.Content = "Minimal";
        BtnPresetAdvanced.Content = LocalizationService.T("Gelişmiş", "Advanced");
        BtnClearTweaks.Content = LocalizationService.T("Temizle", "Clear");
        BtnImportTweaks.Content = LocalizationService.T("İçe Aktar (JSON)", "Import JSON");
        BtnExportTweaks.Content = LocalizationService.T("Dışa Aktar (JSON)", "Export JSON");
        BtnUndoTweaks.Content = LocalizationService.T("Seçilenleri Geri Al", "Undo Selected");
        BtnApplyTweaks.Content = LocalizationService.T("Seçilen İnce Ayarları Uygula", "Apply Selected Tweaks");

        ColTwkCat.Header = LocalizationService.T("Kategori", "Category");
        ColTwkName.Header = LocalizationService.T("İnce Ayar", "Tweak");
        ColTwkDesc.Header = LocalizationService.T("Açıklama", "Description");
        ColTwkStatus.Header = LocalizationService.T("Durum", "Status");

        LblQuickDesktop.Text = LocalizationService.T("Masaüstü, Gezgin ve Gizlilik Anahtarları", "Desktop, Explorer & Privacy Switches");
        LblLiveToggles.Text = LocalizationService.T("WinUtil Canlı Tercihler (24 Anahtar)", "WinUtil Live Preferences (24 Toggles)");

        RefreshFilteredTweaks();
        ListBoostSwitches.ItemsSource = null;
        ListBoostSwitches.ItemsSource = _boostSwitches;
        ListQuickSettings.ItemsSource = null;
        ListQuickSettings.ItemsSource = _quickSettings;
        ListWinUtilToggles.ItemsSource = null;
        ListWinUtilToggles.ItemsSource = _toggleTweaks;
    }

    public async Task OnNavigatedToAsync()
    {
        if (_loadedOnce) return;
        _loadedOnce = true;

        _main.SetBusy(true, LocalizationService.T("İnce ayarlar ve sistem durumu taranıyor...", "Scanning tweaks and system state..."));
        try
        {
            _boostSwitches = _main.Context.Boost.BuildBoostSwitches();
            _quickSettings = _main.Context.Boost.BuildQuickSettings();
            _checkboxTweaks = _main.Context.Catalog.Tweaks.Where(t => t.Type.Equals("Checkbox", StringComparison.OrdinalIgnoreCase)).ToList();
            _toggleTweaks = _main.Context.Catalog.Tweaks.Where(t => t.Type.Equals("Toggle", StringComparison.OrdinalIgnoreCase)).ToList();

            await _main.Context.Tweaks.EvaluateAppliedStatesAsync(_main.Context.Catalog.Tweaks);
            var plans = await _main.Context.Boost.GetPowerPlansAsync();

            ListBoostSwitches.ItemsSource = _boostSwitches;
            ListQuickSettings.ItemsSource = _quickSettings;
            ListWinUtilToggles.ItemsSource = _toggleTweaks;
            CmbPowerPlan.ItemsSource = plans;
            CmbPowerPlan.SelectedItem = plans.FirstOrDefault(p => p.IsActive) ?? plans.FirstOrDefault();
            RefreshFilteredTweaks();
        }
        finally
        {
            _main.SetBusy(false, LocalizationService.T("İnce ayarlar hazır.", "Tweaks loaded."));
        }
    }

    private void RefreshFilteredTweaks()
    {
        if (!IsInitialized || GridTweaks is null || TxtTweaksCount is null) return;
        var q = TxtTweakSearch?.Text?.Trim() ?? string.Empty;
        var filtered = string.IsNullOrWhiteSpace(q)
            ? _checkboxTweaks
            : _checkboxTweaks.Where(t =>
                t.Content.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                t.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                t.CategoryDisplay.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

        GridTweaks.ItemsSource = filtered;
        TxtTweaksCount.Text = LocalizationService.Format("{0} ince ayar listeleniyor", "Showing {0} tweaks", filtered.Count);
    }

    private void TxtTweakSearch_TextChanged(object sender, TextChangedEventArgs e) => RefreshFilteredTweaks();

    private async void BoostSwitch_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton tb || tb.Tag is not PerformanceSwitchItem item) return;
        bool want = tb.IsChecked == true;
        bool ok = await _main.Context.Boost.ApplySwitchAsync(item.Id, want);
        if (!ok)
        {
            tb.IsChecked = !want;
            _main.EnsureAdminOrPrompt();
        }
        else
        {
            item.IsEnabled = want;
            StudioLogService.Success("Boost", $"{item.Title} -> {(want ? "ON" : "OFF")}");
        }
    }

    private async void QuickSetting_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton tb || tb.Tag is not PerformanceSwitchItem item) return;
        bool want = tb.IsChecked == true;
        bool ok = await _main.Context.Boost.ApplySwitchAsync(item.Id, want);
        if (ok)
        {
            item.IsEnabled = want;
            StudioLogService.Success("Prefs", $"{item.Title} -> {(want ? "ON" : "OFF")}");
        }
        else tb.IsChecked = !want;
    }

    private async void WinUtilToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton tb || tb.Tag is not TweakDefinition tweak) return;
        bool want = tb.IsChecked == true;
        bool ok = await _main.Context.Tweaks.TogglePreferenceAsync(tweak, want);
        if (!ok)
        {
            tb.IsChecked = !want;
            _main.EnsureAdminOrPrompt();
        }
        else StudioLogService.Success("Toggle", $"{tweak.Content} -> {(want ? "ON" : "OFF")}");
    }

    private async void BtnApplyPowerPlan_Click(object sender, RoutedEventArgs e)
    {
        if (CmbPowerPlan.SelectedItem is not PowerPlanItem plan) return;
        bool ok = await _main.Context.Boost.SetPowerPlanAsync(plan.Guid);
        if (ok)
        {
            StudioLogService.Success("Power", $"Active power plan: {plan.Name}");
            var plans = await _main.Context.Boost.GetPowerPlansAsync();
            CmbPowerPlan.ItemsSource = plans;
            CmbPowerPlan.SelectedItem = plans.FirstOrDefault(p => p.IsActive);
        }
    }

    private async void BtnUltPerf_Click(object sender, RoutedEventArgs e)
    {
        if (!_main.EnsureAdminOrPrompt()) return;
        var res = await _main.Context.Tweaks.AddUltimatePerformancePlanAsync();
        StudioLogService.Info("Power", res.StandardOutput);
        var plans = await _main.Context.Boost.GetPowerPlansAsync();
        CmbPowerPlan.ItemsSource = plans;
        CmbPowerPlan.SelectedItem = plans.FirstOrDefault(p => p.IsActive);
    }

    private void BtnCleanRam_Click(object sender, RoutedEventArgs e)
    {
        var (trimmed, freed) = _main.Context.Boost.CleanRamWorkingSets();
        var msg = LocalizationService.Format(
            "{0} işlem optimize edildi, yaklaşık {1} RAM serbest bırakıldı.",
            "Trimmed {0} processes, reclaimed approx. {1} RAM.",
            trimmed, ByteFormatter.FormatBytes(freed));
        StudioLogService.Success("Boost", msg);
        MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnResetGpu_Click(object sender, RoutedEventArgs e)
    {
        _main.Context.Boost.RestartGpuDriver();
        StudioLogService.Info("Boost", "GPU driver reset shortcut (Win+Ctrl+Shift+B) sent.");
    }

    private void BtnRestartExplorer_Click(object sender, RoutedEventArgs e)
    {
        _main.Context.Boost.RestartExplorer();
        StudioLogService.Info("Boost", "Windows Explorer restarted.");
    }

    private async void BtnFlushDns_Click(object sender, RoutedEventArgs e)
    {
        var res = await _main.Context.Boost.FlushDnsAsync();
        StudioLogService.Success("DNS", res.StandardOutput);
    }

    private void ApplyPreset(string presetName)
    {
        if (!_main.Context.Catalog.Presets.TryGetValue(presetName, out var keys)) return;
        var set = new HashSet<string>(keys, StringComparer.OrdinalIgnoreCase);
        foreach (var t in _checkboxTweaks) t.IsSelected = set.Contains(t.Key);
        StudioLogService.Info("Tweaks", $"Preset selected: {presetName} ({set.Count} items)");
    }

    private void BtnPresetStandard_Click(object sender, RoutedEventArgs e) => ApplyPreset("Standard");
    private void BtnPresetMinimal_Click(object sender, RoutedEventArgs e) => ApplyPreset("Minimal");
    private void BtnPresetAdvanced_Click(object sender, RoutedEventArgs e) => ApplyPreset("Advanced");
    private void BtnClearTweaks_Click(object sender, RoutedEventArgs e) { foreach (var t in _checkboxTweaks) t.IsSelected = false; }

    private async void BtnOosu_Click(object sender, RoutedEventArgs e)
    {
        _main.SetBusy(true, "O&O ShutUp10++...");
        var (ok, msg) = await _main.Context.Tweaks.LaunchOosu10Async();
        _main.SetBusy(false, msg);
        if (!ok) MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private async void BtnApplyTweaks_Click(object sender, RoutedEventArgs e)
    {
        var selected = _checkboxTweaks.Where(t => t.IsSelected).ToList();
        if (selected.Count == 0) return;
        if (!_main.EnsureAdminOrPrompt()) return;

        _main.SetBusy(true, LocalizationService.T("İnce ayarlar uygulanıyor...", "Applying tweaks..."));
        var progress = new Progress<string>(line => StudioLogService.Info("Tweaks", line));
        var (ok, fail) = await _main.Context.Tweaks.ApplyTweaksAsync(selected, progress);
        _main.SetBusy(false, LocalizationService.Format("{0} uygulandı, {1} hata.", "{0} applied, {1} failed.", ok, fail));
        if (ok > 0) _main.ShowRebootBanner();
    }

    private async void BtnUndoTweaks_Click(object sender, RoutedEventArgs e)
    {
        var selected = _checkboxTweaks.Where(t => t.IsSelected).ToList();
        if (selected.Count == 0) return;
        if (!_main.EnsureAdminOrPrompt()) return;

        _main.SetBusy(true, LocalizationService.T("İnce ayarlar geri alınıyor...", "Reverting tweaks..."));
        var progress = new Progress<string>(line => StudioLogService.Info("Tweaks", line));
        var (ok, fail) = await _main.Context.Tweaks.UndoTweaksAsync(selected, progress);
        _main.SetBusy(false, LocalizationService.Format("{0} geri alındı, {1} hata.", "{0} reverted, {1} failed.", ok, fail));
        if (ok > 0) _main.ShowRebootBanner();
    }

    private void BtnExportTweaks_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "JSON (*.json)|*.json", FileName = "wincore-tweaks.json" };
        if (dlg.ShowDialog() == true)
        {
            TweakEngineService.ExportConfigJson(_checkboxTweaks.Where(t => t.IsSelected).Select(t => t.Key), dlg.FileName);
            StudioLogService.Success("Tweaks", $"Exported selection to {dlg.FileName}");
        }
    }

    private void BtnImportTweaks_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "JSON (*.json)|*.json" };
        if (dlg.ShowDialog() == true)
        {
            var keys = new HashSet<string>(TweakEngineService.ImportConfigJson(dlg.FileName), StringComparer.OrdinalIgnoreCase);
            foreach (var t in _checkboxTweaks) t.IsSelected = keys.Contains(t.Key);
            StudioLogService.Success("Tweaks", $"Imported {keys.Count} keys.");
        }
    }
}
