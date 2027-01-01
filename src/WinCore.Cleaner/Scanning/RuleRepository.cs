using System.Text.Json;
using WinCore.Cleaner.Models;
using WinCore.Shared;

namespace WinCore.Cleaner.Scanning;

public sealed class RuleRepository
{
    private readonly object _cacheLock = new();
    private IReadOnlyList<CommunityRule>? _cachedRules;
    private DateTime _cachedDirWriteUtc = DateTime.MinValue;
    private int _cachedFileCount = -1;

    public string RulesDirectory { get; }

    public RuleRepository(string? rulesDirectory = null)
    {
        RulesDirectory = rulesDirectory ?? ResolveDefaultRulesDirectory();
    }

    public static string ResolveDefaultRulesDirectory()
    {
        if (Directory.Exists(AppPaths.RulesDir))
            return AppPaths.RulesDir;

        string baseRules = Path.Combine(AppContext.BaseDirectory, "rules");
        if (Directory.Exists(baseRules)) return baseRules;

        string? current = AppContext.BaseDirectory;
        for (int i = 0; i < 6 && !string.IsNullOrEmpty(current); i++)
        {
            string dataRules = Path.Combine(current, "data", "rules");
            if (Directory.Exists(dataRules)) return dataRules;
            string candidate = Path.Combine(current, "rules");
            if (Directory.Exists(candidate)) return candidate;
            current = Directory.GetParent(current)?.FullName;
        }

        return AppPaths.RulesDir;
    }

    public IReadOnlyList<CommunityRule> LoadAllRules()
    {
        if (!Directory.Exists(RulesDirectory))
        {
            lock (_cacheLock)
            {
                _cachedRules = [];
                _cachedFileCount = 0;
                _cachedDirWriteUtc = DateTime.MinValue;
            }
            return [];
        }

        string[] files;
        DateTime dirWriteUtc;
        try
        {
            dirWriteUtc = Directory.GetLastWriteTimeUtc(RulesDirectory);
            files = Directory.GetFiles(RulesDirectory, "*.json");
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("RuleRepository", $"Failed to enumerate rules in {RulesDirectory}: {ex.Message}");
            return [];
        }

        lock (_cacheLock)
        {
            if (_cachedRules != null && _cachedFileCount == files.Length && _cachedDirWriteUtc == dirWriteUtc)
                return _cachedRules;
        }

        var rules = new List<CommunityRule>();
        foreach (string file in files)
        {
            string fileName = Path.GetFileName(file);
            if (fileName.Equals("schema.json", StringComparison.OrdinalIgnoreCase)) continue;

            try
            {
                string json = File.ReadAllText(file);
                var rule = JsonSerializer.Deserialize<CommunityRule>(json);
                if (rule != null && !string.IsNullOrWhiteSpace(rule.Id))
                {
                    rules.Add(rule);
                }
            }
            catch (Exception ex)
            {
                StudioLogService.Warn("RuleRepository", $"Malformed rule file skipped ({fileName}): {ex.Message}");
            }
        }

        var ordered = rules.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
        lock (_cacheLock)
        {
            _cachedRules = ordered;
            _cachedFileCount = files.Length;
            _cachedDirWriteUtc = dirWriteUtc;
        }

        return ordered;
    }

    public IReadOnlyList<CommunityRule> FindMatchingRules(InstalledApp app)
    {
        var all = LoadAllRules();
        var matches = new List<CommunityRule>();

        foreach (var rule in all)
        {
            bool nameMatch = rule.MatchNames.Any(mn =>
                app.Name.Equals(mn, StringComparison.OrdinalIgnoreCase) ||
                app.Name.Contains(mn, StringComparison.OrdinalIgnoreCase));

            bool ruleNameMatch = app.Name.Equals(rule.Name, StringComparison.OrdinalIgnoreCase);

            if (nameMatch || ruleNameMatch)
            {
                matches.Add(rule);
            }
        }

        return matches;
    }

    public static string ExpandPathVariables(string templatePath)
    {
        if (string.IsNullOrWhiteSpace(templatePath)) return string.Empty;

        string result = templatePath;
        var customVars = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["%PROGRAMFILES%"] = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            ["%PROGRAMFILES(X86)%"] = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            ["%PROGRAMDATA%"] = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            ["%APPDATA%"] = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            ["%LOCALAPPDATA%"] = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            ["%USERPROFILE%"] = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        };

        foreach (var kvp in customVars)
        {
            if (!string.IsNullOrEmpty(kvp.Value))
                result = result.Replace(kvp.Key, kvp.Value, StringComparison.OrdinalIgnoreCase);
        }

        return Environment.ExpandEnvironmentVariables(result);
    }
}
