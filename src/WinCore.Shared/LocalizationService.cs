using System.Globalization;

namespace WinCore.Shared;

public static class LocalizationService
{
    private static volatile string _configuredLanguage = "Auto";

    public static event Action? LanguageChanged;

    public static string ConfiguredLanguage => _configuredLanguage;

    public static string EffectiveLanguage =>
        _configuredLanguage switch
        {
            "TR" => "TR",
            "EN" => "EN",
            _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("tr", StringComparison.OrdinalIgnoreCase)
                ? "TR"
                : "EN"
        };

    public static string CurrentLanguage => EffectiveLanguage;

    public static bool IsTurkish => EffectiveLanguage.Equals("TR", StringComparison.OrdinalIgnoreCase);

    public static void SetLanguage(string language)
    {
        var normalized = language?.Trim().ToUpperInvariant() switch
        {
            "TR" => "TR",
            "EN" => "EN",
            _ => "Auto"
        };

        var prevEffective = EffectiveLanguage;
        var prevConfigured = _configuredLanguage;
        _configuredLanguage = normalized;

        if (!string.Equals(prevConfigured, _configuredLanguage, StringComparison.Ordinal) ||
            !string.Equals(prevEffective, EffectiveLanguage, StringComparison.Ordinal))
        {
            LanguageChanged?.Invoke();
        }
    }

    public static string T(string tr, string en) => IsTurkish ? tr : en;

    public static string Format(string trFmt, string enFmt, params object[] args) =>
        string.Format(CultureInfo.CurrentCulture, IsTurkish ? trFmt : enFmt, args);
}
