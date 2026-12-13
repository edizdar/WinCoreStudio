using WinCore.Optimize.Models;
using WinCore.Shared;

namespace WinCore.Optimize.Services;

public enum PackageAction { Install, Upgrade, Uninstall }

public sealed class AppInstallerService
{
    private static readonly HashSet<int> WingetSuccessCodes = [0, 3010, 1641, -1978334967, -1978334965];
    private static readonly HashSet<int> WingetSkipCodes = [-1978335135, -1978335189, -1978335107];

    public async Task<HashSet<string>> DetectInstalledIdsAsync(
        IEnumerable<CatalogApp> catalog, bool useChoco = false, CancellationToken ct = default)
    {
        var installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var res = useChoco
            ? await ProcessRunner.RunAsync("choco.exe", "list --limit-output", 25_000, null, null, ct).ConfigureAwait(false)
            : await ProcessRunner.RunAsync("winget.exe", "list --accept-source-agreements --disable-interactivity", 30_000, null, null, ct).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(res.StandardOutput))
            return installed;

        var output = res.StandardOutput;
        foreach (var app in catalog)
        {
            var rawId = useChoco && !string.IsNullOrWhiteSpace(app.ChocoId) && !app.ChocoId.Equals("na", StringComparison.OrdinalIgnoreCase)
                ? app.ChocoId
                : app.WingetId;

            if (string.IsNullOrWhiteSpace(rawId)) continue;
            var primaryId = rawId.Split(';').Last().Replace("msstore:", "", StringComparison.OrdinalIgnoreCase).Trim();
            if (primaryId.Length >= 3 && output.Contains(primaryId, StringComparison.OrdinalIgnoreCase))
            {
                installed.Add(app.Id);
                app.IsInstalled = true;
            }
            else
            {
                app.IsInstalled = false;
            }
        }
        return installed;
    }

    public async Task<(int Succeeded, int Skipped, int Failed)> ExecuteBatchAsync(
        IReadOnlyList<CatalogApp> apps,
        PackageAction action,
        bool useChoco = false,
        IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        int ok = 0, skipped = 0, failed = 0;

        foreach (var app in apps)
        {
            ct.ThrowIfCancellationRequested();
            bool actualChoco = useChoco && !string.IsNullOrWhiteSpace(app.ChocoId) && !app.ChocoId.Equals("na", StringComparison.OrdinalIgnoreCase);
            var rawIds = (actualChoco ? app.ChocoId : app.WingetId)
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            if (rawIds.Length == 0) { skipped++; continue; }
            var targets = action == PackageAction.Uninstall ? [rawIds.Last()] : rawIds;

            bool appOk = true;
            bool appSkipped = false;
            foreach (var rawId in targets)
            {
                var verb = action.ToString().ToLowerInvariant();
                progress?.Report($"[{action}] {app.Content} ({rawId})...");
                StudioLogService.Command("Apps", $"{(actualChoco ? "choco" : "winget")} {verb} {rawId}");

                ProcessExecutionResult res;
                if (actualChoco)
                {
                    var chocoVerb = action switch
                    {
                        PackageAction.Install => "install",
                        PackageAction.Upgrade => "upgrade",
                        _ => "uninstall"
                    };
                    res = await ProcessRunner.RunAsync("choco.exe", $"{chocoVerb} {rawId} -y --no-progress", 300_000, null, progress, ct).ConfigureAwait(false);
                    if (!res.Success) appOk = false;
                }
                else
                {
                    bool isStore = rawId.StartsWith("msstore:", StringComparison.OrdinalIgnoreCase);
                    var cleanId = isStore ? rawId[8..] : rawId;
                    var sourceArg = isStore ? " --source msstore" : "";
                    var agreements = action == PackageAction.Uninstall
                        ? "--disable-interactivity --silent"
                        : "--disable-interactivity --silent --accept-source-agreements --accept-package-agreements";

                    res = await ProcessRunner.RunAsync(
                        "winget.exe",
                        $"{verb} --id \"{cleanId}\" --exact{sourceArg} {agreements}",
                        300_000, null, progress, ct).ConfigureAwait(false);

                    if (WingetSkipCodes.Contains(res.ExitCode)) appSkipped = true;
                    else if (!WingetSuccessCodes.Contains(res.ExitCode)) appOk = false;
                }
            }

            if (appSkipped && appOk) skipped++;
            else if (appOk)
            {
                ok++;
                if (action == PackageAction.Install) app.IsInstalled = true;
                else if (action == PackageAction.Uninstall) app.IsInstalled = false;
            }
            else failed++;
        }

        return (ok, skipped, failed);
    }
}
