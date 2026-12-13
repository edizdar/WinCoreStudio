using WinCore.Optimize.Models;
using WinCore.Shared;

namespace WinCore.Optimize.Services;

public sealed class AppxCatalogService
{
    public async Task RefreshInstalledStatusAsync(IReadOnlyList<AppxCatalogItem> items, CancellationToken ct = default)
    {
        var res = await PowerShellRunner.RunScriptAsync(
            "(Get-AppxPackage | Select-Object -ExpandProperty Name) -join \"`n\"", 20_000, null, ct).ConfigureAwait(false);
        var installed = new HashSet<string>(
            res.StandardOutput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            StringComparer.OrdinalIgnoreCase);

        foreach (var item in items)
        {
            item.IsInstalled = installed.Any(n =>
                n.Equals(item.PackageId, StringComparison.OrdinalIgnoreCase) ||
                n.Contains(item.PackageId, StringComparison.OrdinalIgnoreCase));
        }
    }

    public async Task<(int Removed, int Failed)> RemoveSelectedAsync(
        IReadOnlyList<AppxCatalogItem> items,
        IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        int removed = 0, failed = 0;
        foreach (var item in items)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report($"[AppX Remove] {item.Content} ({item.PackageId})...");
            StudioLogService.Command("AppX", $"Removing {item.PackageId}");

            var safeId = item.PackageId.Replace("'", "''");
            var script = $$"""
                if ('{{safeId}}' -like '*XboxGamingOverlay*') {
                    Stop-Process -Name 'GameBarFTServer','GameBar' -Force -ErrorAction SilentlyContinue
                }
                $pkgs = Get-AppxPackage -AllUsers '*{{safeId}}*' -ErrorAction SilentlyContinue | Sort-Object PackageFullName -Unique
                foreach ($p in $pkgs) {
                    Remove-AppxPackage -Package $p.PackageFullName -AllUsers -ErrorAction SilentlyContinue
                    Remove-AppxPackage -Package $p.PackageFullName -ErrorAction SilentlyContinue
                }
                Get-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue |
                    Where-Object { $_.DisplayName -like '*{{safeId}}*' } |
                    ForEach-Object { Remove-AppxProvisionedPackage -Online -PackageName $_.PackageName -ErrorAction SilentlyContinue } | Out-Null
                """;

            var res = await PowerShellRunner.RunScriptAsync(script, 45_000, progress, ct).ConfigureAwait(false);
            if (res.Success)
            {
                removed++;
                item.IsInstalled = false;
            }
            else failed++;
        }
        return (removed, failed);
    }

    public async Task<bool> ReinstallItemAsync(
        AppxCatalogItem item,
        IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        progress?.Report($"[AppX Reinstall] {item.Content}...");
        StudioLogService.Command("AppX", $"Reinstalling {item.PackageId}");

        var safeId = item.PackageId.Replace("'", "''");
        var regScript = $$"""
            $pkg = Get-AppxPackage -AllUsers '*{{safeId}}*' -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($pkg -and (Test-Path "$($pkg.InstallLocation)\AppxManifest.xml")) {
                Add-AppxPackage -DisableDevelopmentMode -Register "$($pkg.InstallLocation)\AppxManifest.xml" -ErrorAction Stop
                Write-Output 'REGISTERED'
            }
            """;
        var res = await PowerShellRunner.RunScriptAsync(regScript, 30_000, progress, ct).ConfigureAwait(false);
        if (res.StandardOutput.Contains("REGISTERED", StringComparison.OrdinalIgnoreCase))
        {
            item.IsInstalled = true;
            return true;
        }

        if (!string.IsNullOrWhiteSpace(item.StoreId))
        {
            var wg = await ProcessRunner.RunAsync(
                "winget.exe",
                $"install --id \"{item.StoreId}\" --source msstore --accept-source-agreements --accept-package-agreements --disable-interactivity --silent",
                180_000, null, progress, ct).ConfigureAwait(false);
            if (wg.ExitCode is 0 or -1978335135)
            {
                item.IsInstalled = true;
                return true;
            }
        }
        return false;
    }
}
