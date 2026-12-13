using WinCore.Shared;

namespace WinCore.Features.Services;

public static class FeatureCategories
{
    public static string GetCategoryName(string key) => key switch
    {
        "StartMenu" => LocalizationService.T("Başlat Menüsü", "Start Menu"),
        "Taskbar" => LocalizationService.T("Görev Çubuğu", "Taskbar"),
        "TaskbarPower" => LocalizationService.T("Görev Çubuğu ve Pil", "Taskbar & Power"),
        "FileExplorer" => LocalizationService.T("Dosya Gezgini", "File Explorer"),
        "Desktop" => LocalizationService.T("Masaüstü ve Sistem", "Desktop & System"),
        "LockScreen" => LocalizationService.T("Kilit Ekranı", "Lock Screen"),
        "Widgets" => LocalizationService.T("Araç Takımları", "Widgets"),
        "AI" => LocalizationService.T("Yapay Zeka ve Copilot", "AI & Copilot"),
        "Power" => LocalizationService.T("Güç ve Pil", "Power & Battery"),
        "Input" => LocalizationService.T("Giriş ve Klavye", "Input & Keyboard"),
        "Search" => LocalizationService.T("Arama", "Search"),
        "Notification" => LocalizationService.T("Bildirimler", "Notifications"),
        "MediaGaming" => LocalizationService.T("Medya ve Oyun", "Media & Gaming"),
        "Security" => LocalizationService.T("Güvenlik ve Gizlilik", "Security & Privacy"),
        "Settings" => LocalizationService.T("Ayarlar", "Settings"),
        "Accessibility" => LocalizationService.T("Erişilebilirlik", "Accessibility"),
        "Performance" => LocalizationService.T("Performans ve Sistem", "Performance & System"),
        "Maintenance" => LocalizationService.T("Sistem Bakım / Hata Düzeltme", "Maintenance / Bugfix"),
        "Unknown" => LocalizationService.T("Bilinmeyen / Sözlük Dışı", "Unknown / Undocumented"),
        _ => LocalizationService.T("Diğer", "Other")
    };
}
