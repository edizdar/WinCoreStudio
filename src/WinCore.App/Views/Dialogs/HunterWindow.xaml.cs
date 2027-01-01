using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using WinCore.Cleaner.Models;
using WinCore.Shared;

namespace WinCore.App.Views.Dialogs;

public partial class HunterWindow : Window
{
    private readonly MainWindow _main;
    private bool _dragging;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT lpPoint);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(POINT pt);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    public HunterWindow(MainWindow main)
    {
        _main = main;
        Owner = main;
        InitializeComponent();
        Left = SystemParameters.PrimaryScreenWidth - 130;
        Top = 90;
    }

    private void HunterWindow_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragging = true;
        CaptureMouse();
        Cursor = Cursors.Cross;
    }

    private void HunterWindow_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging) return;
        if (GetCursorPos(out var pt))
        {
            var source = PresentationSource.FromVisual(this);
            var dipPt = source?.CompositionTarget?.TransformFromDevice.Transform(new Point(pt.X, pt.Y))
                        ?? new Point(pt.X, pt.Y);
            Left = dipPt.X - Width / 2;
            Top = dipPt.Y - Height / 2;
        }
    }

    private async void HunterWindow_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        ReleaseMouseCapture();
        Cursor = Cursors.Arrow;

        Hide();
        await Task.Delay(60);
        if (GetCursorPos(out var pt))
        {
            var hwnd = WindowFromPoint(pt);
            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid > 4 && pid != Environment.ProcessId)
            {
                try
                {
                    using var proc = Process.GetProcessById((int)pid);
                    var exePath = proc.MainModule?.FileName ?? "";
                    if (!string.IsNullOrWhiteSpace(exePath))
                        await HandleTargetExecutableAsync(exePath, (int)pid);
                }
                catch (Exception ex)
                {
                    StudioLogService.Warn("Hunter", $"Target process access failed (PID {pid}): {ex.Message}");
                    MessageBox.Show(
                        LocalizationService.T("Bu işleme erişilemedi. Yönetici yetkisi gerekebilir.", "Cannot access this process. Administrator privileges may be required."),
                        "Hunter Mode — WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }
        Show();
    }

    private async void HunterWindow_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
        {
            var dropped = files[0];
            if (!File.Exists(dropped) || !string.Equals(Path.GetExtension(dropped), ".exe", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(
                    LocalizationService.T("Lütfen geçerli bir .exe dosyası bırakın.", "Please drop a valid .exe file."),
                    "Hunter Mode — WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            await HandleTargetExecutableAsync(dropped, -1);
        }
    }

    private async Task HandleTargetExecutableAsync(string exePath, int pid)
    {
        var dir = Path.GetDirectoryName(exePath) ?? "";
        var name = Path.GetFileNameWithoutExtension(exePath);
        var ask = MessageBox.Show(
            LocalizationService.Format(
                "Hedef yakalandı: {0}\nYol: {1}\n\nBu program için Zorla Kaldırma / Kalıntı Taraması başlatılsın mı?",
                "Target acquired: {0}\nPath: {1}\n\nLaunch Forced Uninstall / Leftover Scan?", name, exePath),
            "Hunter Mode — WinCore Studio", MessageBoxButton.YesNo, MessageBoxImage.Question);

        if (ask == MessageBoxResult.Yes)
        {
            var apps = await _main.Context.AppInventory.GetInstalledAppsAsync();
            var match = apps.FirstOrDefault(a =>
                !string.IsNullOrWhiteSpace(a.InstallLocation) &&
                exePath.StartsWith(a.InstallLocation, StringComparison.OrdinalIgnoreCase))
                ?? new InstalledApp { Id = name, Name = name, InstallLocation = dir, Source = AppSource.Win32 };

            var win = new ForcedUninstallWindow(_main, match, apps);
            win.ShowDialog();
        }
    }

    private void HunterWindow_MouseRightButtonUp(object sender, MouseButtonEventArgs e) => Close();
}
