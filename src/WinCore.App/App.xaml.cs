using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using WinCore.Shared;

namespace WinCore.App;

public partial class App : Application
{
    public static StudioSettings Settings { get; private set; } = new();
    public static bool IsDarkThemeActive { get; private set; } = true;
    public static bool IsHeadlessMode { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        IsHeadlessMode = e.Args.Any(a => a.Equals("--capture-screenshots", StringComparison.OrdinalIgnoreCase));
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        Settings = StudioSettings.Load();
        LocalizationService.SetLanguage(Settings.Language);
        ApplyTheme(Settings.Theme);

        var main = new MainWindow(e.Args);
        MainWindow = main;
        main.Show();
    }

    public static void ApplyTheme(string themeMode)
    {
        bool useDark = themeMode switch
        {
            "Light" => false,
            "Auto" => DetectWindowsDarkMode(),
            _ => true
        };
        IsDarkThemeActive = useDark;

        var uri = new Uri(useDark ? "Styles/DarkTheme.xaml" : "Styles/LightTheme.xaml", UriKind.Relative);
        var dicts = Current.Resources.MergedDictionaries;
        if (dicts.Count > 0)
            dicts[0] = new ResourceDictionary { Source = uri };
        else
            dicts.Insert(0, new ResourceDictionary { Source = uri });
    }

    private static bool DetectWindowsDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false);
            if (key?.GetValue("AppsUseLightTheme") is int v)
                return v == 0;
        }
        catch { }
        return true;
    }

    private static bool _handlingException;

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        if (_handlingException)
        {
            e.Handled = true;
            return;
        }
        _handlingException = true;
        try
        {
            StudioLogService.Error("App", $"Unhandled UI exception: {e.Exception}");
            if (!IsHeadlessMode)
            {
                MessageBox.Show(
                    e.Exception.Message,
                    LocalizationService.T("WinCore Studio — Beklenmeyen Hata", "WinCore Studio — Unexpected Error"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            e.Handled = true;
        }
        finally
        {
            _handlingException = false;
        }
    }
}
