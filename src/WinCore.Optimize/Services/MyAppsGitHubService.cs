using System.Net.Http;
using System.Text.RegularExpressions;
using WinCore.Optimize.Models;
using WinCore.Shared;

namespace WinCore.Optimize.Services;

public sealed partial class MyAppsGitHubService
{
    private const string Owner = "edizdar";
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) WinCoreStudio/1.0");
        return c;
    }

    public async Task<List<MyAppRepoItem>> FetchCatalogAsync(CancellationToken ct = default)
    {
        var results = new List<MyAppRepoItem>();
        var html = await Http.GetStringAsync($"https://github.com/{Owner}?tab=repositories", ct).ConfigureAwait(false);
        var repoNames = RepoLinkRegex().Matches(html)
            .Select(m => m.Groups[1].Value.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(24)
            .ToList();

        using var gate = new SemaphoreSlim(6);
        var tasks = repoNames.Select(async repo =>
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                var relUrl = $"https://github.com/{Owner}/{repo}/releases/latest";
                using var resp = await Http.GetAsync(relUrl, ct).ConfigureAwait(false);
                var finalUrl = resp.RequestMessage?.RequestUri?.ToString() ?? relUrl;
                var tag = "";
                var tagMatch = TagFromUrlRegex().Match(finalUrl);
                if (tagMatch.Success) tag = tagMatch.Groups[1].Value;

                string assetName = "";
                string assetUrl = "";
                string platform = "Other";

                if (!string.IsNullOrEmpty(tag))
                {
                    try
                    {
                        var assetsHtml = await Http.GetStringAsync(
                            $"https://github.com/{Owner}/{repo}/releases/expanded_assets/{tag}", ct).ConfigureAwait(false);
                        var assets = AssetLinkRegex().Matches(assetsHtml)
                            .Select(m => (Url: "https://github.com" + m.Groups[1].Value, Name: Path.GetFileName(m.Groups[1].Value)))
                            .Where(a => !a.Name.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase))
                            .ToList();

                        if (assets.Any(a => a.Name.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)))
                            platform = "Android";
                        else if (assets.Any(a => a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                                                 a.Name.EndsWith(".msi", StringComparison.OrdinalIgnoreCase) ||
                                                 a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)))
                            platform = "Windows";

                        var best = assets
                            .OrderByDescending(a => a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? 3 :
                                                    a.Name.EndsWith(".msi", StringComparison.OrdinalIgnoreCase) ? 3 :
                                                    a.Name.EndsWith(".apk", StringComparison.OrdinalIgnoreCase) ? 2 :
                                                    a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
                            .FirstOrDefault();

                        if (!string.IsNullOrEmpty(best.Url))
                        {
                            assetName = best.Name;
                            assetUrl = best.Url;
                        }
                    }
                    catch { }
                }

                return new MyAppRepoItem
                {
                    Name = repo,
                    Description = string.IsNullOrEmpty(tag)
                        ? LocalizationService.T("Açık kaynaklı GitHub deposu", "Open-source GitHub repository")
                        : LocalizationService.Format("Son sürüm: {0}", "Latest release: {0}", tag),
                    RepoUrl = $"https://github.com/{Owner}/{repo}",
                    LatestTag = tag,
                    Platform = platform,
                    PreferredAssetName = assetName,
                    PreferredAssetUrl = assetUrl
                };
            }
            catch
            {
                return null;
            }
            finally
            {
                gate.Release();
            }
        });

        var fetched = await Task.WhenAll(tasks).ConfigureAwait(false);
        return fetched.Where(x => x is not null).Cast<MyAppRepoItem>()
            .OrderByDescending(x => x.HasDownload)
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<string> DownloadAssetAsync(
        MyAppRepoItem item, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        var downloads = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads", "ErolDizdar", item.Name);
        Directory.CreateDirectory(downloads);
        var dest = Path.Combine(downloads, item.PreferredAssetName);

        using var resp = await Http.GetAsync(item.PreferredAssetUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        var total = resp.Content.Headers.ContentLength ?? -1;
        await using var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using var dst = File.Create(dest);

        var buf = new byte[65536];
        long readTotal = 0;
        int read;
        while ((read = await src.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
        {
            await dst.WriteAsync(buf.AsMemory(0, read), ct).ConfigureAwait(false);
            readTotal += read;
            if (total > 0) progress?.Report(100.0 * readTotal / total);
        }
        progress?.Report(100.0);
        return dest;
    }

    [GeneratedRegex(@"href=""/edizdar/([A-Za-z0-9._-]+)""[^>]*itemprop=""name codeRepository""")]
    private static partial Regex RepoLinkRegex();

    [GeneratedRegex(@"/releases/tag/([^/?#]+)")]
    private static partial Regex TagFromUrlRegex();

    [GeneratedRegex(@"href=""(/edizdar/[^""]+/releases/download/[^""]+)""")]
    private static partial Regex AssetLinkRegex();
}
