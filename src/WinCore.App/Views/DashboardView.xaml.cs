using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using WinCore.Shared;

namespace WinCore.App.Views;

public partial class DashboardView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private readonly DispatcherTimer _netTimer;

    public DashboardView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
        _netTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        _netTimer.Tick += (_, _) => UpdateLiveMiniStats();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) _netTimer.Start();
            else _netTimer.Stop();
        };
    }

    public void ApplyLocalization()
    {
        TxtWelcomeTitle.Text = LocalizationService.T(
            "WinCore Studio — Birleşik Windows Komuta Merkezi",
            "WinCore Studio — Unified Windows Command Center");
        TxtWelcomeDesc.Text = LocalizationService.T(
            "Optimizasyon, derin kaldırma, Windows 11 gizli özellikleri ve canlı ağ analizini tek bir güvenli arayüzde yönetin.",
            "Manage Windows optimization, deep uninstalling, hidden Win11 features, and live network analysis in one unified studio.");
        TxtShieldBadge.Text = LocalizationService.T(
            "✓ Güvenlik Kalkanı & Atomik Karantina Aktif",
            "✓ Safety Shield & Atomic Quarantine Active");
        TxtDiskHeader.Text = LocalizationService.T("Sistem Diski Durumu", "System Disk Health");

        Card1Title.Text = LocalizationService.T("Program Kaldır", "Uninstaller");
        Card1Sub.Text = LocalizationService.T("Win32 · Store · Scoop · Choco", "Win32 · Store · Scoop · Choco");
        Card1Desc.Text = LocalizationService.T(
            "Programları tekli/toplu veya zorla kaldırın; kalan dosya ve kayıt defteri artıklarını karantinayla temizleyin.",
            "Single, batch, or forced uninstall with leftover scanning and atomic quarantine backup.");

        Card2Title.Text = LocalizationService.T("Derin Temizlik & Bakım", "Deep Clean & Maintenance");
        Card2Sub.Text = LocalizationService.T("TEMP · Tarayıcı · Kayıt Defteri", "TEMP · Browser · Registry");
        Card2Desc.Text = LocalizationService.T(
            "Çöp dosyalar, tarayıcı/shader önbellekleri, kırık kayıt defteri, eski sürücüler ve WinSxS temizliği.",
            "Junk files, browser & GPU shader caches, broken registry entries, old drivers, and WinSxS.");

        Card3Title.Text = LocalizationService.T("Performans & İnce Ayar", "Performance & Tweaks");
        Card3Sub.Text = LocalizationService.T("69 İnce Ayar · Oyun Boost", "69 Tweaks · Gaming Boost");
        Card3Desc.Text = LocalizationService.T(
            "HAGS, Oyun Modu, Güç Planı, anlık RAM temizliği, gizlilik profilleri ve canlı sistem tercihleri.",
            "HAGS, Game Mode, Power Plans, instant RAM clean, privacy presets, and live preferences.");

        Card4Title.Text = LocalizationService.T("Özellik Stüdyosu (ViVe)", "Feature Studio (ViVe)");
        Card4Sub.Text = LocalizationService.T("22 Popüler · 17.000+ Sözlük", "22 Popular · 17,000+ Dictionary");
        Card4Desc.Text = LocalizationService.T(
            "Windows 11 gizli özelliklerini yerleşik Albacore.ViVe motoru ve JSON yedekleme ile yönetin.",
            "Toggle hidden Windows 11 features natively via Albacore.ViVe with JSON backup & LKG repair.");

        Card5Title.Text = LocalizationService.T("Canlı Ağ Trafiği & Duvar", "Live Traffic & Firewall");
        Card5Sub.Text = LocalizationService.T("Authenticode · GeoIP · COM", "Authenticode · GeoIP · COM");
        Card5Desc.Text = LocalizationService.T(
            "Anlık internet trafiğini izleyin, dijital imzaları doğrulayın, TCP bağlantısı kesin veya engelleyin.",
            "Monitor live traffic, verify Authenticode signatures, kill TCP sockets, or block via COM Firewall.");

        Card6Title.Text = LocalizationService.T("Yerel Ağ (LAN) & Portlar", "LAN & Port Scanner");
        Card6Sub.Text = LocalizationService.T("ARP · OUI · Tek Tıkla Erişim", "ARP · OUI · 1-Click Connect");
        Card6Desc.Text = LocalizationService.T(
            "Yerel ağınızdaki cihazları, MAC üreticilerini ve açık portları tarayıp HTTP/SMB/RDP/SSH ile bağlanın.",
            "Discover LAN devices, MAC vendors, and open ports with one-click HTTP/SMB/RDP/SSH access.");

        Sec1Title.Text = LocalizationService.T("Uygulama Mağazası (240+)", "App Store (240+ Apps)");
        Sec1Sub.Text = LocalizationService.T("WinGet/Choco toplu kurulum ve edizdar kataloğu", "Bulk WinGet/Choco install & edizdar GitHub catalog");
        Sec2Title.Text = LocalizationService.T("Açılışı Hızlandır", "Speed Up Startup");
        Sec2Sub.Text = LocalizationService.T("10 kaynaklı başlangıç uygulamaları yöneticisi", "10-scope Task-Manager-compatible startup manager");
        Sec3Title.Text = LocalizationService.T("42+ Windows Aracı & Onarım", "42+ Windows Tools & Repairs");
        Sec3Sub.Text = LocalizationService.T("Klasik paneller, DISM/SFC, Güncelleme Profilleri", "Legacy panels, DISM/SFC repair, Update Profiles");
    }

    public Task OnNavigatedToAsync()
    {
        var disk = WinCore.Cleaner.Tools.SystemHealthService.GetSystemDiskStatus();
        TxtDiskSummary.Text = $"{disk.DriveName} — {LocalizationService.T("Boş", "Free")}: {ByteFormatter.FormatBytes(disk.FreeBytes)} / {ByteFormatter.FormatBytes(disk.TotalBytes)} ({disk.UsedPercent:0}%)";
        BarDisk.Value = disk.UsedPercent;
        TxtOsSummary.Text = disk.OsDescription;
        UpdateLiveMiniStats();
        if (!_netTimer.IsEnabled) _netTimer.Start();
        return Task.CompletedTask;
    }

    private void UpdateLiveMiniStats()
    {
        var (down, up, _, _) = _main.Context.TrafficMonitor.GetLiveRates();
        TxtNetMini.Text = $"↓ {ByteFormatter.FormatSpeed(down)}   ↑ {ByteFormatter.FormatSpeed(up)}";
    }

    private void GoUninstaller_Click(object sender, RoutedEventArgs e) => _main.NavigateTo("uninstaller");
    private void GoCleaner_Click(object sender, RoutedEventArgs e) => _main.NavigateTo("cleaner");
    private void GoOptimize_Click(object sender, RoutedEventArgs e) => _main.NavigateTo("optimize");
    private void GoFeatures_Click(object sender, RoutedEventArgs e) => _main.NavigateTo("features");
    private void GoNetwork_Click(object sender, RoutedEventArgs e) => _main.NavigateTo("network");
    private void GoLan_Click(object sender, RoutedEventArgs e) => _main.NavigateTo("lan");
    private void GoAppStore_Click(object sender, RoutedEventArgs e) => _main.NavigateTo("appstore");
    private void GoStartup_Click(object sender, RoutedEventArgs e) => _main.NavigateTo("startup");
    private void GoConfig_Click(object sender, RoutedEventArgs e) => _main.NavigateTo("config");
}
