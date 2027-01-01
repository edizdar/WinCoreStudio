using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using WinCore.App.Services;
using WinCore.App.Views;
using WinCore.App.Views.Dialogs;
using WinCore.Shared;

namespace WinCore.App;

public partial class MainWindow : Window
{
    public StudioContext Context { get; }
    private readonly string[] _startupArgs;
    private readonly Dictionary<string, UserControl> _viewCache = new(StringComparer.OrdinalIgnoreCase);
    private string _activeTag = "dashboard";
    private UpdateCheckResult? _latestUpdate;
    private bool _sidebarUserToggled;
    private bool _sidebarVisible = true;

    public MainWindow(string[] startupArgs)
    {
        _startupArgs = startupArgs;
        Context = new StudioContext();
        InitializeComponent();
        FitToWorkArea();

        TxtVersionBadge.Text = $"v{UpdateCheckService.GetCurrentVersion()}";
        TglExpertMode.IsChecked = App.Settings.IsExpertMode;

        StudioLogService.LogAdded += OnLogAdded;
        LocalizationService.LanguageChanged += OnLanguageChanged;
        SizeChanged += MainWindow_SizeChanged;
        Loaded += MainWindow_Loaded;
        Closed += MainWindow_Closed;

        ApplyLocalization();
        UpdateAdminBadge();
        UpdateThemeButtonLabel();
        UpdateLangButtons();
        NavigateTo("dashboard");
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        StudioLogService.Info("Studio", $"WinCore Studio v{UpdateCheckService.GetCurrentVersion()} ready. Dictionary={Context.ViVe.DictionaryCount}, Apps={Context.Catalog.Applications.Count}, Tweaks={Context.Catalog.Tweaks.Count}.");

        // Optional automated screenshot capture mode for visual QA & README docs
        for (int i = 0; i < _startupArgs.Length - 1; i++)
        {
            if (_startupArgs[i].Equals("--capture-screenshots", StringComparison.OrdinalIgnoreCase))
            {
                await CaptureDocScreenshotsAsync(_startupArgs[i + 1]);
                Close();
                return;
            }
        }

        _ = CheckUpdatesSilentlyAsync();
        _ = PrefetchMyAppsSilentlyAsync();
    }

    private void MainWindow_Closed(object? sender, EventArgs e)
    {
        StudioLogService.LogAdded -= OnLogAdded;
        LocalizationService.LanguageChanged -= OnLanguageChanged;
        SizeChanged -= MainWindow_SizeChanged;
        Context.Dispose();
    }

    private void FitToWorkArea()
    {
        var wa = SystemParameters.WorkArea;
        if (wa.Width <= 0 || wa.Height <= 0) return;

        if (wa.Width < MinWidth + 16)
            MinWidth = Math.Max(640, wa.Width - 16);
        if (wa.Height < MinHeight + 16)
            MinHeight = Math.Max(460, wa.Height - 16);

        Width = Math.Max(MinWidth, Math.Min(1240, Math.Round(wa.Width * 0.92)));
        Height = Math.Max(MinHeight, Math.Min(760, Math.Round(wa.Height * 0.90)));
        Left = wa.Left + Math.Max(0, (wa.Width - Width) / 2);
        Top = wa.Top + Math.Max(0, (wa.Height - Height) / 2);
    }

    private void MainWindow_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        TxtHeaderSub.Visibility = ActualWidth < 980 ? Visibility.Collapsed : Visibility.Visible;

        if (_sidebarUserToggled) return;

        if (ActualWidth < 900)
        {
            _sidebarVisible = false;
            SidebarColumn.Width = new GridLength(0);
            SidebarPanel.Visibility = Visibility.Collapsed;
        }
        else
        {
            _sidebarVisible = true;
            SidebarPanel.Visibility = Visibility.Visible;
            SidebarColumn.Width = new GridLength(ActualWidth < 1100 ? 226 : 248);
        }
    }

    private void BtnToggleSidebar_Click(object sender, RoutedEventArgs e)
    {
        _sidebarUserToggled = true;
        _sidebarVisible = !_sidebarVisible;
        if (_sidebarVisible)
        {
            SidebarPanel.Visibility = Visibility.Visible;
            SidebarColumn.Width = new GridLength(ActualWidth < 1100 ? 226 : 248);
        }
        else
        {
            SidebarColumn.Width = new GridLength(0);
            SidebarPanel.Visibility = Visibility.Collapsed;
        }
    }

    public void NavigateTo(string tag)
    {
        _activeTag = tag;
        SelectSidebarRadio(tag);

        if (!_viewCache.TryGetValue(tag, out var view))
        {
            view = CreateView(tag);
            _viewCache[tag] = view;
        }

        ViewHost.Content = view;
        if (view is IStudioView sv)
        {
            sv.ApplyLocalization();
            _ = sv.OnNavigatedToAsync();
        }
    }

    public void SetBusy(bool busy, string? status = null)
    {
        Dispatcher.Invoke(() =>
        {
            GlobalProgress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            if (!string.IsNullOrWhiteSpace(status))
                TxtStatusBar.Text = status;
        });
    }

    public void ShowRebootBanner()
    {
        Dispatcher.Invoke(() =>
        {
            TxtRebootBanner.Text = LocalizationService.T(
                "Bazı değişikliklerin tam olarak etkinleşmesi için bilgisayarınızı yeniden başlatmanız önerilir.",
                "A system restart is recommended for all changes to take full effect.");
            RebootBanner.Visibility = Visibility.Visible;
        });
    }

    public bool EnsureAdminOrPrompt()
    {
        if (PrivilegeHelper.IsRunningAsAdministrator()) return true;

        var res = MessageBox.Show(
            LocalizationService.T(
                "Bu işlem Yönetici yetkisi gerektiriyor. WinCore Studio'yu Yönetici olarak yeniden başlatmak ister misiniz?",
                "This operation requires Administrator privileges. Restart WinCore Studio as Administrator?"),
            "WinCore Studio",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (res == MessageBoxResult.Yes && PrivilegeHelper.RestartAsAdministrator())
            Close();

        return false;
    }

    private UserControl CreateView(string tag) => tag switch
    {
        "health" => new HealthCenterView(this),
        "hardware" => new HardwareView(this),
        "hwdeep" => new HardwareDeepView(this),
        "sysmgr" => new SystemManagersView(this),
        "optimize" => new OptimizeView(this),
        "appstore" => new AppStoreView(this),
        "config" => new ConfigUpdatesView(this),
        "iso" => new Win11IsoView(this),
        "uninstaller" => new UninstallerView(this),
        "startup" => new StartupView(this),
        "cleaner" => new CleanerView(this),
        "disktools" => new DiskToolsView(this),
        "automaint" => new AutoMaintenanceView(this),
        "quarantine" => new QuarantineView(this),
        "features" => new FeatureStudioView(this),
        "network" => new NetworkTrafficView(this),
        "lan" => new LanScannerView(this),
        "firewall" => new FirewallToolsView(this),
        "help" => new HelpView(this),
        "about" => new AboutSettingsView(this),
        _ => new DashboardView(this)
    };

    private void SelectSidebarRadio(string tag)
    {
        RadioButton? target = tag switch
        {
            "health" => NavHealth,
            "hardware" => NavHardware,
            "hwdeep" => NavHardwareDeep,
            "sysmgr" => NavSysManagers,
            "optimize" => NavOptimize,
            "appstore" => NavAppStore,
            "config" => NavConfigUpdates,
            "iso" => NavWin11Iso,
            "uninstaller" => NavUninstaller,
            "startup" => NavStartup,
            "cleaner" => NavCleaner,
            "disktools" => NavDiskTools,
            "automaint" => NavAutoMaint,
            "quarantine" => NavQuarantine,
            "features" => NavFeatures,
            "network" => NavNetwork,
            "lan" => NavLan,
            "firewall" => NavFirewall,
            "help" => NavHelp,
            "about" => NavAbout,
            _ => NavDashboard
        };
        if (target != null && target.IsChecked != true)
            target.IsChecked = true;
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        if (sender is RadioButton rb && rb.Tag is string tag && tag != _activeTag)
            NavigateTo(tag);
    }

    private void OnLanguageChanged()
    {
        Dispatcher.Invoke(() =>
        {
            ApplyLocalization();
            UpdateAdminBadge();
            UpdateThemeButtonLabel();
            UpdateLangButtons();
            foreach (var v in _viewCache.Values)
            {
                if (v is IStudioView sv) sv.ApplyLocalization();
            }
        });
    }

    private void ApplyLocalization()
    {
        TxtHeaderSub.Text = LocalizationService.T(
            "Sistem, Temizlik, Özellik ve Ağ Yönetim Merkezi",
            "Unified Windows Optimization, Cleaner, Features & Network Studio");
        TxtExpertMode.Text = App.Settings.IsExpertMode
            ? LocalizationService.T("Uzman Modu: Açık", "Expert Mode: On")
            : LocalizationService.T("Kolay Mod", "Easy Mode");
        BtnHunterMode.Content = LocalizationService.T("◎ Avcı Modu", "◎ Hunter Mode");
        BtnToggleConsole.Content = LocalizationService.T("Konsol", "Console");
        TxtConsoleTitle.Text = LocalizationService.T("Canlı İşlem Günlüğü", "Live Operation Log");
        BtnCopyLog.Content = LocalizationService.T("Kopyala", "Copy");
        BtnClearLog.Content = LocalizationService.T("Temizle", "Clear");
        TxtDevCredit.Text = LocalizationService.T("Geliştirici: Erol Dizdar", "Developer: Erol Dizdar");
        TxtStatusBar.Text = LocalizationService.T("Hazır.", "Ready.");

        LblNavDashboard.Text = LocalizationService.T("Genel Bakış", "Dashboard");
        LblNavHealth.Text = LocalizationService.T("Sağlık & Gizlilik", "Health & Privacy");
        LblGrpSystem.Text = LocalizationService.T("SİSTEM & PERFORMANS", "SYSTEM & PERFORMANCE");
        LblNavHardware.Text = LocalizationService.T("Donanım & Sağlık", "Hardware & Health");
        LblNavHwDeep.Text = LocalizationService.T("Derin Donanım", "Deep Hardware");
        LblNavSysMgr.Text = LocalizationService.T("Sistem Yöneticileri", "System Managers");
        LblNavOptimize.Text = LocalizationService.T("Performans & Ayar", "Performance & Tweaks");
        LblNavAppStore.Text = LocalizationService.T("Uygulama Mağazası", "App Store (240+)");
        LblNavConfig.Text = LocalizationService.T("Yapılandırma & Araçlar", "Config & Tools");
        LblNavIso.Text = LocalizationService.T("Win11 ISO / USB", "Win11 ISO / USB");

        LblGrpClean.Text = LocalizationService.T("TEMİZLİK & KALDIRMA", "CLEANING & UNINSTALL");
        LblNavUninstaller.Text = LocalizationService.T("Program Kaldırıcı", "Uninstaller");
        LblNavStartup.Text = LocalizationService.T("Başlangıç Yöneticisi", "Startup Manager");
        LblNavCleaner.Text = LocalizationService.T("Derin Temizlik & Bakım", "Deep Clean & Maint.");
        LblNavDiskTools.Text = LocalizationService.T("Disk & Dosya Araçları", "Disk & File Tools");
        LblNavAutoMaint.Text = LocalizationService.T("Otomatik Bakım", "Auto Maintenance");
        LblNavQuarantine.Text = LocalizationService.T("Geri Al (Karantina)", "Undo (Quarantine)");

        LblGrpFeatures.Text = LocalizationService.T("WİNDOWS 11 ÖZELLİKLER", "WINDOWS 11 FEATURES");
        LblNavFeatures.Text = LocalizationService.T("Özellik Stüdyosu (ViVe)", "Feature Studio (ViVe)");

        LblGrpNetwork.Text = LocalizationService.T("AĞ & GÜVENLİK", "NETWORK & SECURITY");
        LblNavNetwork.Text = LocalizationService.T("Ağ Trafiği & Uygulamalar", "Traffic & Apps");
        LblNavLan.Text = LocalizationService.T("Yerel Ağ (LAN) & Portlar", "LAN & Port Scanner");
        LblNavFirewall.Text = LocalizationService.T("Güvenlik Duvarı & Araçlar", "Firewall & Tools");

        LblGrpApp.Text = LocalizationService.T("UYGULAMA", "APPLICATION");
        LblNavHelp.Text = LocalizationService.T("Kullanım Rehberi", "User Guide");
        LblNavAbout.Text = LocalizationService.T("Hakkında & Ayarlar", "About & Settings");

        if (UpdateBanner.Visibility == Visibility.Visible && _latestUpdate != null)
        {
            TxtUpdateBanner.Text = LocalizationService.Format(
                "Yeni sürüm mevcut: v{0} (Mevcut: v{1})",
                "New version available: v{0} (Current: v{1})",
                _latestUpdate.LatestVersion, _latestUpdate.CurrentVersion);
            BtnOpenRelease.Content = LocalizationService.T("Uygulama İçi Güncelle", "Update In-App");
        }
        if (RebootBanner.Visibility == Visibility.Visible)
        {
            TxtRebootBanner.Text = LocalizationService.T(
                "Bazı değişikliklerin tam olarak etkinleşmesi için bilgisayarınızı yeniden başlatmanız önerilir.",
                "A system restart is recommended for all changes to take full effect.");
        }
    }

    private void UpdateAdminBadge()
    {
        bool isAdmin = PrivilegeHelper.IsRunningAsAdministrator();
        TxtAdminBadge.Text = isAdmin
            ? LocalizationService.T("✓ Yönetici Aktif", "✓ Admin Active")
            : LocalizationService.T("⚠ Yönetici Ol", "⚠ Elevate Admin");
        BtnAdminBadge.Background = (Brush)FindResource(isAdmin ? "SuccessBgBrush" : "WarningBgBrush");
        BtnAdminBadge.BorderBrush = (Brush)FindResource(isAdmin ? "SuccessBrush" : "WarningBrush");
        TxtAdminBadge.Foreground = (Brush)FindResource(isAdmin ? "SuccessBrush" : "WarningBrush");
    }

    private void UpdateThemeButtonLabel()
    {
        BtnThemeToggle.Content = App.IsDarkThemeActive
            ? LocalizationService.T("Açık Tema", "Light Theme")
            : LocalizationService.T("Koyu Tema", "Dark Theme");
    }

    private void UpdateLangButtons()
    {
        bool tr = LocalizationService.IsTurkish;
        BtnLangTr.Style = (Style)FindResource(tr ? "PrimaryButton" : "GhostButton");
        BtnLangEn.Style = (Style)FindResource(tr ? "GhostButton" : "PrimaryButton");
    }

    private void BtnLangTr_Click(object sender, RoutedEventArgs e)
    {
        App.Settings.Language = "TR";
        App.Settings.Save();
        LocalizationService.SetLanguage("TR");
    }

    private void BtnLangEn_Click(object sender, RoutedEventArgs e)
    {
        App.Settings.Language = "EN";
        App.Settings.Save();
        LocalizationService.SetLanguage("EN");
    }

    private void BtnThemeToggle_Click(object sender, RoutedEventArgs e)
    {
        var next = App.IsDarkThemeActive ? "Light" : "Dark";
        App.Settings.Theme = next;
        App.Settings.Save();
        App.ApplyTheme(next);
        UpdateThemeButtonLabel();
        UpdateAdminBadge();
    }

    private void TglExpertMode_Click(object sender, RoutedEventArgs e)
    {
        App.Settings.IsExpertMode = TglExpertMode.IsChecked == true;
        App.Settings.Save();
        ApplyLocalization();
        foreach (var v in _viewCache.Values)
            if (v is IStudioView sv) sv.ApplyLocalization();
    }

    private void BtnAdminBadge_Click(object sender, RoutedEventArgs e)
    {
        if (PrivilegeHelper.IsRunningAsAdministrator()) return;
        if (PrivilegeHelper.RestartAsAdministrator())
            Close();
    }

    private void BtnHunterMode_Click(object sender, RoutedEventArgs e)
    {
        var hunter = new HunterWindow(this);
        hunter.Show();
    }

    private void BtnToggleConsole_Click(object sender, RoutedEventArgs e)
    {
        ConsoleDrawer.Visibility = ConsoleDrawer.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private void BtnCopyLog_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(TxtConsoleLog.Text)) return;
        try { Clipboard.SetText(TxtConsoleLog.Text); }
        catch (Exception ex) { StudioLogService.Warn("Clipboard", ex.Message); }
    }

    private void BtnClearLog_Click(object sender, RoutedEventArgs e)
    {
        StudioLogService.Clear();
        TxtConsoleLog.Clear();
    }

    private void OnLogAdded(StudioLogEntry entry)
    {
        Dispatcher.BeginInvoke(() =>
        {
            TxtConsoleLog.AppendText(entry.FormattedLine + Environment.NewLine);
            if (ConsoleDrawer.Visibility == Visibility.Visible)
                TxtConsoleLog.ScrollToEnd();
            TxtStatusBar.Text = entry.Message;
        });
    }

    private async Task PrefetchMyAppsSilentlyAsync()
    {
        try
        {
            var repos = await Context.MyApps.FetchCatalogAsync(forceRefresh: false).ConfigureAwait(false);
            if (repos.Count > 0)
                StudioLogService.Info("MyApps", $"Prefetched {repos.Count} GitHub apps in background.");
        }
        catch { }
    }

    private async Task CheckUpdatesSilentlyAsync()
    {
        var res = await Context.UpdateChecker.CheckForUpdatesAsync();
        if (res.Success && res.IsUpdateAvailable)
        {
            _latestUpdate = res;
            Dispatcher.Invoke(() =>
            {
                TxtUpdateBanner.Text = LocalizationService.Format(
                    "Yeni sürüm mevcut: v{0} (Mevcut: v{1})",
                    "New version available: v{0} (Current: v{1})",
                    res.LatestVersion, res.CurrentVersion);
                BtnOpenRelease.Content = LocalizationService.T("Uygulama İçi Güncelle", "Update In-App");
                UpdateBanner.Visibility = Visibility.Visible;
            });
        }
    }

    private async void BtnOpenRelease_Click(object sender, RoutedEventArgs e)
    {
        if (_latestUpdate is null || !_latestUpdate.IsUpdateAvailable)
        {
            NavigateTo("about");
            return;
        }
        BtnOpenRelease.IsEnabled = false;
        SetBusy(true, LocalizationService.T("Güncelleme indiriliyor...", "Downloading update..."));
        try
        {
            var prog = new Progress<double>(p => SetBusy(true, LocalizationService.Format("Güncelleme indiriliyor... %{0:F0}", "Downloading update... {0:F0}%", p)));
            var (ok, msg) = await UpdateInstaller.DownloadAndApplyAsync(_latestUpdate, prog, CancellationToken.None);
            MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
            if (ok && string.IsNullOrEmpty(Path.GetExtension(_latestUpdate.AssetName)) == false &&
                _latestUpdate.AssetName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                !_latestUpdate.AssetName.Contains("setup", StringComparison.OrdinalIgnoreCase))
            {
                Close();
            }
        }
        finally
        {
            SetBusy(false, LocalizationService.T("Hazır.", "Ready."));
            BtnOpenRelease.IsEnabled = true;
        }
    }

    private void BtnCloseUpdateBanner_Click(object sender, RoutedEventArgs e) => UpdateBanner.Visibility = Visibility.Collapsed;
    private void BtnCloseRebootBanner_Click(object sender, RoutedEventArgs e) => RebootBanner.Visibility = Visibility.Collapsed;

    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    private void MainWindow_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F5 && ViewHost.Content is IStudioView sv)
        {
            _ = sv.OnNavigatedToAsync();
            e.Handled = true;
        }
    }

    private async Task CaptureDocScreenshotsAsync(string outDir)
    {
        Directory.CreateDirectory(outDir);
        var origLang = App.Settings.Language;
        var origTheme = App.Settings.Theme;

        try
        {
            App.ApplyTheme("Dark");
            LocalizationService.SetLanguage("TR");
            await CaptureOneAsync("dashboard", Path.Combine(outDir, "01-dashboard-dark-tr.png"), 700);
            await CaptureOneAsync("optimize", Path.Combine(outDir, "02-optimize-dark-tr.png"), 700);
            await CaptureOneAsync("uninstaller", Path.Combine(outDir, "03-uninstaller-dark-tr.png"), 1200);
            await CaptureOneAsync("features", Path.Combine(outDir, "04-features-dark-tr.png"), 800);
            await CaptureOneAsync("network", Path.Combine(outDir, "05-network-dark-tr.png"), 1200);
            await CaptureOneAsync("lan", Path.Combine(outDir, "06-lan-dark-tr.png"), 700);

            App.ApplyTheme("Light");
            LocalizationService.SetLanguage("EN");
            await CaptureOneAsync("dashboard", Path.Combine(outDir, "07-dashboard-light-en.png"), 700);
            await CaptureOneAsync("features", Path.Combine(outDir, "08-features-light-en.png"), 700);
        }
        finally
        {
            App.ApplyTheme(origTheme);
            LocalizationService.SetLanguage(origLang);
        }
    }

    private async Task CaptureOneAsync(string tag, string outputPng, int waitMs)
    {
        NavigateTo(tag);
        await Task.Delay(waitMs);
        UpdateLayout();
        await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.Render);

        var dpi = VisualTreeHelper.GetDpi(this);
        int w = Math.Max(1, (int)(ActualWidth * dpi.DpiScaleX));
        int h = Math.Max(1, (int)(ActualHeight * dpi.DpiScaleY));
        var rtb = new RenderTargetBitmap(w, h, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        rtb.Render(this);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        await using var fs = File.Create(outputPng);
        encoder.Save(fs);
    }
}
