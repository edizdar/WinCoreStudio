using System.Windows;
using WinCore.Cleaner.Models;
using WinCore.Shared;

namespace WinCore.App.Views.Dialogs;

public partial class LeftoverReviewWindow : Window
{
    private readonly MainWindow _main;
    private readonly string _appName;
    private readonly List<LeftoverItem> _items;
    private readonly string? _installLocation;

    public LeftoverReviewWindow(MainWindow main, string appName, IReadOnlyList<LeftoverItem> items, string? installLocation)
    {
        _main = main;
        _appName = appName;
        _items = items.ToList();
        _installLocation = installLocation;
        Owner = main;
        InitializeComponent();

        Title = LocalizationService.Format("Kalıntı İnceleme — {0}", "Leftover Review — {0}", appName);
        TxtHeader.Text = LocalizationService.Format("Bulunan Kalıntılar: {0}", "Detected Leftovers: {0}", appName);
        TxtSub.Text = LocalizationService.T("Yalnızca işaretli öğeler temizlenir; Karantina yedeği varsayılan olarak etkindir.", "Only checked items are removed; Quarantine backup is enabled by default.");

        ValTotal.Text = _items.Count.ToString();
        ValSafe.Text = _items.Count(i => i.Risk == RiskLevel.Safe).ToString();
        ValWarn.Text = _items.Count(i => i.Risk != RiskLevel.Safe).ToString();
        ValSize.Text = ByteFormatter.FormatBytes(_items.Sum(i => i.SizeBytes));
        GridItems.ItemsSource = _items;
    }

    private async void BtnCleanSelected_Click(object sender, RoutedEventArgs e)
    {
        var selected = _items.Where(i => i.IsSelected).ToList();
        if (selected.Count == 0) { DialogResult = false; Close(); return; }

        BtnCleanSelected.IsEnabled = false;
        var opts = new CleanupOptions
        {
            BackupToQuarantine = ChkQuarantine.IsChecked == true,
            TerminateLockingProcesses = ChkKillLocks.IsChecked == true,
            ScheduleRebootOnLocked = ChkRebootDel.IsChecked == true,
            TargetInstallLocation = _installLocation
        };

        var res = await Task.Run(() => _main.Context.CleanupExecutor.ExecuteCleanup(_appName, selected, opts));
        StudioLogService.Success("Cleanup", res.Summary);
        MessageBox.Show(res.Summary, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Information);
        DialogResult = true;
        Close();
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
}
