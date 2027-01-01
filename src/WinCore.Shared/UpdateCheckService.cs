using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WinCore.Shared;

public sealed class UpdateCheckResult
{
    public bool Success { get; init; }
    public bool IsUpdateAvailable { get; init; }
    public string CurrentVersion { get; init; } = "1.1.6";
    public string LatestVersion { get; init; } = "1.1.6";
    public string ReleaseUrl { get; init; } = "https://github.com/edizdar/WinCoreStudio/releases/latest";
    public string ReleaseNotes { get; init; } = string.Empty;
    public string ErrorMessage { get; init; } = string.Empty;
    public string AssetUrl { get; init; } = string.Empty;
    public string AssetName { get; init; } = string.Empty;
    public long AssetSize { get; init; }
}

public sealed partial class UpdateCheckService
{
    private const string DefaultRepo = "edizdar/WinCoreStudio";
    private const int MaxResponseBytes = 2 * 1024 * 1024;
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"WinCoreStudio/{GetCurrentVersion()}");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public static string GetCurrentVersion()
    {
        var ver = Assembly.GetEntryAssembly()?.GetName().Version
                  ?? Assembly.GetExecutingAssembly().GetName().Version;
        return ver is null ? "1.1.6" : $"{ver.Major}.{ver.Minor}.{Math.Max(0, ver.Build)}";
    }

    public static bool IsValidRepoSlug(string? repoSlug) =>
        !string.IsNullOrWhiteSpace(repoSlug) && RepoSlugRegex().IsMatch(repoSlug.Trim());

    public static bool IsNewerVersion(string latestVersion, string currentVersion)
    {
        var cleanLatest = StripPrefix(latestVersion);
        var cleanCurrent = StripPrefix(currentVersion);
        if (Version.TryParse(cleanLatest, out var latest) && Version.TryParse(cleanCurrent, out var current))
        {
            var normLatest = new Version(latest.Major, latest.Minor, Math.Max(0, latest.Build));
            var normCurrent = new Version(current.Major, current.Minor, Math.Max(0, current.Build));
            return normLatest > normCurrent;
        }
        return false;
    }

    public static (string Url, string Name, long Size) SelectWindowsAsset(JsonElement assetsArray)
    {
        if (assetsArray.ValueKind != JsonValueKind.Array)
            return (string.Empty, string.Empty, 0);

        string portableUrl = "", portableName = "";
        long portableSize = 0;

        string msiUrl = "", msiName = "";
        long msiSize = 0;

        string exeUrl = "", exeName = "";
        long exeSize = 0;

        foreach (var asset in assetsArray.EnumerateArray())
        {
            var name = SafeGetString(asset, "name");
            var url = SafeGetString(asset, "browser_download_url");
            var size = asset.TryGetProperty("size", out var sz) && sz.ValueKind == JsonValueKind.Number && sz.TryGetInt64(out var s)
                ? s
                : 0L;

            if (string.IsNullOrWhiteSpace(name) || !IsAllowedDownloadUrl(url))
                continue;

            if (name.StartsWith("WinCoreStudio", StringComparison.OrdinalIgnoreCase) &&
                name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                !name.Contains("setup", StringComparison.OrdinalIgnoreCase) &&
                !name.Contains("installer", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrEmpty(portableUrl))
                {
                    portableUrl = url;
                    portableName = name;
                    portableSize = size;
                }
            }
            else if (name.EndsWith(".msi", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrEmpty(msiUrl))
                {
                    msiUrl = url;
                    msiName = name;
                    msiSize = size;
                }
            }
            else if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrEmpty(exeUrl))
                {
                    exeUrl = url;
                    exeName = name;
                    exeSize = size;
                }
            }
        }

        if (!string.IsNullOrEmpty(portableUrl)) return (portableUrl, portableName, portableSize);
        if (!string.IsNullOrEmpty(msiUrl)) return (msiUrl, msiName, msiSize);
        if (!string.IsNullOrEmpty(exeUrl)) return (exeUrl, exeName, exeSize);
        return (string.Empty, string.Empty, 0);
    }

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(
        string? repoSlug = null,
        CancellationToken cancellationToken = default)
    {
        var current = GetCurrentVersion();
        var repo = string.IsNullOrWhiteSpace(repoSlug) ? DefaultRepo : repoSlug.Trim();
        if (!IsValidRepoSlug(repo))
        {
            return new UpdateCheckResult
            {
                Success = false,
                CurrentVersion = current,
                LatestVersion = current,
                ErrorMessage = LocalizationService.T("Geçersiz GitHub depo adı.", "Invalid GitHub repository slug.")
            };
        }

        var apiUrl = $"https://api.github.com/repos/{repo}/releases?per_page=10";

        try
        {
            using var resp = await Http.GetAsync(apiUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);

            if (!resp.IsSuccessStatusCode)
            {
                var errMsg = resp.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests
                    ? LocalizationService.T(
                        $"GitHub API hız sınırı aşıldı (HTTP {(int)resp.StatusCode}). Lütfen daha sonra tekrar deneyin.",
                        $"GitHub API rate limit exceeded (HTTP {(int)resp.StatusCode}). Please try again later.")
                    : $"HTTP {(int)resp.StatusCode}";

                return new UpdateCheckResult
                {
                    Success = false,
                    CurrentVersion = current,
                    LatestVersion = current,
                    ErrorMessage = errMsg
                };
            }

            if (resp.Content.Headers.ContentLength is > MaxResponseBytes)
            {
                return new UpdateCheckResult
                {
                    Success = false,
                    CurrentVersion = current,
                    LatestVersion = current,
                    ErrorMessage = LocalizationService.T("Güncelleme yanıtı boyut sınırını aştı.", "Update response exceeded size limit.")
                };
            }

            var json = await ReadBoundedStringAsync(resp.Content, MaxResponseBytes, cancellationToken)
                .ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);

            JsonElement? release = null;
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in doc.RootElement.EnumerateArray())
                {
                    var isDraft = item.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True;
                    var isPre = item.TryGetProperty("prerelease", out var p) && p.ValueKind == JsonValueKind.True;
                    if (!isDraft && !isPre)
                    {
                        release = item;
                        break;
                    }
                }
            }
            else if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                release = doc.RootElement;
            }

            if (release is null)
            {
                return new UpdateCheckResult
                {
                    Success = true,
                    CurrentVersion = current,
                    LatestVersion = current,
                    IsUpdateAvailable = false,
                    ReleaseUrl = $"https://github.com/{repo}/releases"
                };
            }

            var root = release.Value;
            var tag = SafeGetString(root, "tag_name");
            if (string.IsNullOrWhiteSpace(tag)) tag = current;

            var fallbackUrl = $"https://github.com/{repo}/releases/latest";
            var rawUrl = SafeGetString(root, "html_url");
            var url = IsAllowedGitHubPageUrl(rawUrl) ? rawUrl : fallbackUrl;

            var body = SafeGetString(root, "body");
            if (body.Length > 450)
                body = body[..450] + "...";

            var (assetUrl, assetName, assetSize) = root.TryGetProperty("assets", out var assets)
                ? SelectWindowsAsset(assets)
                : (string.Empty, string.Empty, 0L);

            var cleanTag = StripPrefix(tag);
            return new UpdateCheckResult
            {
                Success = true,
                CurrentVersion = current,
                LatestVersion = cleanTag,
                IsUpdateAvailable = IsNewerVersion(cleanTag, current),
                ReleaseUrl = url,
                ReleaseNotes = body,
                AssetUrl = assetUrl,
                AssetName = assetName,
                AssetSize = assetSize
            };
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult
            {
                Success = false,
                CurrentVersion = current,
                LatestVersion = current,
                ErrorMessage = ex.Message
            };
        }
    }

    internal static bool IsAllowedDownloadUrl(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttps) return false;
        return uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) ||
               uri.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsAllowedGitHubPageUrl(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        return uri.Scheme == Uri.UriSchemeHttps &&
               uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase);
    }

    private static string SafeGetString(JsonElement el, string propName)
    {
        if (el.ValueKind != JsonValueKind.Object) return string.Empty;
        if (!el.TryGetProperty(propName, out var prop)) return string.Empty;
        return prop.ValueKind == JsonValueKind.String ? prop.GetString() ?? string.Empty : string.Empty;
    }

    private static async Task<string> ReadBoundedStringAsync(HttpContent content, int maxBytes, CancellationToken ct)
    {
        await using var stream = await content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var ms = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            if (ms.Length + read > maxBytes)
                throw new InvalidDataException("Update response exceeded size limit.");
            ms.Write(buffer, 0, read);
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    private static string StripPrefix(string v)
    {
        var s = v.Trim().TrimStart('v', 'V');
        var dash = s.IndexOf('-');
        if (dash > 0) s = s[..dash];
        return s;
    }

    [GeneratedRegex(@"^[a-zA-Z0-9._-]+/[a-zA-Z0-9._-]+$")]
    private static partial Regex RepoSlugRegex();
}
