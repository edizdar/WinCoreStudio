using System.Windows;
using System.Windows.Controls;
using WinCore.Network.Models;
using WinCore.Shared;

namespace WinCore.App.Views.Dialogs;

public partial class PortScanWindow : Window
{
    private readonly MainWindow _main;
    private readonly LanDevice _device;

    public PortScanWindow(MainWindow main, LanDevice device)
    {
        _main = main;
        _device = device;
        Owner = main;
        InitializeComponent();
        TxtHeader.Text = $"Port Scanner — {device.Ip} ({device.DisplayTitle})";
        GridPorts.ItemsSource = device.OpenPorts;
    }

    private async void BtnStartScan_Click(object sender, RoutedEventArgs e)
    {
        BtnStartScan.IsEnabled = false;
        TxtStatus.Text = LocalizationService.T("Portlar taranıyor...", "Scanning ports...");
        try
        {
            var mode = (CmbMode.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "common";
            var spec = mode == "custom" ? TxtCustomPorts.Text : mode;
            var ports = await _main.Context.LanScanner.ScanHostPortsAsync(_device.Ip, spec);
            _device.OpenPorts = ports;
            GridPorts.ItemsSource = ports;
            TxtStatus.Text = LocalizationService.Format("{0} açık port bulundu.", "Found {0} open ports.", ports.Count);
        }
        catch (Exception ex)
        {
            TxtStatus.Text = ex.Message;
        }
        finally
        {
            BtnStartScan.IsEnabled = true;
        }
    }

    private void BtnOk_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }
}
