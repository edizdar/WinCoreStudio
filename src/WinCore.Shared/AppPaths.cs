using System.IO.Compression;
using System.Security.Cryptography;

namespace WinCore.Shared;

public static class AppPaths
{
    private const string EmbeddedDataResourceName = "WinCore.Shared.EmbeddedData.zip";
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
    public static string FeatureDictionaryPath => Path.Combine(DataDir, "FeatureDictionary.pfs");
    public static string AutounattendPath => Path.Combine(WinUtilDataDir, "autounattend.xml");

    public static string AppDataDir
    {
        get
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WinCoreStudio");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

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

    private static string ResolveDataDirectory()
    {
        var candidates = new[]
        {
            AppContext.BaseDirectory,
            Environment.CurrentDirectory
        };

        foreach (var start in candidates)
        {
            if (string.IsNullOrWhiteSpace(start)) continue;
            var current = new DirectoryInfo(start);
            for (var i = 0; i < 7 && current != null; i++)
            {
                var probe = Path.Combine(current.FullName, "data");
                if (Directory.Exists(probe) && File.Exists(Path.Combine(probe, "FeatureDictionary.pfs")))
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
        var hash = Convert.ToHexString(hashBytes)[..8].ToLowerInvariant();

        var root = targetRoot ?? Path.Combine(AppDataDir, "data");
        Directory.CreateDirectory(root);

        var targetDir = Path.Combine(root, hash);
        var readyFlag = Path.Combine(targetDir, ".ready");
        if (File.Exists(readyFlag) && Directory.Exists(targetDir))
        {
            return targetDir;
        }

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
                try { Directory.Delete(targetDir, recursive: true); } catch { }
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
                try { Directory.Delete(tempDir, recursive: true); } catch { }
            }
        }
    }
}
