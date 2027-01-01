using System.Text;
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

            var json = File.ReadAllText(target, Encoding.UTF8);
            var settings = JsonSerializer.Deserialize<StudioSettings>(json, JsonOptions);
            if (settings is null)
            {
                BackupCorruptFile(target, "Deserialized null");
                return new StudioSettings();
            }

            settings.Normalize();
            return settings;
        }
        catch (Exception ex)
        {
            BackupCorruptFile(target, ex.Message);
            return new StudioSettings();
        }
    }

    public void Save(string? path = null)
    {
        var target = path ?? AppPaths.SettingsPath;
        string? tempPath = null;
        try
        {
            Normalize();
            var dir = Path.GetDirectoryName(target);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);

            var json = JsonSerializer.Serialize(this, JsonOptions);
            tempPath = $"{target}.{Guid.NewGuid():N}.tmp";
            File.WriteAllText(tempPath, json, Encoding.UTF8);
            File.Move(tempPath, target, overwrite: true);
            tempPath = null;
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Settings", $"Failed to save settings to '{target}': {ex.Message}");
        }
        finally
        {
            if (tempPath is not null && File.Exists(tempPath))
            {
                try { File.Delete(tempPath); } catch { /* ignore temp cleanup */ }
            }
        }
    }

    public void ExportBackup(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Backup path cannot be empty.", nameof(path));

        Normalize();
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(this, JsonOptions);
        var tempPath = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(tempPath, json, Encoding.UTF8);
            File.Move(tempPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try { File.Delete(tempPath); } catch { /* ignore temp cleanup */ }
            }
        }
    }

    public static StudioSettings ImportBackup(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Backup path cannot be empty.", nameof(path));
        if (!File.Exists(path))
            throw new FileNotFoundException("Settings backup file not found.", path);

        var json = File.ReadAllText(path, Encoding.UTF8);
        var settings = JsonSerializer.Deserialize<StudioSettings>(json, JsonOptions)
            ?? throw new InvalidDataException("Settings backup JSON is empty or invalid.");

        settings.Normalize();
        return settings;
    }

    private void Normalize()
    {
        Language = NormalizeLanguage(Language);
        Theme = NormalizeTheme(Theme);
        FontScale = Math.Clamp(FontScale, 0.85, 1.4);
    }

    private static void BackupCorruptFile(string target, string reason)
    {
        try
        {
            if (File.Exists(target))
            {
                var bakPath = target + ".bak";
                File.Copy(target, bakPath, overwrite: true);
                StudioLogService.Warn("Settings", $"Corrupt settings file backed up to '{bakPath}': {reason}");
            }
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Settings", $"Could not back up corrupt settings file '{target}': {ex.Message}");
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
