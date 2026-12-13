using System.Windows;
using WinCore.Network.Models;
using WinCore.Network.Services;
using WinCore.Shared;

namespace WinCore.App.Views.Dialogs;

public partial class ProcessDetailWindow : Window
{
    private readonly MainWindow _main;
    private readonly AppTrafficSummary _app;

    public ProcessDetailWindow(MainWindow main, AppTrafficSummary app, IReadOnlyList<NetworkConnectionInfo> connections)
    {
        _main = main;
        _app = app;
        Owner = main;
        InitializeComponent();

        TxtProcName.Text = app.ProcessName;
        TxtProcPath.Text = string.IsNullOrWhiteSpace(app.ExePath) ? "—" : app.ExePath;
        KvSigner.Text = $"Signer: {app.Publisher.DisplayPublisher}";
        KvTrust.Text = $"Trust: {(app.Publisher.IsSigned ? "✓ Signed" : "⚠ Unsigned")} ({app.Publisher.VerificationSource})";
        KvCompany.Text = $"Company: {app.Publisher.Company}";
        KvProduct.Text = $"Product: {app.Publisher.Product}";
        KvVersion.Text = $"Version: {app.Publisher.Version}";
        KvPids.Text = $"PIDs: {app.PidsText}  |  RAM: {app.MemoryDisplay}";
        GridConns.ItemsSource = connections;

        BtnReveal.IsEnabled = !string.IsNullOrWhiteSpace(app.ExePath);
        BtnBlock.IsEnabled = app.CanBlockApp;
        BtnTerminate.IsEnabled = app.Pids.Any(p => p > 4 && p != Environment.ProcessId);
    }

    private void BtnReveal_Click(object sender, RoutedEventArgs e) => TrafficMonitorService.RevealInExplorer(_app.ExePath);

    private void BtnBlock_Click(object sender, RoutedEventArgs e)
    {
        if (!_main.EnsureAdminOrPrompt()) return;
        var (ok, msg) = _main.Context.Firewall.BlockApplication(_app.ExePath);
        MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void BtnTerminate_Click(object sender, RoutedEventArgs e)
    {
        int pid = _app.Pids.FirstOrDefault(p => p > 4 && p != Environment.ProcessId);
        if (pid <= 4) return;
        var (ok, msg) = TrafficMonitorService.TerminateProcess(pid);
        if (ok) _main.Context.Alerts.AddEvent("process_terminated", "danger", $"İşlem sonlandırıldı: {_app.ProcessName}", $"Process terminated: {_app.ProcessName}", $"PID {pid}");
        MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
        if (ok) Close();
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
}
