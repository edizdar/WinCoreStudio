using System.Net.Http;
using System.Reflection;
using System.Text.Json;

namespace WinCore.Shared;

public sealed class UpdateCheckResult
{
    public bool Success { get; init; }
    public bool IsUpdateAvailable { get; init; }
    public string CurrentVersion { get; init; } = "1.0.0";
    public string LatestVersion { get; init; } = "1.0.0";
    public string ReleaseUrl { get; init; } = "https://github.com/edizdar/WinCoreStudio/releases/latest";
    public string ReleaseNotes { get; init; } = string.Empty;
    public string ErrorMessage { get; init; } = string.Empty;
}

public sealed class UpdateCheckService
{
    private const string DefaultRepo = "edizdar/WinCoreStudio";
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"WinCoreStudio/{GetCurrentVersion()}");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public static string GetCurrentVersion()
    {
        var ver = Assembly.GetEntryAssembly()?.GetName().Version
                  ?? Assembly.GetExecutingAssembly().GetName().Version;
        return ver is null ? "1.0.0" : $"{ver.Major}.{ver.Minor}.{Math.Max(0, ver.Build)}";
    }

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

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(
        string? repoSlug = null,
        CancellationToken cancellationToken = default)
    {
        var current = GetCurrentVersion();
        var repo = string.IsNullOrWhiteSpace(repoSlug) ? DefaultRepo : repoSlug;
        var apiUrl = $"https://api.github.com/repos/{repo}/releases/latest";

        try
        {
            using var resp = await Http.GetAsync(apiUrl, cancellationToken).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                return new UpdateCheckResult
                {
                    Success = false,
                    CurrentVersion = current,
                    LatestVersion = current,
                    ErrorMessage = $"HTTP {(int)resp.StatusCode}"
                };
            }

            var json = await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() ?? current : current;
            var url = root.TryGetProperty("html_url", out var u)
                ? u.GetString() ?? $"https://github.com/{repo}/releases/latest"
                : $"https://github.com/{repo}/releases/latest";
            var body = root.TryGetProperty("body", out var b) ? b.GetString() ?? string.Empty : string.Empty;
            if (body.Length > 450)
                body = body[..450] + "...";

            var cleanTag = StripPrefix(tag);
            return new UpdateCheckResult
            {
                Success = true,
                CurrentVersion = current,
                LatestVersion = cleanTag,
                IsUpdateAvailable = IsNewerVersion(cleanTag, current),
                ReleaseUrl = url,
                ReleaseNotes = body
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

    private static string StripPrefix(string v)
    {
        var s = v.Trim().TrimStart('v', 'V');
        var dash = s.IndexOf('-');
        if (dash > 0) s = s[..dash];
        return s;
    }
}
