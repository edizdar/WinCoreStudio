using System.Text.Json;

namespace WinCore.Shared;

public sealed class StudioSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public string Language { get; set; } = "Auto"; // "Auto" | "TR" | "EN"
    public string Theme { get; set; } = "Dark";    // "Dark" | "Light" | "Auto"
    public bool IsExpertMode { get; set; } = false;
    public double FontScale { get; set; } = 1.0;

    public static StudioSettings Load(string? path = null)
    {
        var target = path ?? AppPaths.SettingsPath;
        try
        {
            if (!File.Exists(target))
                return new StudioSettings();

            var json = File.ReadAllText(target);
            var settings = JsonSerializer.Deserialize<StudioSettings>(json, JsonOptions) ?? new StudioSettings();
            settings.Language = NormalizeLanguage(settings.Language);
            settings.Theme = NormalizeTheme(settings.Theme);
            settings.FontScale = Math.Clamp(settings.FontScale, 0.85, 1.4);
            return settings;
        }
        catch
        {
            return new StudioSettings();
        }
    }

    public void Save(string? path = null)
    {
        var target = path ?? AppPaths.SettingsPath;
        try
        {
            var dir = Path.GetDirectoryName(target);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);
            var json = JsonSerializer.Serialize(this, JsonOptions);
            File.WriteAllText(target, json);
        }
        catch
        {
            // Never crash on settings persistence failure
        }
    }

    private static string NormalizeLanguage(string? value) =>
        value?.Trim().ToUpperInvariant() switch
        {
            "TR" => "TR",
            "EN" => "EN",
            _ => "Auto"
        };

    private static string NormalizeTheme(string? value) =>
        value?.Trim() switch
        {
            "Light" or "light" => "Light",
            "Auto" or "auto" => "Auto",
            _ => "Dark"
        };
}
