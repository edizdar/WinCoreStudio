using System.Text.Json;
using System.Text.RegularExpressions;
using WinCore.Optimize.Models;
using WinCore.Shared;

namespace WinCore.Optimize.Services;

public sealed partial class WinUtilCatalogService
{
    private Dictionary<string, JsonElement> _localeTr = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, JsonElement> _localeEn = new(StringComparer.OrdinalIgnoreCase);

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

        if (locale.TryGetValue("applications", out var appLoc))
        {
            foreach (var app in Applications)
            {
                if (TryGetObject(appLoc, app.Id, out var entry) || TryGetObject(appLoc, app.FullKey, out entry))
                {
                    if (TryGetString(entry, "category", out var cat)) app.Category = StripSortPrefix(cat);
                    if (TryGetString(entry, "content", out var content)) app.Content = content;
                    if (TryGetString(entry, "description", out var desc)) app.Description = desc;
                }
            }
        }

        if (locale.TryGetValue("tweaks", out var twkLoc))
        {
            foreach (var twk in Tweaks)
            {
                if (TryGetObject(twkLoc, twk.Key, out var entry))
                {
                    if (TryGetString(entry, "Content", out var content)) twk.Content = content;
                    if (TryGetString(entry, "Description", out var desc)) twk.Description = desc;
                    if (TryGetString(entry, "category", out var cat))
                    {
                        twk.CategoryRaw = cat;
                        twk.CategoryDisplay = StripSortPrefix(cat);
                    }
                    if (entry.TryGetProperty("ComboItems", out var ci) && ci.ValueKind == JsonValueKind.Array)
                    {
                        twk.ComboItems = ci.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToList();
                    }
                }
            }
        }

        if (locale.TryGetValue("feature", out var featLoc))
        {
            foreach (var f in Features)
            {
                if (TryGetObject(featLoc, f.Key, out var entry))
                {
                    if (TryGetString(entry, "Content", out var content)) f.Content = content;
                    if (TryGetString(entry, "Description", out var desc)) f.Description = desc;
                    if (TryGetString(entry, "category", out var cat)) f.CategoryDisplay = StripSortPrefix(cat);
                }
            }
        }

        if (locale.TryGetValue("appx", out var appxLoc))
        {
            foreach (var a in AppxItems)
            {
                if (TryGetObject(appxLoc, a.Key, out var entry))
                {
                    if (TryGetString(entry, "Category", out var cat)) a.Category = cat;
                    if (TryGetString(entry, "Content", out var content)) a.Content = content;
                    if (TryGetString(entry, "Description", out var desc)) a.Description = desc;
                }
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
        if (!File.Exists(path)) { Applications = list; return; }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        foreach (var prop in doc.RootElement.EnumerateObject())
        {
            if (prop.Name.StartsWith('_') || prop.Value.ValueKind != JsonValueKind.Object) continue;
            var el = prop.Value;
            var iconPath = Path.Combine(AppPaths.WinUtilIconsDir, $"{prop.Name}.png");
            list.Add(new CatalogApp
            {
                Id = prop.Name,
                Category = StripSortPrefix(GetStr(el, "category")),
                Content = GetStr(el, "content"),
                Description = GetStr(el, "description"),
                Link = GetStr(el, "link"),
                WingetId = GetStr(el, "winget"),
                ChocoId = GetStr(el, "choco"),
                IsFoss = el.TryGetProperty("foss", out var f) && f.ValueKind == JsonValueKind.True,
                IconPath = File.Exists(iconPath) ? iconPath : string.Empty
            });
        }
        Applications = list.OrderBy(a => a.Category, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(a => a.Content, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private void LoadTweaks()
    {
        var path = Path.Combine(AppPaths.WinUtilDataDir, "tweaks.json");
        var list = new List<TweakDefinition>();
        if (!File.Exists(path)) { Tweaks = list; return; }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        foreach (var prop in doc.RootElement.EnumerateObject())
        {
            if (prop.Value.ValueKind != JsonValueKind.Object) continue;
            var el = prop.Value;
            var catRaw = GetStr(el, "category");
            var def = new TweakDefinition
            {
                Key = prop.Name,
                Content = GetStr(el, "Content"),
                Description = GetStr(el, "Description"),
                CategoryRaw = catRaw,
                CategoryDisplay = StripSortPrefix(catRaw),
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

            if (el.TryGetProperty("ComboItems", out var ci) && ci.ValueKind == JsonValueKind.Array)
                def.ComboItems.AddRange(ci.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0));

            list.Add(def);
        }
        Tweaks = list;
    }

    private void LoadFeatures()
    {
        var path = Path.Combine(AppPaths.WinUtilDataDir, "feature.json");
        var list = new List<WindowsFeatureItem>();
        if (!File.Exists(path)) { Features = list; return; }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        foreach (var prop in doc.RootElement.EnumerateObject())
        {
            if (prop.Value.ValueKind != JsonValueKind.Object) continue;
            var el = prop.Value;
            var item = new WindowsFeatureItem
            {
                Key = prop.Name,
                Content = GetStr(el, "Content"),
                Description = GetStr(el, "Description"),
                CategoryDisplay = StripSortPrefix(GetStr(el, "category")),
                Type = GetStr(el, "Type", "Checkbox"),
                FunctionName = GetStr(el, "function")
            };
            if (el.TryGetProperty("feature", out var fa) && fa.ValueKind == JsonValueKind.Array)
                item.Features.AddRange(fa.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0));
            if (el.TryGetProperty("InvokeScript", out var sa) && sa.ValueKind == JsonValueKind.Array)
                item.InvokeScripts.AddRange(sa.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0));
            list.Add(item);
        }
        Features = list;
    }

    private void LoadAppx()
    {
        var path = Path.Combine(AppPaths.WinUtilDataDir, "appx.json");
        var list = new List<AppxCatalogItem>();
        if (!File.Exists(path)) { AppxItems = list; return; }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        foreach (var prop in doc.RootElement.EnumerateObject())
        {
            if (prop.Value.ValueKind != JsonValueKind.Object) continue;
            var el = prop.Value;
            list.Add(new AppxCatalogItem
            {
                Key = prop.Name,
                Category = GetStr(el, "Category"),
                Content = GetStr(el, "Content"),
                Description = GetStr(el, "Description"),
                PackageId = GetStr(el, "PackageId"),
                StoreId = GetStr(el, "StoreId")
            });
        }
        AppxItems = list;
    }

    private void LoadDns()
    {
        var path = Path.Combine(AppPaths.WinUtilDataDir, "dns.json");
        var list = new List<DnsProviderInfo>();
        if (!File.Exists(path)) { DnsProviders = list; return; }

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

    private void LoadPresets()
    {
        var path = Path.Combine(AppPaths.WinUtilDataDir, "preset.json");
        var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path)) { Presets = map; return; }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        foreach (var prop in doc.RootElement.EnumerateObject())
        {
            if (prop.Value.ValueKind != JsonValueKind.Array) continue;
            map[prop.Name] = prop.Value.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToList();
        }
        Presets = map;
    }

    public static string StripSortPrefix(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        return SortPrefixRegex().Replace(raw, "").Trim();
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
