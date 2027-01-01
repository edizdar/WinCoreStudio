using System.Windows.Controls;
using WinCore.Shared;

namespace WinCore.App.Views;

public partial class HelpView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private sealed record HelpSection(string Title, string Body);
    private List<HelpSection> _sections = [];

    public HelpView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
        ApplyLocalization();
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Kullanım Rehberi & Yardım", "User Guide & Help");
        TxtSub.Text = LocalizationService.T(
            "WinCore Studio'nun tüm modülleri için adım adım kullanım kılavuzu ve kısayollar",
            "Step-by-step usage guide and keyboard shortcuts for all WinCore Studio modules");
        TxtSearch.Tag = LocalizationService.T("Rehberde ara...", "Search user guide...");

        _sections = LocalizationService.IsTurkish ? BuildTurkish() : BuildEnglish();
        Filter();
    }

    public Task OnNavigatedToAsync() => Task.CompletedTask;

    private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e) => Filter();

    private void Filter()
    {
        if (ListSections is null) return;
        var q = (TxtSearch?.Text ?? string.Empty).Trim();
        ListSections.ItemsSource = string.IsNullOrWhiteSpace(q)
            ? _sections
            : _sections.Where(s =>
                s.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.Body.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private static List<HelpSection> BuildTurkish() =>
    [
        new("1. Hızlı Başlangıç ve Genel Bakış",
            "WinCore Studio standart kullanıcı yetkisiyle açılır; sistem değiştiren işlemlerde tek tıkla Yönetici izni ister. Sol üstten menüyü açıp kapatabilir, sağ üstten TR / EN dil, Koyu / Açık tema, Kolay / Uzman Modu ve Canlı Konsol panelini yönetebilirsiniz. F5 tuşu aktif ekranı yeniler."),
        new("2. Sağlık & Gizlilik Merkezi (Tek Tık Analiz)",
            "Genel bakım için 'Analiz Et' düğmesine basın. Çöp dosyalar, kayıt defteri girdileri, başlangıç yükü, güvenlik ilkeleri ve disk boş alanı 0–100 puanla raporlanır. Gizlilik sekmesinden Son Kullanılan Dosyalar / Jump Lists / WER izlerini temizleyebilir ve yedekli olarak Hosts telemetri engeli ekleyebilirsiniz."),
        new("3. Derin Donanım & Sensörler (HTML Rapor)",
            "İşletim sistemi derlemesi, ürün kimliği, Secure Boot, CPU komut setleri (AVX2/SSE4/AES), RAM modülleri, Pagefile, GPU PCI/VRAM ve fiziksel disk S.M.A.R.T. aşınma/saat/sıcaklık verilerini inceleyin. 'HTML Rapor' ile tüm tabloları tek HTML dosyasına aktarabilirsiniz."),
        new("4. Disk Araçları & Dosya Güvenliği",
            "• Disk Analizi: Seçili klasörün en büyük alt klasörlerini ve en büyük dosyalarını listeler.\n" +
            "• Yinelenen Bulucu: Boyut → Kısmi SHA-256 → Tam SHA-256 ile birebir kopyaları güvenli bulur.\n" +
            "• Kilit Açıcı: Dosyayı kilitleyen işlemleri listeler.\n" +
            "• Boş Alan Silici & ADS: Boş alanı 1–7 geçişle temizler (SSD'de ömür uyarısı verir); NTFS gizli veri akışlarını tarar.\n" +
            "• AES-256 Şifreleme & Böl/Birleştir: Dosyaları parolayla şifreler/çözer veya parçalara böler."),
        new("5. Sistem Yöneticileri & Uzman Araçlar",
            "Tam İşlem Yöneticisi (sonlandır / öncelik / askıya al), Sağ Tık Bağlam Menüsü Yöneticisi, Kırık Kısayol (.lnk) Tarayıcı, Dosya İlişkilendirme, Yazı Tipleri, Çökme Analizcisi (BSOD / Minidump), Önyükleme Süresi (Event ID 100), Geri Yükleme Noktaları, Güç Zaman Aşımları, Benchmark ve Masaüstü Simge Kaydedici tek ekranda toplanmıştır."),
        new("6. Program Kaldırıcı, Karantina & Derin Temizlik",
            "Win32, MSIX, Scoop ve Chocolatey uygulamalarını kaldırır; Avcı Modu (◎) ile herhangi bir pencereden veya .exe dosyasından zorla kaldırma başlatır. Silinen tüm kalıntılar ve kayıt defteri anahtarları 'Geri Al (Karantina)' altında ZIP + tipli .reg olarak yedeklenir."),
        new("7. Özellik Stüdyosu (ViVe) & Ağ / LAN",
            "Yerleşik Albacore.ViVe motoru ile 17.000+ Windows 11 gizli özelliğini yönetin. Ağ Trafiği ekranında canlı bant genişliği, dijital imza, GeoIP ve tek tık TCP kesme / Güvenlik Duvarı engelleme bulunur. LAN Tarayıcı açık portları ve HTTP/SMB/RDP/SSH kısayollarını listeler."),
        new("8. Otomatik Bakım, Portable Mod & Güncelleme",
            "Ayarlarınız kurulumlu modda %LOCALAPPDATA%\\WinCoreStudio\\ altında, exe yanında 'portable.flag' varsa yerel data\\ klasöründe saklanır. 'Hakkında & Ayarlar' ekranından ayarlarınızı tek tıkla yedekleyip geri yükleyebilir ve yeni sürümü doğrudan uygulama içinden indirip kurabilirsiniz.")
    ];

    private static List<HelpSection> BuildEnglish() =>
    [
        new("1. Quick Start & Overview",
            "WinCore Studio launches in standard mode and prompts for Administrator elevation when performing system changes. Use the top bar to toggle the sidebar, TR / EN language, Dark / Light theme, Easy / Expert Mode, and Live Operation Console. Press F5 to refresh the active view."),
        new("2. Health & Privacy Center (One-Click Check)",
            "Click 'Analyze' to score junk files, registry entries, startup load, security policies, and disk free space on a 0–100 scale. The Privacy tab clears Recent/Jump Lists/WER traces and applies a reversible, backed-up hosts telemetry block."),
        new("3. Deep Hardware & Sensors (HTML Report)",
            "Inspect OS build, Product ID, Secure Boot, CPU instruction set extensions (AVX2/SSE4/AES), physical RAM modules, Pagefile, GPU PCI/VRAM, and disk S.M.A.R.T. wear/hours/temperature. Export everything as a single styled HTML report."),
        new("4. Disk Tools & File Utilities",
            "• Disk Analyzer: Lists top subdirectories and largest files.\n" +
            "• Duplicate Finder: Safe 3-stage matching (size → partial SHA-256 → full SHA-256).\n" +
            "• File Unlocker: Shows processes locking a file.\n" +
            "• Free Space Wiper & ADS: 1–7 pass wipe (SSD warning) and NTFS Alternate Data Streams scanner.\n" +
            "• AES-256 Encrypt/Decrypt & Split/Join: Protect files with a password or split large archives."),
        new("5. System Managers & Diagnostics",
            "Full Process Manager (kill / priority / suspend), Context Menu Manager, Broken Shortcut (.lnk) Scanner, File Associations, Fonts, Crash Analyzer (BSOD / Minidump), Boot Time History (Event ID 100), Restore Points, Power Timeouts, Benchmark Center, and Desktop Icon Backup."),
        new("6. Uninstaller, Quarantine & Deep Cleaner",
            "Uninstalls Win32, MSIX, Scoop, and Chocolatey apps with Hunter Mode (◎) support. Removed leftovers and registry keys are backed up under 'Undo (Quarantine)' as ZIP + typed .reg files."),
        new("7. Feature Studio (ViVe) & Network / LAN",
            "Manage 17,000+ hidden Windows 11 features natively with Albacore.ViVe. Monitor live bandwidth, digital signatures, GeoIP, firewall rules, and scan your LAN for open ports with one-click HTTP/SMB/RDP/SSH shortcuts."),
        new("8. Auto Maintenance, Portable Mode & In-App Updates",
            "Settings are stored in %LOCALAPPDATA%\\WinCoreStudio\\, or alongside the app inside data\\ when 'portable.flag' exists. Use 'About & Settings' to back up/restore settings and download/apply updates directly in-app.")
    ];
}
