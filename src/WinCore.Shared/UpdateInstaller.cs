using System.Diagnostics;
using System.Net.Http;
using System.Text;

namespace WinCore.Shared;

public static class UpdateInstaller
{
    private const long MaxDownloadBytes = 500L * 1024 * 1024;
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"WinCoreStudio/{UpdateCheckService.GetCurrentVersion()}");
        return client;
    }

    public static async Task<(bool Success, string Message)> DownloadAndApplyAsync(
        UpdateCheckResult info,
        IProgress<double>? progress,
        CancellationToken ct)
    {
        if (info is null || !info.Success || !info.IsUpdateAvailable)
            return (false, LocalizationService.T("Uygulanabilir bir güncelleme bilgisi yok.", "No applicable update available."));

        if (string.IsNullOrWhiteSpace(info.AssetUrl) || !UpdateCheckService.IsAllowedDownloadUrl(info.AssetUrl))
            return (false, LocalizationService.T("Geçersiz veya güvenilmeyen güncelleme indirme bağlantısı.", "Invalid or untrusted update download URL."));

        var rawName = string.IsNullOrWhiteSpace(info.AssetName) ? "WinCoreStudio_Update.exe" : Path.GetFileName(info.AssetName);
        foreach (var ch in Path.GetInvalidFileNameChars())
            rawName = rawName.Replace(ch, '_');

        var tempFile = Path.Combine(Path.GetTempPath(), $"wincore_upd_{Guid.NewGuid():N}_{rawName}");

        try
        {
            using var resp = await Http.GetAsync(info.AssetUrl, HttpCompletionOption.ResponseHeadersRead, ct)
                .ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                return (false, LocalizationService.Format(
                    "Güncelleme indirilemedi (HTTP {0}).",
                    "Failed to download update (HTTP {0}).",
                    (int)resp.StatusCode));
            }

            var totalBytes = resp.Content.Headers.ContentLength ?? info.AssetSize;
            if (totalBytes > MaxDownloadBytes)
            {
                return (false, LocalizationService.T(
                    "Güncelleme dosyası izin verilen boyut sınırını aşıyor.",
                    "Update file exceeds the maximum allowed size."));
            }

            await using (var remote = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
            await using (var local = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                var buffer = new byte[64 * 1024];
                long received = 0;
                int read;
                while ((read = await remote.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    received += read;
                    if (received > MaxDownloadBytes)
                    {
                        throw new InvalidDataException(LocalizationService.T(
                            "Güncelleme dosyası izin verilen boyut sınırını aşıyor.",
                            "Update file exceeds the maximum allowed size."));
                    }

                    await local.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    if (totalBytes > 0)
                        progress?.Report(Math.Clamp(received * 100.0 / totalBytes, 0, 100));
                }
            }

            progress?.Report(100);

            var ext = Path.GetExtension(tempFile).ToLowerInvariant();
            if (ext == ".msi")
            {
                var psi = new ProcessStartInfo("msiexec.exe", $"/i \"{tempFile}\"")
                {
                    UseShellExecute = true
                };
                using var proc = Process.Start(psi);
                return (true, LocalizationService.T(
                    "MSI kurulum sihirbazı başlatıldı. Uygulamayı kapatıp kurulumu tamamlayın.",
                    "MSI installer launched. Close the app and finish setup."));
            }

            var isInstallerExe = rawName.Contains("setup", StringComparison.OrdinalIgnoreCase) ||
                                 rawName.Contains("installer", StringComparison.OrdinalIgnoreCase);
            if (isInstallerExe)
            {
                var psi = new ProcessStartInfo(tempFile) { UseShellExecute = true };
                using var proc = Process.Start(psi);
                return (true, LocalizationService.T(
                    "Kurulum dosyası başlatıldı. Uygulamayı kapatıp kurulumu tamamlayın.",
                    "Installer launched. Close the app and finish setup."));
            }

            // Portable EXE replacement via helper .bat (leaves data\ folder untouched)
            var currentExe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(currentExe) || !File.Exists(currentExe))
            {
                return (false, LocalizationService.T(
                    "Mevcut çalıştırılabilir dosya yolu belirlenemedi.",
                    "Could not determine current executable path."));
            }

            var batPath = Path.Combine(Path.GetTempPath(), $"wincore_apply_{Guid.NewGuid():N}.bat");
            var pid = Environment.ProcessId;
            var batContent = new StringBuilder();
            batContent.AppendLine("@echo off");
            batContent.AppendLine("setlocal");
            batContent.AppendLine($":waitloop");
            batContent.AppendLine($"tasklist /FI \"PID eq {pid}\" 2>NUL | find /I \"{pid}\" >NUL");
            batContent.AppendLine("if %ERRORLEVEL%==0 (");
            batContent.AppendLine("  ping -n 2 127.0.0.1 >NUL");
            batContent.AppendLine("  goto waitloop");
            batContent.AppendLine(")");
            batContent.AppendLine($"copy /Y \"{tempFile}\" \"{currentExe}\" >NUL");
            batContent.AppendLine($"if %ERRORLEVEL%==0 (");
            batContent.AppendLine($"  start \"\" \"{currentExe}\"");
            batContent.AppendLine($"  del /F /Q \"{tempFile}\" >NUL 2>&1");
            batContent.AppendLine(")");
            batContent.AppendLine("del /F /Q \"%~f0\" >NUL 2>&1");

            await File.WriteAllTextAsync(batPath, batContent.ToString(), new UTF8Encoding(false), CancellationToken.None)
                .ConfigureAwait(false);

            var batPsi = new ProcessStartInfo("cmd.exe", $"/c \"\"{batPath}\"\"")
            {
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            using var batProc = Process.Start(batPsi);

            return (true, LocalizationService.T(
                "Güncelleme indirildi. Uygulama kapandıktan sonra otomatik olarak değiştirilip yeniden başlatılacak (data klasörü korunur).",
                "Update downloaded. The executable will be replaced and restarted automatically after closing (data folder is preserved)."));
        }
        catch (OperationCanceledException)
        {
            TryDelete(tempFile);
            return (false, LocalizationService.T("Güncelleme iptal edildi.", "Update cancelled."));
        }
        catch (Exception ex)
        {
            TryDelete(tempFile);
            StudioLogService.Warn("UpdateInstaller", $"Update download/apply failed: {ex.Message}");
            return (false, ex.Message);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // Ignore temp cleanup failure
        }
    }
}
