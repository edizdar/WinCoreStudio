using System.Diagnostics;
using System.Runtime.InteropServices;
using WinCore.Cleaner.Models;
using WinCore.Cleaner.Native;
using WinCore.Shared;

namespace WinCore.Cleaner.Tools;

public sealed class SystemDiskStatus
{
    public string DriveName { get; init; } = "C:\\";
    public long TotalBytes { get; init; }
    public long FreeBytes { get; init; }
    public long UsedBytes => Math.Max(0, TotalBytes - FreeBytes);
    public double UsedPercent => TotalBytes > 0 ? Math.Round(UsedBytes * 100.0 / TotalBytes, 1) : 0;
    public string FormattedFree => InstalledApp.FormatBytes(FreeBytes);
    public string FormattedTotal => InstalledApp.FormatBytes(TotalBytes);
    public string OsDescription { get; init; } = string.Empty;

    public string SummaryText => TotalBytes > 0
        ? LocalizationService.Format(
            "{0} — Boş: {1} / {2} (%{3:0} dolu)",
            "{0} — Free: {1} / {2} ({3:0}% used)",
            DriveName, FormattedFree, FormattedTotal, UsedPercent)
        : LocalizationService.Format(
            "{0} — Disk bilgisi alınamadı",
            "{0} — Disk info unavailable",
            DriveName);
}

public static class SystemHealthService
{
    public static SystemDiskStatus GetSystemDiskStatus()
    {
        string osDesc = RuntimeInformation.OSDescription;
        string root = "C:\\";
        try
        {
            string sysRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            if (!string.IsNullOrWhiteSpace(sysRoot))
                root = sysRoot;

            var drive = new DriveInfo(root);
            if (drive.IsReady)
            {
                return new SystemDiskStatus
                {
                    DriveName = drive.Name,
                    TotalBytes = drive.TotalSize,
                    FreeBytes = drive.AvailableFreeSpace,
                    OsDescription = osDesc
                };
            }
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("SystemHealth", $"Failed to query disk status for {root}: {ex.Message}");
        }

        return new SystemDiskStatus
        {
            DriveName = root,
            TotalBytes = 0,
            FreeBytes = 0,
            OsDescription = osDesc
        };
    }

    public static async Task<(bool Success, string Message)> CreateSystemRestorePointAsync(
        string description = "WinCore Studio Yedek Noktası",
        CancellationToken ct = default)
    {
        if (!NativeFileOps.IsRunningAsAdministrator())
        {
            return (false, LocalizationService.T(
                "Sistem Geri Yükleme Noktası oluşturmak için WinCore Studio'yu Yönetici olarak başlatın.",
                "Run WinCore Studio as Administrator to create a System Restore Point."));
        }

        string safeDesc = (description ?? LocalizationService.T("WinCore Studio Yedek Noktası", "WinCore Studio Restore Point"))
            .Replace('\'', ' ')
            .Replace('"', ' ')
            .Replace('$', ' ')
            .Replace('`', ' ')
            .Replace('\r', ' ')
            .Replace('\n', ' ')
            .Trim();
        if (string.IsNullOrEmpty(safeDesc))
            safeDesc = LocalizationService.T("WinCore Studio Yedek Noktası", "WinCore Studio Restore Point");

        try
        {
            var script = $"Checkpoint-Computer -Description '{safeDesc}' -RestorePointType 'MODIFY_SETTINGS'";
            var encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {encoded}",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var proc = Process.Start(psi);
            if (proc == null)
                return (false, LocalizationService.T("PowerShell başlatılamadı.", "Failed to start PowerShell."));

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(120));

            var stdoutTask = proc.StandardOutput.ReadToEndAsync(cts.Token);
            var stderrTask = proc.StandardError.ReadToEndAsync(cts.Token);
            try
            {
                await Task.WhenAll(stdoutTask, stderrTask, proc.WaitForExitAsync(cts.Token));
            }
            catch (OperationCanceledException)
            {
                try { proc.Kill(entireProcessTree: true); }
                catch (Exception kex) { StudioLogService.Warn("SystemHealth", $"Kill on timeout failed: {kex.Message}"); }
                if (ct.IsCancellationRequested) throw;
                return (false, LocalizationService.T(
                    "Sistem Geri Yükleme Noktası zaman aşımına uğradı.",
                    "System Restore Point creation timed out."));
            }

            string stdout = stdoutTask.Result;
            string stderr = stderrTask.Result;

            if (proc.ExitCode == 0)
            {
                return (true, LocalizationService.Format(
                    "Sistem Geri Yükleme Noktası başarıyla oluşturuldu: \"{0}\".",
                    "System Restore Point created successfully: \"{0}\".",
                    safeDesc));
            }

            string err = !string.IsNullOrWhiteSpace(stderr) ? stderr.Trim() : stdout.Trim();
            if (err.Contains("frequency", StringComparison.OrdinalIgnoreCase) || err.Contains("1440", StringComparison.OrdinalIgnoreCase))
                return (false, LocalizationService.T(
                    "Windows yakın zamanda zaten bir geri yükleme noktası oluşturdu (24 saat sınırı).",
                    "Windows already created a restore point recently (24-hour frequency limit)."));
            if (err.Contains("disabled", StringComparison.OrdinalIgnoreCase) || err.Contains("0x80042306", StringComparison.OrdinalIgnoreCase))
                return (false, LocalizationService.T(
                    "Sistem Koruması (Geri Yükleme) bu sürücüde kapalı olabilir. Windows Araçları > Sistem Koruması'ndan açabilirsiniz.",
                    "System Protection (Restore) may be disabled on this drive. Enable it via Windows Tools > System Protection."));

            return (false, string.IsNullOrWhiteSpace(err)
                ? LocalizationService.Format(
                    "Geri yükleme noktası oluşturulamadı (çıkış kodu: {0}).",
                    "Failed to create restore point (exit code: {0}).",
                    proc.ExitCode)
                : LocalizationService.Format(
                    "Geri yükleme noktası oluşturulamadı: {0}",
                    "Failed to create restore point: {0}",
                    err));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return (false, LocalizationService.Format(
                "Sistem Geri Yükleme Noktası oluşturulurken hata: {0}",
                "Error creating System Restore Point: {0}",
                ex.Message));
        }
    }
}
