using WinCore.Features.Services;

using WinCore.Shared;
namespace WinCore.Features.Models;

public class CuratedFeature
{
    public string TitleTr { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public string Title => LocalizationService.IsTurkish ? TitleTr : TitleEn;

    public string CategoryKey { get; set; } = "Other";
    public string Category => FeatureCategories.GetCategoryName(CategoryKey);

    public string DescriptionTr { get; set; } = string.Empty;
    public string DescriptionEn { get; set; } = string.Empty;
    public string Description => LocalizationService.IsTurkish ? DescriptionTr : DescriptionEn;

    public string WhereToFindTr { get; set; } = string.Empty;
    public string WhereToFindEn { get; set; } = string.Empty;
    public string WhereToFind => LocalizationService.IsTurkish ? WhereToFindTr : WhereToFindEn;

    public string RiskLevelTr { get; set; } = "Güvenli";
    public string RiskLevelEn { get; set; } = "Safe";
    public string RiskLevel => LocalizationService.IsTurkish ? RiskLevelTr : RiskLevelEn;

    public string RecommendedHintTr { get; set; } = "Önerilen: Etkinleştir";
    public string RecommendedHintEn { get; set; } = "Recommended: Enable";
    public string RecommendedHint => LocalizationService.IsTurkish ? RecommendedHintTr : RecommendedHintEn;

    public string WhereLabel => LocalizationService.T("Nerede görünür: ", "Where to find: ");
    public string FeatureIdPrefix => LocalizationService.T("  •  Özellik ID: ", "  •  Feature ID: ");
    public string EnableBtnText => LocalizationService.T("Etkinleştir", "Enable");
    public string DisableBtnText => LocalizationService.T("Devre Dışı", "Disable");
    public string ResetBtnText => LocalizationService.T("Sıfırla", "Reset");

    public uint[] FeatureIds { get; set; } = Array.Empty<uint>();
    public string IdsText => string.Join(", ", FeatureIds);

    public string CurrentStatusKey { get; set; } = "Default";
    public string CurrentStatusText => CurrentStatusKey switch
    {
        "Enabled" => LocalizationService.T("Etkin", "Enabled"),
        "Disabled" => LocalizationService.T("Devre Dışı", "Disabled"),
        "Partial" => LocalizationService.T("Kısmen Etkin", "Partially Enabled"),
        _ => LocalizationService.T("Varsayılan", "Default")
    };

    public static List<CuratedFeature> GetPopularWindows11Features() => new()
    {
        new CuratedFeature
        {
            TitleTr = "Yeni Başlat Menüsü Tasarımı (Kategorili Görünüm)",
            TitleEn = "New Start Menu Design (Categorized Layout)",
            CategoryKey = "StartMenu",
            DescriptionTr = "Windows 11'in yenilenmiş, tüm uygulamaları tek ekranda ve otomatik kategoriler halinde gösteren yeni Başlat menüsü tasarımını açar.",
            DescriptionEn = "Enables the revamped Windows 11 Start menu layout displaying all apps on one view with automatic categories.",
            WhereToFindTr = "Başlat tuşuna bastığınızda yeni düzen doğrudan görünür.",
            WhereToFindEn = "Press the Start key to see the updated layout.",
            RiskLevelTr = "Görsel Değişiklik",
            RiskLevelEn = "Visual Change",
            RecommendedHintTr = "Önerilen: Etkinleştir",
            RecommendedHintEn = "Recommended: Enable",
            FeatureIds = new uint[] { 47205210 }
        },
        new CuratedFeature
        {
            TitleTr = "Başlat Menüsü Önerilen Uygulama / Reklam Bildirimleri",
            TitleEn = "Start Menu Suggested Apps & Promotions",
            CategoryKey = "StartMenu",
            DescriptionTr = "Başlat menüsünde Microsoft Store veya önerilen uygulama tanıtımlarını yöneten bayraklardır. Daha sade bir Başlat menüsü için devre dışı bırakabilirsiniz.",
            DescriptionEn = "Controls Microsoft Store and suggested app promotions in the Start menu. Disable for a cleaner Start menu.",
            WhereToFindTr = "Başlat Menüsü > Önerilenler bölümü.",
            WhereToFindEn = "Start Menu > Recommended section.",
            RiskLevelTr = "Gizlilik",
            RiskLevelEn = "Privacy",
            RecommendedHintTr = "Önerilen: Devre Dışı Bırak",
            RecommendedHintEn = "Recommended: Disable",
            FeatureIds = new uint[] { 55060465, 55060412 }
        },
        new CuratedFeature
        {
            TitleTr = "Görev Çubuğunda Pil Yüzdesi ve Renkli Yeni Pil Simgesi",
            TitleEn = "Taskbar Battery Percentage & Modern Colored Battery Icon",
            CategoryKey = "TaskbarPower",
            DescriptionTr = "Dizüstü bilgisayarlarda görev çubuğundaki pil simgesini yeniler (şarjda yeşil, düşük pilde turuncu/kırmızı) ve yanına pil yüzdesi yazma seçeneğini açar.",
            DescriptionEn = "Unlocks the modern color-coded battery indicator and the persistent battery percentage toggle on the taskbar.",
            WhereToFindTr = "Ayarlar > Sistem > Güç ve Pil > Pil yüzdesi.",
            WhereToFindEn = "Settings > System > Power & Battery > Battery percentage.",
            RiskLevelTr = "Güvenli",
            RiskLevelEn = "Safe",
            RecommendedHintTr = "Önerilen: Etkinleştir",
            RecommendedHintEn = "Recommended: Enable",
            FeatureIds = new uint[] { 48822452, 48433719 }
        },
        new CuratedFeature
        {
            TitleTr = "Sürükle-Paylaş Tepsisi (Drag Tray)",
            TitleEn = "Drag Tray (Drag-to-Share Flyout)",
            CategoryKey = "TaskbarPower",
            DescriptionTr = "Bir dosyayı farenizle ekranın üst kenarına sürüklediğinizde hızlı paylaşım tepsisinin açılmasını sağlar.",
            DescriptionEn = "Opens a quick-share flyout tray whenever you drag a file toward the top edge of the screen.",
            WhereToFindTr = "Herhangi bir dosyayı tutup ekranın en üst orta kısmına sürükleyin.",
            WhereToFindEn = "Drag any file to the top-center edge of your screen.",
            RiskLevelTr = "Deneysel",
            RiskLevelEn = "Experimental",
            RecommendedHintTr = "Önerilen: Etkinleştir",
            RecommendedHintEn = "Recommended: Enable",
            FeatureIds = new uint[] { 45624564, 53397005, 48433719 }
        },
        new CuratedFeature
        {
            TitleTr = "Küçük Görev Çubuğu Simgeleri ve Konum Seçenekleri",
            TitleEn = "Compact / Small Taskbar Icons & Layout Options",
            CategoryKey = "TaskbarPower",
            DescriptionTr = "Görev çubuğu simgelerini daha kompakt hale getiren ve görev çubuğu düzen seçeneklerini genişleten yeni özellikleri açar.",
            DescriptionEn = "Unlocks smaller taskbar button scaling and expanded taskbar layout customization options.",
            WhereToFindTr = "Ayarlar > Kişiselleştirme > Görev çubuğu > Görev çubuğu davranışları.",
            WhereToFindEn = "Settings > Personalization > Taskbar > Taskbar behaviors.",
            RiskLevelTr = "Deneysel",
            RiskLevelEn = "Experimental",
            RecommendedHintTr = "Önerilen: Etkinleştir",
            RecommendedHintEn = "Recommended: Enable",
            FeatureIds = new uint[] { 61161244, 61754985 }
        },
        new CuratedFeature
        {
            TitleTr = "Görev Çubuğu Saatinde Saniye Gösterme Desteği",
            TitleEn = "Show Seconds in System Tray Clock Support",
            CategoryKey = "TaskbarPower",
            DescriptionTr = "Sağ alt köşedeki saatte saniye bilgisinin gösterilmesiyle ilgili sistem ayarı desteğini etkinleştirir.",
            DescriptionEn = "Enables policy/setting support for displaying seconds in the system tray clock.",
            WhereToFindTr = "Ayarlar > Kişiselleştirme > Görev çubuğu > Görev çubuğu davranışları.",
            WhereToFindEn = "Settings > Personalization > Taskbar > Taskbar behaviors.",
            RiskLevelTr = "Güvenli",
            RiskLevelEn = "Safe",
            RecommendedHintTr = "Önerilen: Etkinleştir",
            RecommendedHintEn = "Recommended: Enable",
            FeatureIds = new uint[] { 45167965 }
        },
        new CuratedFeature
        {
            TitleTr = "Görev Çubuğu Genişletilebilir Düzen (Extensible Layout)",
            TitleEn = "Taskbar Extensible Layout Engine",
            CategoryKey = "TaskbarPower",
            DescriptionTr = "Görev çubuğu simge ve öğelerinin hizalanmasında kullanılan yeni esnek yerleşim motorunu etkinleştirir.",
            DescriptionEn = "Activates the updated flexible layout engine for taskbar items and alignment.",
            WhereToFindTr = "Görev çubuğu genel yerleşimi.",
            WhereToFindEn = "Applies across the Windows taskbar.",
            RiskLevelTr = "Görsel Değişiklik",
            RiskLevelEn = "Visual Change",
            RecommendedHintTr = "Önerilen: Etkinleştir",
            RecommendedHintEn = "Recommended: Enable",
            FeatureIds = new uint[] { 53818150 }
        },
        new CuratedFeature
        {
            TitleTr = "Görev Çubuğu Animasyon Düzeltmesi",
            TitleEn = "Taskbar Animation Smoothness Fix",
            CategoryKey = "TaskbarPower",
            DescriptionTr = "Görev çubuğu geçişlerindeki takılma ve gereksiz animasyon sorunlarını gideren optimizasyonu etkinleştirir.",
            DescriptionEn = "Enables animation suppression fixes to reduce stutter when switching or minimizing taskbar windows.",
            WhereToFindTr = "Pencere açma/küçültme sırasında görev çubuğunda hissedilir.",
            WhereToFindEn = "Visible when opening, switching, or minimizing taskbar windows.",
            RiskLevelTr = "Güvenli",
            RiskLevelEn = "Safe",
            RecommendedHintTr = "Önerilen: Etkinleştir",
            RecommendedHintEn = "Recommended: Enable",
            FeatureIds = new uint[] { 54557673 }
        },
        new CuratedFeature
        {
            TitleTr = "Enerji Tasarrufu Bildirim ve Durum İyileştirmeleri",
            TitleEn = "Energy Saver Notifications & Status Improvements",
            CategoryKey = "TaskbarPower",
            DescriptionTr = "Windows 11 Enerji Tasarrufu (Energy Saver) modunun akıllı bildirimlerini ve sistem durumu güncellemelerini açar.",
            DescriptionEn = "Enables updated Energy Saver status APIs and smart heuristic notifications.",
            WhereToFindTr = "Hızlı Ayarlar (Sağ alt) > Enerji Tasarrufu veya Ayarlar > Sistem > Güç ve Pil.",
            WhereToFindEn = "Quick Settings > Energy Saver or Settings > System > Power & Battery.",
            RiskLevelTr = "Güvenli",
            RiskLevelEn = "Safe",
            RecommendedHintTr = "Önerilen: Etkinleştir",
            RecommendedHintEn = "Recommended: Enable",
            FeatureIds = new uint[] { 56079640, 52055643 }
        },
        new CuratedFeature
        {
            TitleTr = "Dosya Gezgini Modern Resim Önizleme ve Galeri",
            TitleEn = "File Explorer Modern Image Preview & Gallery",
            CategoryKey = "FileExplorer",
            DescriptionTr = "Dosya Gezgini'nde fotoğraflar için geliştirilmiş önizleme panelini ve modern galeri deneyimini etkinleştirir.",
            DescriptionEn = "Enables enhanced image preview pane and modern Gallery features inside File Explorer.",
            WhereToFindTr = "Dosya Gezgini > Galeri veya sağdaki Ayrıntılar/Önizleme bölmesi.",
            WhereToFindEn = "File Explorer > Gallery or Details/Preview pane.",
            RiskLevelTr = "Güvenli",
            RiskLevelEn = "Safe",
            RecommendedHintTr = "Önerilen: Etkinleştir",
            RecommendedHintEn = "Recommended: Enable",
            FeatureIds = new uint[] { 41040327 }
        },
        new CuratedFeature
        {
            TitleTr = "Dosya Gezgini Komut Çubuğu Hızlandırması",
            TitleEn = "File Explorer Command Bar Flyout Performance",
            CategoryKey = "FileExplorer",
            DescriptionTr = "Dosya Gezgini üst komut çubuğundaki açılır menülerin daha hızlı açılmasını sağlayan performans iyileştirmesini etkinleştirir.",
            DescriptionEn = "Improves opening speed and responsiveness of File Explorer command bar dropdown menus.",
            WhereToFindTr = "Dosya Gezgini üst araç çubuğu (Yeni, Sırala, Görünüm menüleri).",
            WhereToFindEn = "File Explorer top toolbar (New, Sort, View flyouts).",
            RiskLevelTr = "Güvenli",
            RiskLevelEn = "Safe",
            RecommendedHintTr = "Önerilen: Etkinleştir",
            RecommendedHintEn = "Recommended: Enable",
            FeatureIds = new uint[] { 54917906 }
        },
        new CuratedFeature
        {
            TitleTr = "Sağ Tık Menüsü Performans İyileştirmesi",
            TitleEn = "Context Menu Speed & Latency Optimization",
            CategoryKey = "FileExplorer",
            DescriptionTr = "Dosya ve klasörlere sağ tıkladığınızda açılan bağlam menüsünün gecikmesini azaltan hızlandırmaları açar.",
            DescriptionEn = "Reduces delay and removes unnecessary waits when opening the Windows context menu.",
            WhereToFindTr = "Masaüstü veya Dosya Gezgini'nde herhangi bir dosyaya sağ tıklayın.",
            WhereToFindEn = "Right-click any file or folder in File Explorer or Desktop.",
            RiskLevelTr = "Güvenli",
            RiskLevelEn = "Safe",
            RecommendedHintTr = "Önerilen: Etkinleştir",
            RecommendedHintEn = "Recommended: Enable",
            FeatureIds = new uint[] { 54013257, 50916038 }
        },
        new CuratedFeature
        {
            TitleTr = "Dosya Gezgini Yeni Paylaşım ve Yapay Zeka Eylemleri",
            TitleEn = "File Explorer Modern Share & AI Actions",
            CategoryKey = "FileExplorer",
            DescriptionTr = "Dosyalara sağ tıklandığında sunulan yeni nesil paylaşım ve hızlı eylem seçeneklerini etkinleştirir.",
            DescriptionEn = "Enables modern context menu actions and quick AI/Share integrations for files.",
            WhereToFindTr = "Dosya Gezgini > Bir dosyaya sağ tıklayın > Eylemler / Paylaş.",
            WhereToFindEn = "File Explorer > Right-click a file > Actions / Share.",
            RiskLevelTr = "Deneysel",
            RiskLevelEn = "Experimental",
            RecommendedHintTr = "Önerilen: Etkinleştir",
            RecommendedHintEn = "Recommended: Enable",
            FeatureIds = new uint[] { 59193521 }
        },
        new CuratedFeature
        {
            TitleTr = "Masaüstü Spotlight Sağ Tık Menüsü",
            TitleEn = "Desktop Spotlight Right-Click Context Menu",
            CategoryKey = "Desktop",
            DescriptionTr = "Windows Spotlight duvar kağıdı kullanırken masaüstüne sağ tıklayıp fotoğraf bilgisini görmeyi ve sonraki fotoğrafa geçmeyi kolaylaştırır.",
            DescriptionEn = "Adds quick right-click options for viewing photo info and switching Windows Spotlight wallpapers.",
            WhereToFindTr = "Windows Spotlight arka planı aktifken masaüstüne sağ tıklayın.",
            WhereToFindEn = "Right-click Desktop while Windows Spotlight wallpaper is active.",
            RiskLevelTr = "Güvenli",
            RiskLevelEn = "Safe",
            RecommendedHintTr = "Önerilen: Etkinleştir",
            RecommendedHintEn = "Recommended: Enable",
            FeatureIds = new uint[] { 55823572 }
        },
        new CuratedFeature
        {
            TitleTr = "Görev Yöneticisi Koyu Tema Desteği",
            TitleEn = "Task Manager Dark Mode Theme",
            CategoryKey = "Desktop",
            DescriptionTr = "Görev Yöneticisi'nin Windows koyu temasıyla tam uyumlu koyu arayüzünü zorunlu olarak etkinleştirir.",
            DescriptionEn = "Forces dark theme support in Windows Task Manager.",
            WhereToFindTr = "Ctrl + Shift + Esc ile Görev Yöneticisi'ni açın.",
            WhereToFindEn = "Press Ctrl + Shift + Esc to open Task Manager.",
            RiskLevelTr = "Güvenli",
            RiskLevelEn = "Safe",
            RecommendedHintTr = "Önerilen: Etkinleştir",
            RecommendedHintEn = "Recommended: Enable",
            FeatureIds = new uint[] { 37204171 }
        },
        new CuratedFeature
        {
            TitleTr = "Araçlar (Widgets) Sol Gezinme Çubuğu",
            TitleEn = "Widgets Left Navigation Sidebar",
            CategoryKey = "Desktop",
            DescriptionTr = "Widgets panelinde hava durumu/araçlar ile haber akışını birbirinden ayıran yeni sol gezinme çubuğunu açar.",
            DescriptionEn = "Separates your Widgets dashboard from the news feed with a dedicated left navigation bar.",
            WhereToFindTr = "Win + W tuşuna basarak Araçlar (Widgets) panelini açın.",
            WhereToFindEn = "Press Win + W to open the Widgets board.",
            RiskLevelTr = "Görsel Değişiklik",
            RiskLevelEn = "Visual Change",
            RecommendedHintTr = "Önerilen: Etkinleştir",
            RecommendedHintEn = "Recommended: Enable",
            FeatureIds = new uint[] { 47370305 }
        },
        new CuratedFeature
        {
            TitleTr = "Kilit Ekranı Yeni İçerik ve Kartlar (NXT LockScreen)",
            TitleEn = "Lock Screen Live Cards & Content (NXT LockScreen)",
            CategoryKey = "Desktop",
            DescriptionTr = "Kilit ekranında hava durumu, finans ve spor gibi canlı bilgi kartlarını gösteren yeni kilit ekranı yapısını yönetir.",
            DescriptionEn = "Controls live weather, finance, and sports cards on the Windows 11 Lock Screen.",
            WhereToFindTr = "Win + L ile ekranı kilitlediğinizde veya Ayarlar > Kişiselleştirme > Kilit ekranı.",
            WhereToFindEn = "Press Win + L or open Settings > Personalization > Lock screen.",
            RiskLevelTr = "Görsel Değişiklik",
            RiskLevelEn = "Visual Change",
            RecommendedHintTr = "İsteğe bağlı (sade kilit ekranı için Devre Dışı)",
            RecommendedHintEn = "Optional (Disable for a clean lock screen)",
            FeatureIds = new uint[] { 49257501, 53252378 }
        },
        new CuratedFeature
        {
            TitleTr = "Windows Stüdyo Efektleri Sistem Tepsisi Simgesi",
            TitleEn = "Windows Studio Effects System Tray Quick Access",
            CategoryKey = "AI",
            DescriptionTr = "Uyumlu NPU (yapay zeka işlemcili) cihazlarda kamera arka plan bulanıklaştırma ve göz teması araçlarına görev çubuğundan hızlı erişim sağlar.",
            DescriptionEn = "Adds a quick-access tray icon for NPU camera effects (background blur, eye contact) on supported hardware.",
            WhereToFindTr = "Kamera açıkken sağ alt sistem tepsisinde görünür.",
            WhereToFindEn = "Appears in the system tray while your camera is active.",
            RiskLevelTr = "Güvenli",
            RiskLevelEn = "Safe",
            RecommendedHintTr = "Önerilen: Etkinleştir (NPU varsa)",
            RecommendedHintEn = "Recommended: Enable (if NPU supported)",
            FeatureIds = new uint[] { 46107637 }
        },
        new CuratedFeature
        {
            TitleTr = "Windows Recall (Ekran Görüntüsü Geçmişi) Bileşeni",
            TitleEn = "Windows Recall Snapshot Component",
            CategoryKey = "AI",
            DescriptionTr = "Windows'un ekran etkinliklerini kaydeden Recall özelliğinin sistem bileşenini kontrol eder. Gizlilik için kapalı tutmak isteyebilirsiniz.",
            DescriptionEn = "Controls the Windows Recall screen snapshot component. Disable if you prefer stricter privacy.",
            WhereToFindTr = "Ayarlar > Gizlilik ve Güvenlik > Recall ve anlık görüntüler.",
            WhereToFindEn = "Settings > Privacy & Security > Recall & snapshots.",
            RiskLevelTr = "Gizlilik",
            RiskLevelEn = "Privacy",
            RecommendedHintTr = "Önerilen: Gizlilik için Devre Dışı Bırak",
            RecommendedHintEn = "Recommended: Disable for privacy",
            FeatureIds = new uint[] { 53188129, 51454687 }
        },
        new CuratedFeature
        {
            TitleTr = "Sağ Tık Menüsünde Copilot İstemi",
            TitleEn = "Copilot Prompt in Context Menu",
            CategoryKey = "AI",
            DescriptionTr = "Bağlam menüsünde Copilot yapay zeka kısayolunun gösterilmesini kontrol eder.",
            DescriptionEn = "Controls whether the Copilot prompt shortcut appears in context menus.",
            WhereToFindTr = "Dosya veya metin üzerinde sağ tık menüsü.",
            WhereToFindEn = "Right-click context menu on supported items.",
            RiskLevelTr = "Gizlilik",
            RiskLevelEn = "Privacy",
            RecommendedHintTr = "İsteğe bağlı (Aç veya Kapat)",
            RecommendedHintEn = "Optional (Enable or Disable)",
            FeatureIds = new uint[] { 48645912 }
        },
        new CuratedFeature
        {
            TitleTr = "Çoklu Monitörde En Hızlı Monitör Saat Senkronizasyonu",
            TitleEn = "Multi-Monitor Fastest Refresh Rate Compositor Clock",
            CategoryKey = "Performance",
            DescriptionTr = "Birden fazla monitör (ör. 144Hz + 60Hz) kullanırken Windows pencere birleştiricisinin en yüksek yenileme hızına sahip monitörü baz almasını sağlar.",
            DescriptionEn = "Syncs the Windows desktop compositor clock to your highest refresh-rate monitor in mixed-Hz multi-monitor setups.",
            WhereToFindTr = "Çoklu monitör kurulumlarında akıcılık artışı olarak hissedilir.",
            WhereToFindEn = "Noticeable smoothness improvement on mixed refresh-rate multi-monitor setups.",
            RiskLevelTr = "Güvenli",
            RiskLevelEn = "Safe",
            RecommendedHintTr = "Önerilen: Etkinleştir (Çoklu monitör varsa)",
            RecommendedHintEn = "Recommended: Enable (for multi-monitor)",
            FeatureIds = new uint[] { 42996897 }
        },
        new CuratedFeature
        {
            TitleTr = "Windows 11 24H2/25H2 Toplu Yeni Özellik Paketi (Master ID)",
            TitleEn = "Windows 11 24H2/25H2 Master Feature Rollout Bundle",
            CategoryKey = "Performance",
            DescriptionTr = "Microsoft'un kademeli olarak dağıttığı (CFR) güncel Windows 11 arayüz ve sistem yeniliklerinin toplu anahtarını etkinleştirir.",
            DescriptionEn = "Activates Microsoft's Controlled Feature Rollout (CFR) master bundle for upcoming 24H2/25H2 UI and system updates.",
            WhereToFindTr = "Yeniden başlatma sonrası Ayarlar, Görev Çubuğu ve Dosya Gezgini genelinde yeni özellikler açılır.",
            WhereToFindEn = "Unlocks staged features across Settings, Taskbar, and File Explorer after reboot.",
            RiskLevelTr = "Deneysel",
            RiskLevelEn = "Experimental",
            RecommendedHintTr = "Önerilen: Yedek aldıktan sonra Etkinleştir",
            RecommendedHintEn = "Recommended: Enable after creating a backup",
            FeatureIds = new uint[] { 57048226 }
        }
    };
}
