namespace WinCore.Shared;

public static class AppPaths
{
    public static string BaseDirectory => AppContext.BaseDirectory;

    public static string DataDir => ResolveDataDirectory();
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
                if (Directory.Exists(probe))
                {
                    return probe;
                }
                current = current.Parent;
            }
        }

        return Path.Combine(AppContext.BaseDirectory, "data");
    }
}
