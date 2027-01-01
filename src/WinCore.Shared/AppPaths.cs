using System.IO.Compression;
using System.Security.Cryptography;

namespace WinCore.Shared;

public static class AppPaths
{
    private const string EmbeddedDataResourceName = "WinCore.Shared.EmbeddedData.zip";
    private const string PortableFlagFileName = "portable.flag";
    private const string KeyEmbeddedFile = "FeatureDictionary.pfs";
    private const int EmbeddedHashHexLength = 16;

    private static readonly object _dataLock = new();
    private static string? _resolvedDataDir;

    public static string BaseDirectory => AppContext.BaseDirectory;

    public static string DataDir
    {
        get
        {
            if (!string.IsNullOrEmpty(_resolvedDataDir)) return _resolvedDataDir;
            lock (_dataLock)
            {
                _resolvedDataDir ??= ResolveDataDirectory();
                return _resolvedDataDir;
            }
        }
    }

    public static string RulesDir => Path.Combine(DataDir, "rules");
    public static string WinUtilDataDir => Path.Combine(DataDir, "winutil");
    public static string WinUtilLocalesDir => Path.Combine(WinUtilDataDir, "locales");
    public static string WinUtilIconsDir => Path.Combine(WinUtilDataDir, "icons");
    public static string FeatureDictionaryPath => Path.Combine(DataDir, KeyEmbeddedFile);
    public static string AutounattendPath => Path.Combine(WinUtilDataDir, "autounattend.xml");

    public static bool IsPortableMode(string? baseDir = null)
    {
        var dir = string.IsNullOrWhiteSpace(baseDir) ? AppContext.BaseDirectory : baseDir;
        if (string.IsNullOrWhiteSpace(dir)) return false;

        try
        {
            if (File.Exists(Path.Combine(dir, PortableFlagFileName)))
                return true;

            var portableData = Path.Combine(dir, "data");
            if (Directory.Exists(portableData) && !File.Exists(Path.Combine(portableData, KeyEmbeddedFile)))
                return IsDirectoryWritable(portableData);
        }
        catch
        {
            return false;
        }

        return false;
    }

    public static string ResolveAppDataDirectory(string? baseDir = null)
    {
        var dir = string.IsNullOrWhiteSpace(baseDir) ? AppContext.BaseDirectory : baseDir;
        if (!string.IsNullOrWhiteSpace(dir) && IsPortableMode(dir))
        {
            var portableDir = Path.Combine(dir, "data");
            Directory.CreateDirectory(portableDir);
            return portableDir;
        }

        var localDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WinCoreStudio");
        Directory.CreateDirectory(localDir);
        return localDir;
    }

    public static string AppDataDir => ResolveAppDataDirectory();

    public static string SettingsPath => Path.Combine(AppDataDir, "settings.json");

    public static string LogsDir
    {
        get
        {
            var dir = Path.Combine(AppDataDir, "logs");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static string QuarantineDir
    {
        get
        {
            var dir = Path.Combine(AppDataDir, "Quarantine");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static string TracesDir
    {
        get
        {
            var dir = Path.Combine(AppDataDir, "Traces");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static string ToolsCacheDir
    {
        get
        {
            var dir = Path.Combine(AppDataDir, "tools");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static string ResolveDataPath(string relativePath) => Path.Combine(DataDir, relativePath);

    private static bool IsDirectoryWritable(string dir)
    {
        try
        {
            var probe = Path.Combine(dir, $".write_test_{Guid.NewGuid():N}");
            using (File.Create(probe, 1, FileOptions.DeleteOnClose)) { }
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string ResolveDataDirectory()
    {
        var start = AppContext.BaseDirectory;
        if (!string.IsNullOrWhiteSpace(start))
        {
            var current = new DirectoryInfo(start);
            for (var i = 0; i < 7 && current != null; i++)
            {
                var probe = Path.Combine(current.FullName, "data");
                if (Directory.Exists(probe) && File.Exists(Path.Combine(probe, KeyEmbeddedFile)))
                {
                    return probe;
                }
                current = current.Parent;
            }
        }

        return ExtractEmbeddedData();
    }

    public static string ExtractEmbeddedData(string? targetRoot = null)
    {
        var asm = typeof(AppPaths).Assembly;
        using var stream = asm.GetManifestResourceStream(EmbeddedDataResourceName)
            ?? throw new FileNotFoundException($"Embedded resource not found: {EmbeddedDataResourceName}");

        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        var zipBytes = ms.ToArray();

        var hashBytes = SHA256.HashData(zipBytes);
        var hash = Convert.ToHexString(hashBytes)[..EmbeddedHashHexLength].ToLowerInvariant();

        var root = targetRoot ?? Path.Combine(AppDataDir, "data");
        Directory.CreateDirectory(root);

        var targetDir = Path.Combine(root, hash);
        var readyFlag = Path.Combine(targetDir, ".ready");
        if (IsExtractionValid(targetDir, readyFlag, hash))
            return targetDir;

        var mutexName = $@"Local\WinCoreStudio_Extract_{hash}";
        using var mutex = new Mutex(false, mutexName);
        var acquired = false;
        try
        {
            try
            {
                acquired = mutex.WaitOne(TimeSpan.FromSeconds(60));
            }
            catch (AbandonedMutexException)
            {
                acquired = true;
            }

            if (IsExtractionValid(targetDir, readyFlag, hash))
                return targetDir;

            var tempDir = Path.Combine(root, $".tmp_{hash}_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempDir);
            try
            {
                using (var zipStream = new MemoryStream(zipBytes, writable: false))
                using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Read))
                {
                    archive.ExtractToDirectory(tempDir, overwriteFiles: true);
                }

                if (Directory.Exists(targetDir))
                {
                    try
                    {
                        Directory.Delete(targetDir, recursive: true);
                    }
                    catch (Exception ex)
                    {
                        StudioLogService.Warn("AppPaths", $"Could not remove partial data dir '{targetDir}': {ex.Message}");
                    }
                }

                if (!Directory.Exists(targetDir))
                {
                    Directory.Move(tempDir, targetDir);
                }
                else
                {
                    using var zipStream = new MemoryStream(zipBytes, writable: false);
                    using var archive = new ZipArchive(zipStream, ZipArchiveMode.Read);
                    archive.ExtractToDirectory(targetDir, overwriteFiles: true);
                }

                File.WriteAllText(readyFlag, hash);
                return targetDir;
            }
            finally
            {
                if (Directory.Exists(tempDir))
                {
                    try { Directory.Delete(tempDir, recursive: true); } catch { /* ignore temp cleanup */ }
                }
            }
        }
        finally
        {
            if (acquired)
            {
                try { mutex.ReleaseMutex(); } catch { /* ignore mutex release race */ }
            }
        }
    }

    private static bool IsExtractionValid(string targetDir, string readyFlag, string expectedHash)
    {
        try
        {
            if (!Directory.Exists(targetDir) || !File.Exists(readyFlag))
                return false;

            var stored = File.ReadAllText(readyFlag).Trim();
            if (!string.Equals(stored, expectedHash, StringComparison.OrdinalIgnoreCase))
                return false;

            return File.Exists(Path.Combine(targetDir, KeyEmbeddedFile));
        }
        catch
        {
            return false;
        }
    }
}
