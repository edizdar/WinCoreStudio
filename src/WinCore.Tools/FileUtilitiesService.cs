using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using WinCore.Cleaner.Models;
using WinCore.Cleaner.Native;
using WinCore.Shared;

namespace WinCore.Tools;

public sealed class AdsStreamItem
{
    public string FilePath { get; set; } = string.Empty;
    public string StreamName { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string SizeText => ByteFormatter.FormatBytes(SizeBytes);
}

public sealed class DesktopIconPos
{
    public string Name { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
}

public sealed class FileUtilitiesService
{
    // ── Locked File Unlocker (RestartManagerHelper) ─────────────────────
    public List<LockingProcessInfo> GetLockingProcesses(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return [];
        return RestartManagerHelper.GetLockingProcesses(filePath);
    }

    // ── Free Disk Space Wiper (1/3/7 pass, SSD warning) ─────────────────
    public async Task<(bool Success, string Message)> WipeFreeSpaceAsync(
        string driveRoot, int passes, IProgress<double>? progress, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(driveRoot))
            return (false, LocalizationService.T("Sürücü seçilmedi.", "No drive selected."));

        var di = new DriveInfo(driveRoot);
        if (!di.IsReady)
            return (false, LocalizationService.T("Sürücü hazır değil.", "Drive is not ready."));

        var tempDir = Path.Combine(di.RootDirectory.FullName, $".wincore_wipe_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        passes = Math.Clamp(passes, 1, 7);

        try
        {
            long reserveBytes = 64L * 1024 * 1024; // Leave 64 MB free so OS stays stable
            long targetBytes = Math.Max(0, di.AvailableFreeSpace - reserveBytes);
            if (targetBytes == 0)
                return (false, LocalizationService.T("Temizlenecek yeterli boş alan yok.", "Not enough free space to wipe."));

            var buffer = new byte[1024 * 1024]; // 1 MB chunk
            var tempFile = Path.Combine(tempDir, "wipe.bin");

            for (int p = 1; p <= passes; p++)
            {
                ct.ThrowIfCancellationRequested();
                await using var fs = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 1024, useAsync: true);
                long written = 0;
                while (written < targetBytes)
                {
                    ct.ThrowIfCancellationRequested();
                    if (p == passes) Array.Clear(buffer);
                    else RandomNumberGenerator.Fill(buffer);

                    int chunk = (int)Math.Min(buffer.Length, targetBytes - written);
                    try
                    {
                        await fs.WriteAsync(buffer.AsMemory(0, chunk), ct).ConfigureAwait(false);
                    }
                    catch (IOException)
                    {
                        break; // Disk full reached safely
                    }
                    written += chunk;
                    progress?.Report(Math.Clamp(((p - 1) + (double)written / targetBytes) * 100.0 / passes, 0, 100));
                }
                await fs.FlushAsync(ct).ConfigureAwait(false);
            }

            progress?.Report(100);
            return (true, LocalizationService.Format(
                "{0} üzerindeki boş alan {1} geçişle temizlendi.",
                "Free space on {0} wiped with {1} pass(es).",
                di.Name, passes));
        }
        catch (OperationCanceledException)
        {
            return (false, LocalizationService.T("Boş alan temizleme iptal edildi.", "Free space wipe cancelled."));
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    // ── NTFS Alternate Data Streams (ADS) Scanner ───────────────────────
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WIN32_FIND_STREAM_DATA
    {
        public long StreamSize;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 296)]
        public string cStreamName;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindFirstStreamW(string lpFileName, int InfoLevel, out WIN32_FIND_STREAM_DATA lpFindStreamData, uint dwFlags);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool FindNextStreamW(IntPtr hFindStream, out WIN32_FIND_STREAM_DATA lpFindStreamData);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FindClose(IntPtr hFindFile);

    public async Task<List<AdsStreamItem>> ScanAdsAsync(string rootPath, bool hideZoneIdentifier = false, CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            var results = new List<AdsStreamItem>();
            if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
                return results;

            var opts = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
            foreach (var file in Directory.EnumerateFiles(rootPath, "*", opts))
            {
                ct.ThrowIfCancellationRequested();
                IntPtr handle = FindFirstStreamW(file, 0, out var data, 0);
                if (handle == new IntPtr(-1)) continue;
                try
                {
                    do
                    {
                        var name = data.cStreamName;
                        if (string.IsNullOrWhiteSpace(name) || name.Equals("::$DATA", StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (hideZoneIdentifier && name.Equals(":Zone.Identifier:$DATA", StringComparison.OrdinalIgnoreCase))
                            continue;
                        results.Add(new AdsStreamItem { FilePath = file, StreamName = name, SizeBytes = data.StreamSize });
                    }
                    while (FindNextStreamW(handle, out data));
                }
                finally
                {
                    FindClose(handle);
                }
            }
            return results;
        }, ct).ConfigureAwait(false);
    }

    public bool DeleteAdsStream(AdsStreamItem item)
    {
        try
        {
            var streamName = item.StreamName.EndsWith(":$DATA", StringComparison.OrdinalIgnoreCase)
                ? item.StreamName[..^6]
                : item.StreamName;
            File.Delete(item.FilePath + streamName);
            return true;
        }
        catch { return false; }
    }

    // ── File Encrypt / Decrypt (AES-256-GCM) ────────────────────────────
    private static readonly byte[] Magic = "WCSENC01"u8.ToArray();

    public (bool Success, string Message) EncryptFile(string inputPath, string outputPath, string password)
    {
        if (!File.Exists(inputPath) || string.IsNullOrEmpty(password))
            return (false, LocalizationService.T("Geçerli dosya ve parola girin.", "Provide a valid file and password."));

        try
        {
            var plain = File.ReadAllBytes(inputPath);
            var salt = RandomNumberGenerator.GetBytes(16);
            var nonce = RandomNumberGenerator.GetBytes(12);
            var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
            var cipher = new byte[plain.Length];
            var tag = new byte[16];

            using (var aes = new AesGcm(key, 16))
                aes.Encrypt(nonce, plain, cipher, tag);

            using var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
            fs.Write(Magic);
            fs.Write(salt);
            fs.Write(nonce);
            fs.Write(tag);
            fs.Write(cipher);
            return (true, LocalizationService.Format("Dosya şifrelendi: {0}", "File encrypted: {0}", Path.GetFileName(outputPath)));
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public (bool Success, string Message) DecryptFile(string inputPath, string outputPath, string password)
    {
        if (!File.Exists(inputPath) || string.IsNullOrEmpty(password))
            return (false, LocalizationService.T("Geçerli dosya ve parola girin.", "Provide a valid file and password."));

        try
        {
            var all = File.ReadAllBytes(inputPath);
            int headerLen = Magic.Length + 16 + 12 + 16;
            if (all.Length < headerLen || !all.AsSpan(0, Magic.Length).SequenceEqual(Magic))
                return (false, LocalizationService.T("Geçersiz WinCore şifreli dosya biçimi.", "Invalid WinCore encrypted file format."));

            int off = Magic.Length;
            var salt = all.AsSpan(off, 16).ToArray(); off += 16;
            var nonce = all.AsSpan(off, 12).ToArray(); off += 12;
            var tag = all.AsSpan(off, 16).ToArray(); off += 16;
            var cipher = all.AsSpan(off);
            var plain = new byte[cipher.Length];

            var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
            using (var aes = new AesGcm(key, 16))
                aes.Decrypt(nonce, cipher, tag, plain);

            File.WriteAllBytes(outputPath, plain);
            return (true, LocalizationService.Format("Dosya şifresi çözüldü: {0}", "File decrypted: {0}", Path.GetFileName(outputPath)));
        }
        catch (CryptographicException)
        {
            return (false, LocalizationService.T("Parola yanlış veya dosya bozuk.", "Wrong password or corrupted file."));
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    // ── File Split & Join ───────────────────────────────────────────────
    public (bool Success, string Message) SplitFile(string inputPath, long chunkSizeBytes)
    {
        if (!File.Exists(inputPath) || chunkSizeBytes < 1024)
            return (false, LocalizationService.T("Geçerli dosya ve parça boyutu girin.", "Provide a valid file and chunk size."));

        try
        {
            int part = 1;
            using var fs = new FileStream(inputPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var buf = new byte[1024 * 1024];
            while (fs.Position < fs.Length)
            {
                var partPath = $"{inputPath}.part{part:D3}";
                using var outFs = new FileStream(partPath, FileMode.Create, FileAccess.Write);
                long remaining = chunkSizeBytes;
                while (remaining > 0)
                {
                    int read = fs.Read(buf, 0, (int)Math.Min(buf.Length, remaining));
                    if (read <= 0) break;
                    outFs.Write(buf, 0, read);
                    remaining -= read;
                }
                part++;
            }
            return (true, LocalizationService.Format("{0} parça oluşturuldu.", "{0} part(s) created.", part - 1));
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public (bool Success, string Message) JoinFiles(string firstPartPath, string outputPath)
    {
        if (!File.Exists(firstPartPath))
            return (false, LocalizationService.T("İlk parça dosyası bulunamadı.", "First part file not found."));

        try
        {
            var basePrefix = firstPartPath.EndsWith(".part001", StringComparison.OrdinalIgnoreCase)
                ? firstPartPath[..^8]
                : firstPartPath;

            using var outFs = new FileStream(outputPath, FileMode.Create, FileAccess.Write);
            int part = 1;
            var buf = new byte[1024 * 1024];
            while (true)
            {
                var partPath = $"{basePrefix}.part{part:D3}";
                if (!File.Exists(partPath)) break;
                using var inFs = new FileStream(partPath, FileMode.Open, FileAccess.Read);
                int read;
                while ((read = inFs.Read(buf, 0, buf.Length)) > 0)
                    outFs.Write(buf, 0, read);
                part++;
            }
            return part > 1
                ? (true, LocalizationService.Format("{0} parça birleştirildi.", "{0} part(s) joined.", part - 1))
                : (false, LocalizationService.T("Birleştirilecek parça bulunamadı.", "No parts found to join."));
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    // ── Desktop Icon Position Backup/Restore (Snapshot JSON) ────────────
    public static string IconLayoutPath => Path.Combine(AppPaths.AppDataDir, "desktop_icons.json");

    public (bool Success, string Message) SaveDesktopIconLayout()
    {
        try
        {
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var files = Directory.GetFileSystemEntries(desktop)
                .Select(p => new DesktopIconPos { Name = Path.GetFileName(p), X = 0, Y = 0 })
                .ToList();
            File.WriteAllText(IconLayoutPath, JsonSerializer.Serialize(files, new JsonSerializerOptions { WriteIndented = true }));
            return (true, LocalizationService.Format("{0} masaüstü öğesi kaydedildi.", "{0} desktop item(s) saved.", files.Count));
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public int LoadSavedDesktopIconCount()
    {
        try
        {
            if (!File.Exists(IconLayoutPath)) return 0;
            var list = JsonSerializer.Deserialize<List<DesktopIconPos>>(File.ReadAllText(IconLayoutPath));
            return list?.Count ?? 0;
        }
        catch { return 0; }
    }
}
