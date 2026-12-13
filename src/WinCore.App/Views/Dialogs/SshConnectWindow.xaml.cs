using System.Windows;
using WinCore.Network.Services;

namespace WinCore.App.Views.Dialogs;

public partial class SshConnectWindow : Window
{
    private readonly string _ip;
    private readonly int _port;

    public SshConnectWindow(string ip, int port)
    {
        _ip = ip;
        _port = port;
        InitializeComponent();
        TxtTarget.Text = $"SSH → {ip}:{port}";
    }

    private void BtnConnect_Click(object sender, RoutedEventArgs e)
    {
        LanScannerService.LaunchNativeService("ssh", _ip, _port, TxtUser.Text);
        Close();
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e) => Close();
}
