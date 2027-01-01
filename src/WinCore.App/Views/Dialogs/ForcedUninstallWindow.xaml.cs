using System.Windows;
using Microsoft.Win32;
using WinCore.Cleaner.Models;
using WinCore.Shared;

namespace WinCore.App.Views.Dialogs;

public partial class ForcedUninstallWindow : Window
{
    private readonly MainWindow _main;
    private readonly InstalledApp? _seedApp;
    private readonly IReadOnlyList<InstalledApp> _allApps;

    public ForcedUninstallWindow(MainWindow main, InstalledApp? seedApp, IReadOnlyList<InstalledApp> allApps)
    {
        _main = main;
        _seedApp = seedApp;
        _allApps = allApps;
        Owner = main;
        InitializeComponent();

        if (seedApp != null)
        {
            TxtAppName.Text = seedApp.Name;
            TxtFolder.Text = seedApp.InstallLocation;
        }
    }

    private void BtnBrowseDir_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog();
        if (dlg.ShowDialog() == true)
        {
            TxtFolder.Text = dlg.FolderName;
            if (string.IsNullOrWhiteSpace(TxtAppName.Text))
                TxtAppName.Text = System.IO.Path.GetFileName(dlg.FolderName);
        }
    }

    private async void BtnScanForce_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtAppName.Text)) return;
        BtnScanForce.IsEnabled = false;

        var target = _seedApp != null
            ? new InstalledApp
            {
                Id = _seedApp.Id,
                Name = TxtAppName.Text.Trim(),
                InstallLocation = TxtFolder.Text.Trim(),
                Publisher = _seedApp.Publisher,
                Version = _seedApp.Version,
                UninstallString = _seedApp.UninstallString,
                QuietUninstallString = _seedApp.QuietUninstallString,
                Source = _seedApp.Source,
                PackageFamilyName = _seedApp.PackageFamilyName,
                RegistryKeyPath = _seedApp.RegistryKeyPath
            }
            : new InstalledApp
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = TxtAppName.Text.Trim(),
                InstallLocation = TxtFolder.Text.Trim(),
                Source = AppSource.Win32
            };

        var depth = RbSafe.IsChecked == true ? ScanDepth.Safe
            : RbAdv.IsChecked == true ? ScanDepth.Advanced
            : ScanDepth.Moderate;

        var scan = await _main.Context.LeftoverScanner.ScanAsync(
            target, _allApps, new ScanOptions { Depth = depth, IsForcedUninstall = true });

        var review = new LeftoverReviewWindow(_main, target.Name, scan.Items, target.InstallLocation);
        bool? cleaned = review.ShowDialog();
        DialogResult = cleaned == true;
        Close();
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e) => Close();
}
