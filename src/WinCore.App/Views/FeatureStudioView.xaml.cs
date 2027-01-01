using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Albacore.ViVe.NativeEnums;
using Microsoft.Win32;
using WinCore.Features.Models;
using WinCore.Features.Services;
using WinCore.Shared;

namespace WinCore.App.Views;

public partial class FeatureStudioView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private List<CuratedFeature> _curated = [];
    private List<FeatureItem> _allItems = [];
    private bool _loadedOnce;

    public FeatureStudioView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
        PopulateLocalizedCombos();
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Windows 11 Özellik Stüdyosu (Albacore.ViVe)", "Windows 11 Feature Studio (Albacore.ViVe)");
        TxtSub.Text = LocalizationService.Format(
            "22 popüler gizli özellik kataloğu, {0:N0} özellik sözlüğü, JSON yedekleme ve LKG onarımı",
            "22 curated hidden features, {0:N0}-entry dictionary, JSON backup & LKG repair",
            _main.Context.ViVe.DictionaryCount);
        BtnRefreshVive.Content = LocalizationService.T("Yenile", "Refresh");
        TabCurated.Header = LocalizationService.T("Popüler Özellikler (22+)", "Popular Features (22+)");
        TabAllFeatures.Header = LocalizationService.T("Tüm Özellikler (17.000+)", "All Features (17,000+)");
        TabBackup.Header = LocalizationService.T("Yedekleme & LKG Bakım", "Backup & LKG Maintenance");
        TabSubs.Header = LocalizationService.T("Abonelikler (Uzman)", "Subscriptions (Expert)");
        TabSubs.Visibility = App.Settings.IsExpertMode ? Visibility.Visible : Visibility.Collapsed;
        if (!App.Settings.IsExpertMode && TabSubs.IsSelected && TabSubs.Parent is TabControl tc)
            tc.SelectedIndex = 0;

        TxtCuratedSearch.Tag = LocalizationService.T("Katalogda ara (örn. pil, başlat, recall)...", "Search catalog (e.g. battery, start, recall)...");
        TxtFeatureInput.Tag = LocalizationService.T("Özellik ID veya adı (virgülle ayırabilirsiniz)...", "Feature ID or name (comma-separated)...");
        TxtAllSearch.Tag = LocalizationService.T("ID, ad veya özet ara...", "Search ID, name or summary...");
        BtnQuickEnable.Content = LocalizationService.T("Etkinleştir", "Enable");
        BtnQuickDisable.Content = LocalizationService.T("Devre Dışı", "Disable");
        BtnQuickReset.Content = LocalizationService.T("Sıfırla", "Reset");
        BtnQuickQuery.Content = LocalizationService.T("Sorgula", "Query");
        ChkHideMaint.Content = LocalizationService.T("Bakım/Bugfix Gizle", "Hide Maintenance/Bugfix");
        ExpAdv.Header = LocalizationService.T("Gelişmiş Seçenekler (Depo, Öncelik, Variant, Deney)", "Advanced Options (Store, Priority, Variant, Experiment)");
        LblExport.Text = LocalizationService.T("JSON Yedeği Dışa Aktar", "Export JSON Backup");
        BtnExportVive.Content = LocalizationService.T("Yedek Kaydet (.json)", "Save Backup (.json)");
        LblImport.Text = LocalizationService.T("JSON Yedeğinden Geri Yükle", "Import JSON Backup");
        ChkImportReplace.Content = LocalizationService.T("Önce mevcut özel ayarları sıfırla", "Reset existing overrides first");
        BtnImportVive.Content = LocalizationService.T("Yedek Yükle (.json)", "Load Backup (.json)");
        LblLkgCard.Text = LocalizationService.T("LKG & Öncelik Onarımı", "LKG & Priority Repair");
        BtnFixLkg.Content = LocalizationService.T("LKG Deposunu Onar", "Fix LKG Store");
        BtnFixPrio.Content = LocalizationService.T("Servis Önceliğini Düzelt", "Fix Service Priority");
        LblFullReset.Text = LocalizationService.T("Tehlikeli Bölge — Tam Sıfırlama", "Danger Zone — Full Reset");
        BtnFullReset.Content = LocalizationService.T("Tüm Özel Özellikleri Sıfırla", "Full Reset Custom Features");

        PopulateLocalizedCombos();
        FilterCurated();
        FilterAllFeatures();
    }

    private void PopulateLocalizedCombos()
    {
        int prevCat = Math.Max(0, CmbCuratedCat.SelectedIndex);
        CmbCuratedCat.ItemsSource = new[]
        {
            LocalizationService.T("Tüm Kategoriler", "All Categories"),
            FeatureCategories.GetCategoryName("StartMenu"),
            FeatureCategories.GetCategoryName("TaskbarPower"),
            FeatureCategories.GetCategoryName("FileExplorer"),
            FeatureCategories.GetCategoryName("Desktop"),
            FeatureCategories.GetCategoryName("AI"),
            FeatureCategories.GetCategoryName("Performance")
        };
        CmbCuratedCat.SelectedIndex = Math.Min(prevCat, CmbCuratedCat.Items.Count - 1);

        int prevVm = Math.Max(0, CmbViewMode.SelectedIndex);
        CmbViewMode.ItemsSource = new[]
        {
            LocalizationService.T("Sistemde Yapılandırılmış", "Configured in System"),
            LocalizationService.T("Tüm Sözlük (17.000+)", "Full Dictionary (17,000+)"),
            LocalizationService.T("Yalnızca Kullanıcı Ayarları", "User Overrides Only")
        };
        CmbViewMode.SelectedIndex = prevVm;

        int prevQs = Math.Max(0, CmbQueryStore.SelectedIndex);
        CmbQueryStore.ItemsSource = new[] { "Runtime", "Boot" };
        CmbQueryStore.SelectedIndex = prevQs;

        int prevAs = Math.Max(0, CmbActionStore.SelectedIndex);
        CmbActionStore.ItemsSource = new[]
        {
            LocalizationService.T("Her İkisi (Runtime+Boot)", "Both (Runtime+Boot)"),
            "Runtime",
            "Boot"
        };
        CmbActionStore.SelectedIndex = prevAs;

        int prevAp = Math.Max(0, CmbActionPriority.SelectedIndex);
        CmbActionPriority.ItemsSource = new[]
        {
            LocalizationService.T("Kullanıcı (8)", "User (8)"),
            LocalizationService.T("Dinamik (6)", "Dynamic (6)"),
            LocalizationService.T("Kullanıcı İlkesi (10)", "UserPolicy (10)"),
            "Test (12)",
            LocalizationService.T("Servis (4)", "Service (4)")
        };
        CmbActionPriority.SelectedIndex = prevAp;
    }

    public async Task OnNavigatedToAsync()
    {
        if (!_loadedOnce)
        {
            _loadedOnce = true;
            _curated = CuratedFeature.GetPopularWindows11Features();
            await LoadAllViveDataAsync();
        }
    }

    private async Task LoadAllViveDataAsync()
    {
        _main.SetBusy(true, LocalizationService.T("Windows özellik deposu okunuyor...", "Reading Windows feature store..."));
        try
        {
            int vmIndex = CmbViewMode.SelectedIndex;
            var store = CmbQueryStore.SelectedIndex == 1
                ? RTL_FEATURE_CONFIGURATION_TYPE.Boot
                : RTL_FEATURE_CONFIGURATION_TYPE.Runtime;

            var (changestamp, lkgLabel, runtimeMap, items, subs) = await Task.Run(() =>
            {
                var cs = _main.Context.ViVe.GetChangestamp();
                var lkg = _main.Context.ViVe.GetLkgStatus();
                var rt = _main.Context.ViVe.QueryConfiguredFeatures(RTL_FEATURE_CONFIGURATION_TYPE.Runtime);
                var rtDict = new Dictionary<uint, RTL_FEATURE_ENABLED_STATE>();
                foreach (var f in rt) rtDict[f.FeatureId] = f.EnabledState;

                var loaded = vmIndex switch
                {
                    1 => _main.Context.ViVe.GetAllDictionaryFeaturesWithState(store),
                    2 => _main.Context.ViVe.QueryConfiguredFeatures(store).Where(f => f.Priority == RTL_FEATURE_CONFIGURATION_PRIORITY.User).ToList(),
                    _ => _main.Context.ViVe.QueryConfiguredFeatures(store)
                };
                var subscriptions = _main.Context.ViVe.QuerySubscriptions();
                return (cs, lkg.Label, rtDict, loaded, subscriptions);
            });

            TxtChangestamp.Text = $"{LocalizationService.T("Sayaç", "Changestamp")}: {changestamp}";
            TxtLkgBadge.Text = $"LKG: {lkgLabel}";

            foreach (var c in _curated)
                c.CurrentStatusKey = ViVeService.ComputeCuratedStatusKey(c.FeatureIds, runtimeMap);

            _allItems = items.OrderByDescending(f => !string.IsNullOrWhiteSpace(f.Name))
                .ThenBy(f => f.Category)
                .ThenBy(f => f.FeatureId).ToList();

            GridSubs.ItemsSource = subs;
            FilterCurated();
            FilterAllFeatures();
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("ViVe", $"Feature store query warning: {ex.Message}");
        }
        finally
        {
            _main.SetBusy(false, LocalizationService.T("Hazır.", "Ready."));
        }
    }

    private void FilterCurated()
    {
        if (!IsInitialized || ListCurated is null || CmbCuratedCat is null || TxtCuratedCount is null) return;
        string[] catKeys = ["", "StartMenu", "TaskbarPower", "FileExplorer", "Desktop", "AI", "Performance"];
        int idx = CmbCuratedCat.SelectedIndex;
        string catKey = idx > 0 && idx < catKeys.Length ? catKeys[idx] : "";
        var q = TxtCuratedSearch?.Text?.Trim() ?? "";

        var filtered = _curated.Where(c =>
        {
            if (!string.IsNullOrEmpty(catKey) && !c.CategoryKey.Equals(catKey, StringComparison.OrdinalIgnoreCase)) return false;
            if (!string.IsNullOrWhiteSpace(q))
            {
                return c.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                       c.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                       c.IdsText.Contains(q, StringComparison.OrdinalIgnoreCase);
            }
            return true;
        }).ToList();

        ListCurated.ItemsSource = null;
        ListCurated.ItemsSource = filtered;
        TxtCuratedCount.Text = LocalizationService.Format("{0} özellik", "{0} features", filtered.Count);
    }

    private void FilterAllFeatures()
    {
        if (!IsInitialized || GridFeatures is null) return;
        var q = TxtAllSearch?.Text?.Trim() ?? "";
        bool hideMaint = ChkHideMaint?.IsChecked == true;
        var list = _allItems.Where(f =>
        {
            if (hideMaint && f.IsInternalMaintenance) return false;
            if (!string.IsNullOrWhiteSpace(q))
            {
                return f.FeatureId.ToString().Contains(q, StringComparison.OrdinalIgnoreCase) ||
                       f.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                       f.LocalizedSummary.Contains(q, StringComparison.OrdinalIgnoreCase);
            }
            return true;
        }).ToList();

        GridFeatures.ItemsSource = list;
    }

    private string SelectedActionStore => CmbActionStore.SelectedIndex switch { 1 => "runtime", 2 => "boot", _ => "both" };
    private RTL_FEATURE_CONFIGURATION_PRIORITY SelectedActionPriority => CmbActionPriority.SelectedIndex switch
    {
        1 => RTL_FEATURE_CONFIGURATION_PRIORITY.Dynamic,
        2 => RTL_FEATURE_CONFIGURATION_PRIORITY.UserPolicy,
        3 => RTL_FEATURE_CONFIGURATION_PRIORITY.Test,
        4 => RTL_FEATURE_CONFIGURATION_PRIORITY.Service,
        _ => RTL_FEATURE_CONFIGURATION_PRIORITY.User
    };

    private async Task ExecuteViveOpAsync(Func<CommandResult> action, bool showReboot = true)
    {
        if (!_main.EnsureAdminOrPrompt()) return;
        _main.SetBusy(true, "ViVe...");
        var res = await Task.Run(action);
        StudioLogService.Info("ViVe", res.Success ? res.StandardOutput : res.StandardError);
        _main.SetBusy(false, res.Success ? LocalizationService.T("İşlem tamamlandı.", "Operation succeeded.") : res.StandardError);
        if (res.Success && showReboot) _main.ShowRebootBanner();
        await LoadAllViveDataAsync();
    }

    private async void BtnRefreshVive_Click(object sender, RoutedEventArgs e) => await LoadAllViveDataAsync();
    private void CmbCuratedCat_SelectionChanged(object sender, SelectionChangedEventArgs e) => FilterCurated();
    private void TxtCuratedSearch_TextChanged(object sender, TextChangedEventArgs e) => FilterCurated();
    private async void CmbViewMode_SelectionChanged(object sender, SelectionChangedEventArgs e) { if (IsInitialized && _loadedOnce) await LoadAllViveDataAsync(); }
    private void TxtAllSearch_TextChanged(object sender, TextChangedEventArgs e) => FilterAllFeatures();
    private void AllFilterChanged(object sender, RoutedEventArgs e) => FilterAllFeatures();

    private async void BtnCuratedEnable_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is CuratedFeature f)
            await ExecuteViveOpAsync(() => _main.Context.ViVe.SetFeatureStates(f.FeatureIds, RTL_FEATURE_ENABLED_STATE.Enabled));
    }

    private async void BtnCuratedDisable_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is CuratedFeature f)
            await ExecuteViveOpAsync(() => _main.Context.ViVe.SetFeatureStates(f.FeatureIds, RTL_FEATURE_ENABLED_STATE.Disabled));
    }

    private async void BtnCuratedReset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is CuratedFeature f)
            await ExecuteViveOpAsync(() => _main.Context.ViVe.ResetFeatures(f.FeatureIds));
    }

    private List<uint> ResolveQuickIds()
    {
        var (ids, _) = _main.Context.ViVe.ResolveFeatureTargets(TxtFeatureInput.Text);
        return ids;
    }

    private async void BtnQuickEnable_Click(object sender, RoutedEventArgs e)
    {
        var ids = ResolveQuickIds();
        if (ids.Count == 0) return;
        uint.TryParse(TxtVariant.Text, out var variant);
        await ExecuteViveOpAsync(() => _main.Context.ViVe.SetFeatureStates(ids, RTL_FEATURE_ENABLED_STATE.Enabled, SelectedActionStore, SelectedActionPriority, Math.Min(63, variant), isExperiment: ChkExperiment.IsChecked == true));
    }

    private async void BtnQuickDisable_Click(object sender, RoutedEventArgs e)
    {
        var ids = ResolveQuickIds();
        if (ids.Count == 0) return;
        uint.TryParse(TxtVariant.Text, out var variant);
        await ExecuteViveOpAsync(() => _main.Context.ViVe.SetFeatureStates(ids, RTL_FEATURE_ENABLED_STATE.Disabled, SelectedActionStore, SelectedActionPriority, Math.Min(63, variant), isExperiment: ChkExperiment.IsChecked == true));
    }

    private async void BtnQuickReset_Click(object sender, RoutedEventArgs e)
    {
        var ids = ResolveQuickIds();
        if (ids.Count == 0) return;
        await ExecuteViveOpAsync(() => _main.Context.ViVe.ResetFeatures(ids, SelectedActionStore));
    }

    private void BtnQuickQuery_Click(object sender, RoutedEventArgs e)
    {
        var ids = ResolveQuickIds();
        if (ids.Count == 0) return;
        var store = CmbQueryStore.SelectedIndex == 1 ? RTL_FEATURE_CONFIGURATION_TYPE.Boot : RTL_FEATURE_CONFIGURATION_TYPE.Runtime;
        var res = _main.Context.ViVe.QueryFeaturesText(ids, store);
        StudioLogService.Info("ViVe", res.StandardOutput);
        MessageBox.Show(res.StandardOutput, "ViVe Query", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void GridFeatures_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (GridFeatures.SelectedItem is FeatureItem item)
            TxtFeatureInput.Text = item.FeatureId.ToString();
    }

    private List<uint> SelectedGridIds() =>
        GridFeatures.SelectedItems.OfType<FeatureItem>().Select(f => f.FeatureId).Distinct().ToList();

    private async void BtnSelEnable_Click(object sender, RoutedEventArgs e)
    {
        var ids = SelectedGridIds();
        if (ids.Count > 0) await ExecuteViveOpAsync(() => _main.Context.ViVe.SetFeatureStates(ids, RTL_FEATURE_ENABLED_STATE.Enabled, SelectedActionStore, SelectedActionPriority));
    }

    private async void BtnSelDisable_Click(object sender, RoutedEventArgs e)
    {
        var ids = SelectedGridIds();
        if (ids.Count > 0) await ExecuteViveOpAsync(() => _main.Context.ViVe.SetFeatureStates(ids, RTL_FEATURE_ENABLED_STATE.Disabled, SelectedActionStore, SelectedActionPriority));
    }

    private async void BtnSelReset_Click(object sender, RoutedEventArgs e)
    {
        var ids = SelectedGridIds();
        if (ids.Count > 0) await ExecuteViveOpAsync(() => _main.Context.ViVe.ResetFeatures(ids, SelectedActionStore));
    }

    private void BtnExportVive_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "JSON (*.json)|*.json", FileName = $"wincore-features-{DateTime.Now:yyyyMMdd-HHmm}.json" };
        if (dlg.ShowDialog() != true) return;
        var res = _main.Context.ViVe.ExportBackup(dlg.FileName, "both");
        StudioLogService.Info("ViVe", res.Success ? res.StandardOutput : res.StandardError);
        MessageBox.Show(res.Success ? res.StandardOutput : res.StandardError, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void BtnImportVive_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "JSON (*.json)|*.json" };
        if (dlg.ShowDialog() != true) return;
        await ExecuteViveOpAsync(() => _main.Context.ViVe.ImportBackup(dlg.FileName, "both", ChkImportReplace.IsChecked == true));
    }

    private async void BtnFixLkg_Click(object sender, RoutedEventArgs e) =>
        await ExecuteViveOpAsync(() => _main.Context.ViVe.FixLkgStore(), showReboot: false);

    private async void BtnFixPrio_Click(object sender, RoutedEventArgs e) =>
        await ExecuteViveOpAsync(() => _main.Context.ViVe.FixServicePriorityOverrides());

    private async void BtnFullReset_Click(object sender, RoutedEventArgs e)
    {
        var ask = MessageBox.Show(
            LocalizationService.T("Tüm özel Windows özellik geçersiz kılmaları sıfırlanacaktır. Devam edilsin mi?", "All custom Windows feature overrides will be reset. Continue?"),
            "WinCore Studio", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (ask == MessageBoxResult.Yes)
            await ExecuteViveOpAsync(() => _main.Context.ViVe.FullReset("both"));
    }

    private async void BtnAddSub_Click(object sender, RoutedEventArgs e)
    {
        var (ids, _) = _main.Context.ViVe.ResolveFeatureTargets(TxtSubFeat.Text);
        if (ids.Count == 0 || !ushort.TryParse(TxtSubKind.Text, out var kind) || !ushort.TryParse(TxtSubOpt.Text, out var opt)) return;
        await ExecuteViveOpAsync(() => _main.Context.ViVe.AddSubscription(ids, kind, opt, TxtSubTarget.Text), showReboot: false);
    }

    private async void BtnDelSub_Click(object sender, RoutedEventArgs e)
    {
        var (ids, _) = _main.Context.ViVe.ResolveFeatureTargets(TxtSubFeat.Text);
        if (ids.Count == 0 || !ushort.TryParse(TxtSubKind.Text, out var kind)) return;
        await ExecuteViveOpAsync(() => _main.Context.ViVe.RemoveSubscription(ids, kind, TxtSubTarget.Text), showReboot: false);
    }

    private async void BtnNotifySub_Click(object sender, RoutedEventArgs e)
    {
        var (ids, _) = _main.Context.ViVe.ResolveFeatureTargets(TxtSubFeat.Text);
        if (ids.Count == 0 || !ushort.TryParse(TxtSubKind.Text, out var kind) || !ushort.TryParse(TxtSubOpt.Text, out var opt)) return;
        await ExecuteViveOpAsync(() => _main.Context.ViVe.NotifyUsage(ids, kind, opt), showReboot: false);
    }
}
