using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using WinCore.App.Views.Dialogs;
using WinCore.Network.Models;
using WinCore.Network.Services;
using WinCore.Shared;

namespace WinCore.App.Views;

public partial class LanScannerView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private List<LanDevice> _devices = [];
    private CancellationTokenSource? _scanCts;
    private bool _loadedOnce;

    public LanScannerView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Yerel Ağ (LAN) Cihazları & Port Tarayıcı", "Local Network (LAN) Devices & Port Scanner");
        TxtSub.Text = LocalizationService.T(
            "Paralel Ping + SendARP keşfi, MAC OUI üretici tespiti, açık port tarama ve HTTP/SMB/RDP/SSH tek tıkla bağlantı",
            "Parallel Ping + SendARP discovery, MAC OUI vendor lookup, port scanner & one-click HTTP/SMB/RDP/SSH connect");
        LblCidr.Text = LocalizationService.T("Alt Ağ (CIDR):", "Subnet (CIDR):");
        BtnScanLan.Content = LocalizationService.T("Ağı Tara", "Scan Network");
        BtnCancelLan.Content = LocalizationService.T("Durdur", "Stop");
    }

    public Task OnNavigatedToAsync()
    {
        if (!_loadedOnce)
        {
            _loadedOnce = true;
            var info = LanScannerService.GetLocalNetworkInfo();
            TxtCidr.Text = info.Cidr;
            TxtThisPc.Text = $"{LocalizationService.T("Bu PC", "This PC")}: {info.LocalIp}";
            TxtGateway.Text = $"{LocalizationService.T("Ağ Geçidi", "Gateway")}: {info.GatewayIp}";
        }
        return Task.CompletedTask;
    }

    private async void BtnScanLan_Click(object sender, RoutedEventArgs e)
    {
        _scanCts?.Cancel();
        _scanCts = new CancellationTokenSource();
        BtnScanLan.IsEnabled = false;
        BtnCancelLan.Visibility = Visibility.Visible;
        ScanProgressPanel.Visibility = Visibility.Visible;
        BarScan.Value = 5;

        try
        {
            var progress = new Progress<LanScanProgress>(p =>
            {
                BarScan.Value = p.Percent;
                TxtScanStage.Text = p.Message;
            });

            var (net, devices) = await _main.Context.LanScanner.ScanSubnetAsync(TxtCidr.Text, progress, _scanCts.Token);
            _devices = devices;
            ListDevices.ItemsSource = null;
            ListDevices.ItemsSource = _devices;
            TxtThisPc.Text = $"{LocalizationService.T("Bu PC", "This PC")}: {net.LocalIp}";
            TxtGateway.Text = $"{LocalizationService.T("Ağ Geçidi", "Gateway")}: {net.GatewayIp}";
            StudioLogService.Success("LAN", $"Discovered {_devices.Count} devices on {TxtCidr.Text}.");
        }
        catch (OperationCanceledException)
        {
            TxtScanStage.Text = LocalizationService.T("Tarama iptal edildi.", "Scan cancelled.");
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            BtnScanLan.IsEnabled = true;
            BtnCancelLan.Visibility = Visibility.Collapsed;
        }
    }

    private void BtnCancelLan_Click(object sender, RoutedEventArgs e) => _scanCts?.Cancel();

    private void BtnExportLan_Click(object sender, RoutedEventArgs e)
    {
        if (_devices.Count == 0) return;
        var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv|JSON (*.json)|*.json", FileName = "wincore-lan-devices.csv" };
        if (dlg.ShowDialog() != true) return;

        if (dlg.FileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            LanScannerService.ExportLanJson(dlg.FileName, _devices);
        else
            LanScannerService.ExportLanCsv(dlg.FileName, _devices);
        StudioLogService.Success("LAN", $"Exported {_devices.Count} devices to {dlg.FileName}");
    }

    private void BtnScanDevicePorts_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not LanDevice dev) return;
        var win = new PortScanWindow(_main, dev);
        if (win.ShowDialog() == true)
        {
            ListDevices.ItemsSource = null;
            ListDevices.ItemsSource = _devices;
        }
    }

    private void BtnPortAction_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not OpenPortInfo port) return;
        // Locate owning LanDevice from parent visual tree
        LanDevice? owner = _devices.FirstOrDefault(d => d.OpenPorts.Contains(port));
        if (owner is null) return;

        if (port.ActionType == "ssh")
        {
            var ssh = new SshConnectWindow(owner.Ip, port.Port);
            ssh.ShowDialog();
        }
        else if (port.ActionType == "copy")
        {
            Clipboard.SetText($"{owner.Ip}:{port.Port}");
            StudioLogService.Info("LAN", $"Copied {owner.Ip}:{port.Port} to clipboard.");
        }
        else
        {
            LanScannerService.LaunchNativeService(port.ActionType, owner.Ip, port.Port);
        }
    }
}
