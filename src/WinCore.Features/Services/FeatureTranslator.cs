using System.Text.RegularExpressions;

using WinCore.Shared;
namespace WinCore.Features.Services;

public static class FeatureTranslator
{
    private static readonly Regex SplitCamelRegex = new(
        @"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])|[_\-\s]+",
        RegexOptions.Compiled);

    private static readonly Dictionary<string, string> TrWordMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["StartMenu"] = "Başlat Menüsü", ["Start"] = "Başlat", ["Taskbar"] = "Görev Çubuğu",
        ["Systray"] = "Sistem Tepsisi", ["Tray"] = "Sistem Tepsisi", ["FileExplorer"] = "Dosya Gezgini",
        ["Explorer"] = "Dosya Gezgini", ["Desktop"] = "Masaüstü", ["Spotlight"] = "Spotlight",
        ["Wallpaper"] = "Duvar Kağıdı", ["LockScreen"] = "Kilit Ekranı", ["Lockscreen"] = "Kilit Ekranı",
        ["Logon"] = "Oturum Açma", ["Widgets"] = "Araçlar (Widgets)", ["Widget"] = "Araç (Widget)",
        ["Copilot"] = "Copilot", ["Recall"] = "Recall", ["Battery"] = "Pil",
        ["EnergySaver"] = "Enerji Tasarrufu", ["EcoMode"] = "Eko Modu", ["Power"] = "Güç",
        ["Clock"] = "Saat", ["Seconds"] = "Saniye", ["ContextMenu"] = "Sağ Tık Menüsü",
        ["Menu"] = "Menü", ["Flyout"] = "Açılır Panel", ["DarkMode"] = "Koyu Tema",
        ["Theme"] = "Tema", ["Clipboard"] = "Pano", ["Notification"] = "Bildirim",
        ["Notifications"] = "Bildirimler", ["Toast"] = "Bildirim Balonu", ["Search"] = "Arama",
        ["Snap"] = "Pencere Yaslama", ["TouchKeyboard"] = "Dokunmatik Klavye", ["Keyboard"] = "Klavye",
        ["VoiceAccess"] = "Sesli Erişim", ["Speech"] = "Konuşma", ["Narrator"] = "Ekran Okuyucusu",
        ["Accessibility"] = "Erişilebilirlik", ["Camera"] = "Kamera", ["Audio"] = "Ses",
        ["Bluetooth"] = "Bluetooth", ["Wifi"] = "Wi-Fi", ["Network"] = "Ağ",
        ["Share"] = "Paylaşım", ["Print"] = "Yazdırma", ["Printer"] = "Yazıcı",
        ["GameBar"] = "Oyun Çubuğu", ["Gaming"] = "Oyun", ["Settings"] = "Ayarlar",
        ["Setting"] = "Ayar", ["TaskManager"] = "Görev Yöneticisi", ["Security"] = "Güvenlik",
        ["Policy"] = "İlke", ["Gpo"] = "Grup İlkesi", ["Telemetry"] = "Telemetri",
        ["SuggestedApps"] = "Önerilen Uygulamalar", ["Suggested"] = "Önerilen", ["Ads"] = "Reklamlar",
        ["RightClick"] = "Sağ Tık", ["Drag"] = "Sürükle", ["Drop"] = "Bırak",
        ["Tab"] = "Sekme", ["Tabs"] = "Sekmeler", ["Thumbnail"] = "Küçük Resim",
        ["Thumbnails"] = "Küçük Resimler", ["Icon"] = "Simge", ["Icons"] = "Simgeler",
        ["Badge"] = "Rozet", ["Badging"] = "Rozetleme", ["Animation"] = "Animasyon",
        ["Animations"] = "Animasyonlar", ["Perf"] = "Performans", ["Performance"] = "Performans",
        ["Improvements"] = "İyileştirmeleri", ["Improvement"] = "İyileştirmesi", ["Optimization"] = "Optimizasyonu",
        ["Cloud"] = "Bulut", ["CloudFiles"] = "Bulut Dosyaları", ["Update"] = "Güncelleme",
        ["Updates"] = "Güncellemeleri", ["Fix"] = "Düzeltmesi", ["Fixes"] = "Düzeltmeleri",
        ["BugFix"] = "Hata Düzeltmesi", ["Bugfix"] = "Hata Düzeltmesi", ["Servicing"] = "Bakım Yaması",
        ["Crash"] = "Çökme", ["Freeze"] = "Donma", ["Disable"] = "Devre Dışı Bırakma",
        ["Enable"] = "Etkinleştirme", ["Suppress"] = "Gizleme", ["Prevent"] = "Engelleme",
        ["Remove"] = "Kaldırma", ["Restore"] = "Geri Yükleme", ["Layout"] = "Düzeni",
        ["Window"] = "Pencere", ["Monitor"] = "Monitör", ["Display"] = "Ekran",
        ["Account"] = "Hesap", ["Consent"] = "Onay", ["Kiosk"] = "Kiosk Modu"
    };

    public static (string CategoryKey, string SummaryTr, string SummaryEn, bool IsInternalMaintenance) Analyze(string featureName)
    {
        if (string.IsNullOrWhiteSpace(featureName))
        {
            return ("Unknown",
                "Sözlükte adı kayıtlı değil (yalnızca ID ile tanımlı).",
                "Name not present in dictionary (ID-only entry).",
                false);
        }

        bool isMaintenance =
            featureName.StartsWith("Servicing_", StringComparison.OrdinalIgnoreCase) ||
            featureName.StartsWith("Bugfix", StringComparison.OrdinalIgnoreCase) ||
            featureName.StartsWith("BugFix", StringComparison.OrdinalIgnoreCase) ||
            featureName.StartsWith("Containment_", StringComparison.OrdinalIgnoreCase) ||
            featureName.Contains("Telemetry", StringComparison.OrdinalIgnoreCase) ||
            featureName.EndsWith("Fix", StringComparison.OrdinalIgnoreCase) ||
            featureName.EndsWith("Fixes", StringComparison.OrdinalIgnoreCase);

        string catKey = DetectCategoryKey(featureName, isMaintenance);
        var clean = Regex.Replace(featureName, @"_\d{6,}$", "");
        var tokens = SplitCamelRegex.Split(clean)
            .Where(t => !string.IsNullOrWhiteSpace(t) && !t.All(char.IsDigit))
            .ToList();

        var enPhrase = string.Join(" ", tokens);
        var trTokens = new List<string>();
        int i = 0;
        while (i < tokens.Count)
        {
            if (i + 1 < tokens.Count && TrWordMap.TryGetValue(tokens[i] + tokens[i + 1], out var pairTr))
            {
                trTokens.Add(pairTr);
                i += 2;
                continue;
            }

            trTokens.Add(TrWordMap.TryGetValue(tokens[i], out var singleTr) ? singleTr : tokens[i]);
            i++;
        }

        var trPhrase = string.Join(" ", trTokens.Distinct(StringComparer.OrdinalIgnoreCase));

        string summaryTr = isMaintenance
            ? $"{trPhrase} (Dahili hata/bakım kaydı — genelde dokunmanız gerekmez)"
            : trPhrase;

        string summaryEn = isMaintenance
            ? $"{enPhrase} (Internal servicing/bugfix flag — usually no need to modify)"
            : enPhrase;

        return (catKey, summaryTr, summaryEn, isMaintenance);
    }

    private static string DetectCategoryKey(string name, bool isMaintenance)
    {
        if (ContainsAny(name, "StartMenu", "Start_")) return "StartMenu";
        if (ContainsAny(name, "Taskbar", "Systray", "Jumplist", "Clock")) return "Taskbar";
        if (ContainsAny(name, "FileExplorer", "Explorer", "Folder", "CloudFiles", "ContextMenu")) return "FileExplorer";
        if (ContainsAny(name, "Spotlight", "Desktop", "Wallpaper", "DarkMode", "Theme")) return "Desktop";
        if (ContainsAny(name, "LockScreen", "Lockscreen", "Logon")) return "LockScreen";
        if (ContainsAny(name, "Widget", "Feeds")) return "Widgets";
        if (ContainsAny(name, "Copilot", "Recall", "AIX", "StudioEffect", "NPU")) return "AI";
        if (ContainsAny(name, "EnergySaver", "EcoMode", "Battery", "Power")) return "Power";
        if (ContainsAny(name, "Clipboard", "TouchKeyboard", "Keyboard", "IME", "Input", "Pen")) return "Input";
        if (ContainsAny(name, "Search")) return "Search";
        if (ContainsAny(name, "Notification", "Toast", "Snap")) return "Notification";
        if (ContainsAny(name, "Game", "HDR", "DirectX", "Graphics", "Display", "Monitor", "Audio", "Camera")) return "MediaGaming";
        if (ContainsAny(name, "Security", "Defender", "BitLocker", "Policy", "Credential", "Privacy", "Telemetry")) return "Security";
        if (ContainsAny(name, "VoiceAccess", "Narrator", "Magnifier", "Accessibility")) return "Accessibility";
        if (ContainsAny(name, "Settings", "TaskManager", "Update", "Printer", "Network", "Bluetooth")) return "Settings";
        if (isMaintenance) return "Maintenance";
        return "Other";
    }

    private static bool ContainsAny(string source, params string[] values)
    {
        foreach (var v in values)
        {
            if (source.Contains(v, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
