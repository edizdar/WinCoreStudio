using System.Text.Json;
using System.Text.RegularExpressions;
using WinCore.Optimize.Models;
using WinCore.Shared;

namespace WinCore.Optimize.Services;

public sealed partial class WinUtilCatalogService
{
    private Dictionary<string, JsonElement> _localeTr = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, JsonElement> _localeEn = new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, (string Category, string Content, string Description)> _appFallbacks = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (string CategoryRaw, string CategoryDisplay, string Content, string Description, List<string> ComboItems)> _tweakFallbacks = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (string CategoryDisplay, string Content, string Description)> _featureFallbacks = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (string Category, string Content, string Description)> _appxFallbacks = new(StringComparer.OrdinalIgnoreCase);

    public List<CatalogApp> Applications { get; private set; } = [];
    public List<TweakDefinition> Tweaks { get; private set; } = [];
    public List<WindowsFeatureItem> Features { get; private set; } = [];
    public List<AppxCatalogItem> AppxItems { get; private set; } = [];
    public List<DnsProviderInfo> DnsProviders { get; private set; } = [];
    public Dictionary<string, List<string>> Presets { get; private set; } = new(StringComparer.OrdinalIgnoreCase);

    public void LoadAll()
    {
        LoadLocales();
        LoadApplications();
        LoadTweaks();
        LoadFeatures();
        LoadAppx();
        LoadDns();
        LoadPresets();
        ApplyCurrentLocale();
    }

    public void ApplyCurrentLocale()
    {
        var locale = LocalizationService.IsTurkish ? _localeTr : _localeEn;

        locale.TryGetValue("applications", out var appLoc);
        foreach (var app in Applications)
        {
            if (_appFallbacks.TryGetValue(app.Id, out var fb))
            {
                app.Category = fb.Category;
                app.Content = fb.Content;
                app.Description = fb.Description;
            }
            if (appLoc.ValueKind == JsonValueKind.Object &&
                (TryGetObject(appLoc, app.Id, out var entry) || TryGetObject(appLoc, app.FullKey, out entry)))
            {
                if (TryGetString(entry, "category", out var cat)) app.Category = StripSortPrefix(cat);
                if (TryGetString(entry, "content", out var content)) app.Content = content;
                if (TryGetString(entry, "description", out var desc)) app.Description = desc;
            }
        }

        locale.TryGetValue("tweaks", out var twkLoc);
        foreach (var twk in Tweaks)
        {
            if (_tweakFallbacks.TryGetValue(twk.Key, out var fb))
            {
                twk.CategoryRaw = fb.CategoryRaw;
                twk.CategoryDisplay = fb.CategoryDisplay;
                twk.Content = fb.Content;
                twk.Description = fb.Description;
                twk.ComboItems = [.. fb.ComboItems];
            }
            if (twkLoc.ValueKind == JsonValueKind.Object && TryGetObject(twkLoc, twk.Key, out var entry))
            {
                if (TryGetString(entry, "Content", out var content)) twk.Content = content;
                if (TryGetString(entry, "Description", out var desc)) twk.Description = desc;
                if (TryGetString(entry, "category", out var cat))
                {
                    twk.CategoryRaw = cat;
                    twk.CategoryDisplay = StripSortPrefix(cat);
                }
                if (TryGetComboItems(entry, out var ci))
                    twk.ComboItems = ci;
            }
        }

        locale.TryGetValue("feature", out var featLoc);
        foreach (var f in Features)
        {
            if (_featureFallbacks.TryGetValue(f.Key, out var fb))
            {
                f.CategoryDisplay = fb.CategoryDisplay;
                f.Content = fb.Content;
                f.Description = fb.Description;
            }
            if (featLoc.ValueKind == JsonValueKind.Object && TryGetObject(featLoc, f.Key, out var entry))
            {
                if (TryGetString(entry, "Content", out var content)) f.Content = content;
                if (TryGetString(entry, "Description", out var desc)) f.Description = desc;
                if (TryGetString(entry, "category", out var cat)) f.CategoryDisplay = StripSortPrefix(cat);
            }
        }

        locale.TryGetValue("appx", out var appxLoc);
        foreach (var a in AppxItems)
        {
            if (_appxFallbacks.TryGetValue(a.Key, out var fb))
            {
                a.Category = fb.Category;
                a.Content = fb.Content;
                a.Description = fb.Description;
            }
            if (appxLoc.ValueKind == JsonValueKind.Object && TryGetObject(appxLoc, a.Key, out var entry))
            {
                if (TryGetString(entry, "Category", out var cat)) a.Category = cat;
                if (TryGetString(entry, "Content", out var content)) a.Content = content;
                if (TryGetString(entry, "Description", out var desc)) a.Description = desc;
            }
        }
    }

    private void LoadLocales()
    {
        _localeTr = LoadLocaleFile(Path.Combine(AppPaths.WinUtilLocalesDir, "tr.json"));
        _localeEn = LoadLocaleFile(Path.Combine(AppPaths.WinUtilLocalesDir, "en.json"));
    }

    private static Dictionary<string, JsonElement> LoadLocaleFile(string path)
    {
        var map = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path)) return map;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var prop in doc.RootElement.EnumerateObject())
                map[prop.Name] = prop.Value.Clone();
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Catalog", $"Failed to parse locale {Path.GetFileName(path)}: {ex.Message}");
        }
        return map;
    }

    private void LoadApplications()
    {
        var path = Path.Combine(AppPaths.WinUtilDataDir, "applications.json");
        var list = new List<CatalogApp>();
        _appFallbacks.Clear();
        if (!File.Exists(path)) { Applications = list; return; }

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Name.StartsWith('_') || prop.Value.ValueKind != JsonValueKind.Object) continue;
                var el = prop.Value;
                var iconPath = Path.Combine(AppPaths.WinUtilIconsDir, $"{prop.Name}.png");
                var cat = StripSortPrefix(GetStr(el, "category"));
                var content = GetStr(el, "content");
                var desc = GetStr(el, "description");
                list.Add(new CatalogApp
                {
                    Id = prop.Name,
                    Category = cat,
                    Content = content,
                    Description = desc,
                    Link = GetStr(el, "link"),
                    WingetId = GetStr(el, "winget"),
                    ChocoId = GetStr(el, "choco"),
                    IsFoss = el.TryGetProperty("foss", out var f) && f.ValueKind == JsonValueKind.True,
                    IconPath = File.Exists(iconPath) ? iconPath : string.Empty
                });
                _appFallbacks[prop.Name] = (cat, content, desc);
            }
            Applications = list.OrderBy(a => a.Category, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(a => a.Content, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Catalog", $"Failed to parse applications.json: {ex.Message}");
            Applications = [];
        }
    }

    private void LoadTweaks()
    {
        var path = Path.Combine(AppPaths.WinUtilDataDir, "tweaks.json");
        var list = new List<TweakDefinition>();
        _tweakFallbacks.Clear();
        if (!File.Exists(path)) { Tweaks = list; return; }

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Value.ValueKind != JsonValueKind.Object) continue;
                var el = prop.Value;
                var catRaw = GetStr(el, "category");
                var catDisp = StripSortPrefix(catRaw);
                var content = GetStr(el, "Content");
                var desc = GetStr(el, "Description");
                var def = new TweakDefinition
                {
                    Key = prop.Name,
                    Content = content,
                    Description = desc,
                    CategoryRaw = catRaw,
                    CategoryDisplay = catDisp,
                    Panel = GetStr(el, "panel", "1"),
                    Type = GetStr(el, "Type", "Checkbox"),
                    Link = GetStr(el, "link")
                };

                if (el.TryGetProperty("registry", out var regArr) && regArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var r in regArr.EnumerateArray())
                    {
                        def.Registry.Add(new TweakRegistryEntry
                        {
                            Path = GetStr(r, "Path"),
                            Name = GetStr(r, "Name"),
                            Type = GetStr(r, "Type", "DWord"),
                            Value = GetStr(r, "Value"),
                            OriginalValue = GetStr(r, "OriginalValue"),
                            DefaultState = r.TryGetProperty("DefaultState", out var ds) ? ds.ToString() : null
                        });
                    }
                }

                if (el.TryGetProperty("service", out var svcArr) && svcArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var s in svcArr.EnumerateArray())
                    {
                        def.Services.Add(new TweakServiceEntry
                        {
                            Name = GetStr(s, "Name"),
                            StartupType = GetStr(s, "StartupType"),
                            OriginalType = GetStr(s, "OriginalType")
                        });
                    }
                }

                if (el.TryGetProperty("InvokeScript", out var inv) && inv.ValueKind == JsonValueKind.Array)
                    def.InvokeScripts.AddRange(inv.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0));

                if (el.TryGetProperty("UndoScript", out var undo) && undo.ValueKind == JsonValueKind.Array)
                    def.UndoScripts.AddRange(undo.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0));

                if (TryGetComboItems(el, out var ci))
                    def.ComboItems.AddRange(ci);

                _tweakFallbacks[prop.Name] = (catRaw, catDisp, content, desc, [.. def.ComboItems]);
                list.Add(def);
            }
            Tweaks = list;
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Catalog", $"Failed to parse tweaks.json: {ex.Message}");
            Tweaks = [];
        }
    }

    private void LoadFeatures()
    {
        var path = Path.Combine(AppPaths.WinUtilDataDir, "feature.json");
        var list = new List<WindowsFeatureItem>();
        _featureFallbacks.Clear();
        if (!File.Exists(path)) { Features = list; return; }

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Value.ValueKind != JsonValueKind.Object) continue;
                var el = prop.Value;
                var catDisp = StripSortPrefix(GetStr(el, "category"));
                var content = GetStr(el, "Content");
                var desc = GetStr(el, "Description");
                var item = new WindowsFeatureItem
                {
                    Key = prop.Name,
                    Content = content,
                    Description = desc,
                    CategoryDisplay = catDisp,
                    Type = GetStr(el, "Type", "Checkbox"),
                    FunctionName = GetStr(el, "function")
                };
                if (el.TryGetProperty("feature", out var fa) && fa.ValueKind == JsonValueKind.Array)
                    item.Features.AddRange(fa.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0));
                if (el.TryGetProperty("InvokeScript", out var sa) && sa.ValueKind == JsonValueKind.Array)
                    item.InvokeScripts.AddRange(sa.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0));
                _featureFallbacks[prop.Name] = (catDisp, content, desc);
                list.Add(item);
            }
            Features = list;
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Catalog", $"Failed to parse feature.json: {ex.Message}");
            Features = [];
        }
    }

    private void LoadAppx()
    {
        var path = Path.Combine(AppPaths.WinUtilDataDir, "appx.json");
        var list = new List<AppxCatalogItem>();
        _appxFallbacks.Clear();
        if (!File.Exists(path)) { AppxItems = list; return; }

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Value.ValueKind != JsonValueKind.Object) continue;
                var el = prop.Value;
                var cat = GetStr(el, "Category");
                var content = GetStr(el, "Content");
                var desc = GetStr(el, "Description");
                list.Add(new AppxCatalogItem
                {
                    Key = prop.Name,
                    Category = cat,
                    Content = content,
                    Description = desc,
                    PackageId = GetStr(el, "PackageId"),
                    StoreId = GetStr(el, "StoreId")
                });
                _appxFallbacks[prop.Name] = (cat, content, desc);
            }
            AppxItems = list;
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Catalog", $"Failed to parse appx.json: {ex.Message}");
            AppxItems = [];
        }
    }

    private void LoadDns()
    {
        var path = Path.Combine(AppPaths.WinUtilDataDir, "dns.json");
        var list = new List<DnsProviderInfo>();
        if (!File.Exists(path)) { DnsProviders = list; return; }

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Value.ValueKind != JsonValueKind.Object) continue;
                var el = prop.Value;
                list.Add(new DnsProviderInfo
                {
                    Key = prop.Name,
                    Primary = GetStr(el, "Primary"),
                    Secondary = GetStr(el, "Secondary"),
                    Primary6 = GetStr(el, "Primary6"),
                    Secondary6 = GetStr(el, "Secondary6"),
                    DohTemplate = GetStr(el, "DohTemplate"),
                    BenchmarkEligible = el.TryGetProperty("BenchmarkEligible", out var b) && b.ValueKind == JsonValueKind.True
                });
            }
            DnsProviders = list;
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Catalog", $"Failed to parse dns.json: {ex.Message}");
            DnsProviders = [];
        }
    }

    private void LoadPresets()
    {
        var path = Path.Combine(AppPaths.WinUtilDataDir, "preset.json");
        var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path)) { Presets = map; return; }

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Value.ValueKind != JsonValueKind.Array) continue;
                map[prop.Name] = prop.Value.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToList();
            }
            Presets = map;
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Catalog", $"Failed to parse preset.json: {ex.Message}");
            Presets = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public static string StripSortPrefix(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        return SortPrefixRegex().Replace(raw, "").Trim();
    }

    private static bool TryGetComboItems(JsonElement el, out List<string> items)
    {
        items = [];
        if (!el.TryGetProperty("ComboItems", out var ci))
            return false;

        if (ci.ValueKind == JsonValueKind.Array)
        {
            items = ci.EnumerateArray()
                .Select(x => x.GetString() ?? "")
                .Where(x => x.Length > 0)
                .ToList();
            return true;
        }

        if (ci.ValueKind == JsonValueKind.String)
        {
            var raw = ci.GetString();
            if (!string.IsNullOrWhiteSpace(raw))
            {
                items = raw.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
                return true;
            }
        }

        return false;
    }

    private static string GetStr(JsonElement el, string prop, string fallback = "")
    {
        if (el.TryGetProperty(prop, out var v))
        {
            return v.ValueKind switch
            {
                JsonValueKind.String => v.GetString() ?? fallback,
                JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => v.ToString(),
                _ => fallback
            };
        }
        return fallback;
    }

    private static bool TryGetObject(JsonElement parent, string key, out JsonElement result)
    {
        if (parent.ValueKind == JsonValueKind.Object)
        {
            if (parent.TryGetProperty(key, out result) && result.ValueKind == JsonValueKind.Object)
                return true;
            foreach (var p in parent.EnumerateObject())
            {
                if (p.Name.Equals(key, StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == JsonValueKind.Object)
                {
                    result = p.Value;
                    return true;
                }
            }
        }
        result = default;
        return false;
    }

    private static bool TryGetString(JsonElement parent, string key, out string value)
    {
        if (parent.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String)
        {
            value = v.GetString() ?? "";
            return true;
        }
        value = string.Empty;
        return false;
    }

    [GeneratedRegex("^.*__")]
    private static partial Regex SortPrefixRegex();
}
