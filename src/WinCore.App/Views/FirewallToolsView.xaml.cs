using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using WinCore.Network.Models;
using WinCore.Optimize.Models;
using WinCore.Shared;

namespace WinCore.App.Views;

public partial class FirewallToolsView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private bool _loadedOnce;

    public FirewallToolsView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Güvenlik Duvarı (COM), Uyarılar, Teşhis & DNS/DoH", "Firewall (COM), Alerts, Diagnostics & DNS/DoH");
        TxtSub.Text = LocalizationService.T(
            "Yerleşik HNetCfg.FwPolicy2 kural yönetimi, canlı güvenlik uyarıları, Ping/DNS/Tracert, tek tıkla DNS/DoH değiştirici ve ağ arayüzleri",
            "Native HNetCfg.FwPolicy2 rules, live security alerts, Ping/DNS/Tracert diagnostics, 1-click DNS/DoH & interfaces");
        TabFw.Header = LocalizationService.T("Güvenlik Duvarı Kuralları", "Firewall Rules");
        TabAlerts.Header = LocalizationService.T("Güvenlik Uyarıları", "Security Alerts");
        TabDiagDns.Header = LocalizationService.T("Ağ Teşhis & DNS / DoH", "Diagnostics & DNS / DoH");
        TabIfaces.Header = LocalizationService.T("Ağ Arayüzleri", "Network Interfaces");
        ChkShowAllFw.Content = LocalizationService.T("Tüm Windows Kurallarını Göster", "Show All Windows Rules");
        BtnQuickBlockIp.Content = LocalizationService.T("IP Engelle", "Block IP");
        BtnRefreshFw.Content = LocalizationService.T("Yenile", "Refresh");
        BtnClearAlerts.Content = LocalizationService.T("Günlüğü Temizle", "Clear Log");
        BtnRefreshAlerts.Content = LocalizationService.T("Yenile", "Refresh");
        BtnRunDiag.Content = LocalizationService.T("Çalıştır", "Run");
        BtnDnsBench.Content = LocalizationService.T("Ping Ölç", "Benchmark");
        BtnDnsDhcp.Content = LocalizationService.T("Otomatik (DHCP)", "Auto (DHCP)");
    }

    public async Task OnNavigatedToAsync()
    {
        if (!_loadedOnce)
        {
            _loadedOnce = true;
            GridDns.ItemsSource = _main.Context.Catalog.DnsProviders;
        }
        await RefreshFirewallAsync();
        RefreshAlerts();
        RefreshInterfaces();
    }

    private async Task RefreshFirewallAsync()
    {
        bool showAll = ChkShowAllFw.IsChecked == true;
        var rules = await Task.Run(() => _main.Context.Firewall.ListRules(showAll));
        GridFirewall.ItemsSource = rules;
    }

    private void RefreshAlerts() => GridAlerts.ItemsSource = _main.Context.Alerts.GetEvents();
    private void RefreshInterfaces() => GridInterfaces.ItemsSource = _main.Context.TrafficMonitor.GetInterfaces();

    private async void BtnRefreshFw_Click(object sender, RoutedEventArgs e) => await RefreshFirewallAsync();
    private async void ChkShowAllFw_Changed(object sender, RoutedEventArgs e) => await RefreshFirewallAsync();

    private async void BtnQuickBlockIp_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtQuickBlockIp.Text)) return;
        if (!_main.EnsureAdminOrPrompt()) return;
        var (ok, msg) = _main.Context.Firewall.BlockRemoteIp(TxtQuickBlockIp.Text.Trim());
        if (ok)
        {
            _main.Context.Alerts.AddEvent("ip_blocked", "danger", $"IP engellendi: {TxtQuickBlockIp.Text.Trim()}", $"IP blocked: {TxtQuickBlockIp.Text.Trim()}", "Manual Firewall Block");
            TxtQuickBlockIp.Clear();
            await RefreshFirewallAsync();
            RefreshAlerts();
        }
        else MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private async void ToggleFwRule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton tb || tb.Tag is not ManagedFirewallRule rule) return;
        if (!_main.EnsureAdminOrPrompt()) { tb.IsChecked = !tb.IsChecked; return; }
        bool want = tb.IsChecked == true;
        var (ok, msg) = _main.Context.Firewall.ToggleRule(rule.Id, want);
        if (!ok) { tb.IsChecked = !want; MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Warning); }
        else
        {
            rule.Enabled = want;
            StudioLogService.Success("Firewall", $"{rule.Name} -> {(want ? "Enabled" : "Disabled")}");
        }
        await Task.CompletedTask;
    }

    private async void BtnDeleteFwRule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not ManagedFirewallRule rule) return;
        if (!_main.EnsureAdminOrPrompt()) return;
        var (ok, msg) = _main.Context.Firewall.DeleteRulePair(rule.Id);
        StudioLogService.Info("Firewall", msg);
        if (ok) await RefreshFirewallAsync();
    }

    private void BtnRefreshAlerts_Click(object sender, RoutedEventArgs e) => RefreshAlerts();
    private void BtnClearAlerts_Click(object sender, RoutedEventArgs e) { _main.Context.Alerts.Clear(); RefreshAlerts(); }
    private void BtnRefreshIfaces_Click(object sender, RoutedEventArgs e) => RefreshInterfaces();

    private async void BtnRunDiag_Click(object sender, RoutedEventArgs e)
    {
        BtnRunDiag.IsEnabled = false;
        TxtDiagOutput.Clear();
        var target = TxtDiagTarget.Text.Trim();
        var progress = new Progress<string>(line => Dispatcher.Invoke(() =>
        {
            TxtDiagOutput.AppendText(line + Environment.NewLine);
            TxtDiagOutput.ScrollToEnd();
        }));

        try
        {
            string result = CmbDiagTool.SelectedIndex switch
            {
                1 => await _main.Context.NetDiagnostics.RunDnsLookupAsync(target),
                2 => await _main.Context.NetDiagnostics.RunTracerouteAsync(target, progress),
                _ => await _main.Context.NetDiagnostics.RunPingAsync(target, progress)
            };
            if (CmbDiagTool.SelectedIndex == 1) TxtDiagOutput.Text = result;
        }
        finally
        {
            BtnRunDiag.IsEnabled = true;
        }
    }

    private async void BtnDnsBench_Click(object sender, RoutedEventArgs e)
    {
        BtnDnsBench.IsEnabled = false;
        await _main.Context.Dns.BenchmarkProvidersAsync(_main.Context.Catalog.DnsProviders);
        BtnDnsBench.IsEnabled = true;
    }

    private async void BtnApplyDns_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not DnsProviderInfo provider) return;
        if (!_main.EnsureAdminOrPrompt()) return;
        _main.SetBusy(true, $"DNS -> {provider.DisplayName}...");
        var res = await _main.Context.Dns.ApplyDnsAsync(provider);
        _main.SetBusy(false, res.StandardOutput);
        MessageBox.Show(string.IsNullOrWhiteSpace(res.StandardOutput) ? res.StandardError : res.StandardOutput,
            "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void BtnDnsDhcp_Click(object sender, RoutedEventArgs e)
    {
        if (!_main.EnsureAdminOrPrompt()) return;
        _main.SetBusy(true, "DNS -> DHCP...");
        var res = await _main.Context.Dns.ResetToDhcpAsync();
        _main.SetBusy(false, res.StandardOutput);
        MessageBox.Show(res.StandardOutput, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
