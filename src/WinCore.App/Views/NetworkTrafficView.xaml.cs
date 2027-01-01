using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using WinCore.App.Views.Dialogs;
using WinCore.Network.Models;
using WinCore.Network.Native;
using WinCore.Network.Services;
using WinCore.Shared;

namespace WinCore.App.Views;

public partial class NetworkTrafficView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private readonly DispatcherTimer _pollTimer;
    private TrafficSnapshot? _latestSnapshot;
    private bool _paused;

    public NetworkTrafficView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
        _pollTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _pollTimer.Tick += async (_, _) => await PollSnapshotAsync();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && !_paused) _pollTimer.Start();
            else _pollTimer.Stop();
        };
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Canlı Ağ Trafiği & Uygulamalar (NetScope)", "Live Network Traffic & Apps (NetScope)");
        TxtSub.Text = LocalizationService.T(
            "Gerçek zamanlı bant genişliği, Authenticode dijital imza doğrulama, GeoIP ve tek tıkla TCP kesme / engelleme",
            "Real-time bandwidth, Authenticode signature verification, GeoIP & one-click TCP kill / firewall block");
        BtnExportNet.Content = LocalizationService.T("CSV / JSON Dışa Aktar", "Export CSV / JSON");
        BtnPauseNet.Content = _paused
            ? LocalizationService.T("Devam Et", "Resume")
            : LocalizationService.T("Duraklat", "Pause");
        LblDown.Text = LocalizationService.T("İndirme Hızı", "Download Speed");
        LblUp.Text = LocalizationService.T("Yükleme Hızı", "Upload Speed");
        LblInet.Text = LocalizationService.T("İnternet Bağlantıları", "Internet Connections");
        LblApps.Text = LocalizationService.T("Aktif Uygulamalar", "Active Apps");
        LblChart.Text = LocalizationService.T("Canlı Bant Genişliği (Son 60 Saniye)", "Live Bandwidth (Last 60 Seconds)");
        LegDown.Text = LocalizationService.T("İndirme", "Download");
        LegUp.Text = LocalizationService.T("Yükleme", "Upload");
        RbByApp.Content = LocalizationService.T("Uygulama Bazlı", "By Application");
        RbDetailed.Content = LocalizationService.T("Detaylı Bağlantılar", "Detailed Connections");
        ScopeAll.Content = LocalizationService.T("Tümü", "All");
        ScopeInet.Content = LocalizationService.T("İnternet", "Internet");
        ScopeLan.Content = LocalizationService.T("Yerel Ağ", "LAN");
        ScopeListen.Content = LocalizationService.T("Dinlenen", "Listening");
        TxtNetSearch.Tag = LocalizationService.T("Uygulama, yayıncı, IP, ülke veya port ara...", "Search app, publisher, IP, country or port...");
    }

    public async Task OnNavigatedToAsync()
    {
        await PollSnapshotAsync();
        if (!_paused && !_pollTimer.IsEnabled) _pollTimer.Start();
    }

    private bool _isPolling;

    private async Task PollSnapshotAsync()
    {
        if (_paused || _isPolling) return;
        _isPolling = true;
        try
        {
            var snap = await Task.Run(() => _main.Context.TrafficMonitor.CaptureSnapshot());
            _latestSnapshot = snap;

            ValDown.Text = ByteFormatter.FormatSpeed(snap.DownloadBps);
            ValUp.Text = ByteFormatter.FormatSpeed(snap.UploadBps);
            ValTotDown.Text = $"{LocalizationService.T("Toplam", "Total")}: {ByteFormatter.FormatBytes(snap.TotalReceived)}";
            ValTotUp.Text = $"{LocalizationService.T("Toplam", "Total")}: {ByteFormatter.FormatBytes(snap.TotalSent)}";
            ValInet.Text = snap.InternetConnections.ToString();
            ValEst.Text = $"{LocalizationService.T("Kurulu", "Established")}: {snap.EstablishedConnections} · {LocalizationService.T("Toplam", "Total")}: {snap.TotalConnections}";
            ValApps.Text = snap.Apps.Count.ToString();
            ValLanListen.Text = $"LAN: {snap.LanConnections} · {LocalizationService.T("Dinlenen", "Listening")}: {snap.ListeningConnections}";

            ChartBandwidth.UpdateSamples(snap.History);
            RenderFilteredTables();
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Network", $"Poll failed: {ex.Message}");
        }
        finally
        {
            _isPolling = false;
        }
    }

    private void RenderFilteredTables()
    {
        if (!IsInitialized || _latestSnapshot is null || GridNetApps is null || GridNetConns is null) return;
        bool byApp = RbByApp.IsChecked == true;
        GridNetApps.Visibility = byApp ? Visibility.Visible : Visibility.Collapsed;
        GridNetConns.Visibility = byApp ? Visibility.Collapsed : Visibility.Visible;

        var q = TxtNetSearch?.Text?.Trim() ?? "";
        string scope = ScopeInet.IsChecked == true ? "Internet"
            : ScopeLan.IsChecked == true ? "Lan"
            : ScopeListen.IsChecked == true ? "Listening"
            : "All";

        if (byApp)
        {
            var apps = _latestSnapshot.Apps.Where(a =>
            {
                if (scope == "Internet" && a.InternetCount == 0) return false;
                if (scope == "Lan" && a.LanCount == 0) return false;
                if (scope == "Listening" && a.ListeningCount == 0) return false;
                if (!string.IsNullOrWhiteSpace(q))
                {
                    return a.ProcessName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                           a.Publisher.DisplayPublisher.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                           a.HostsSummary.Contains(q, StringComparison.OrdinalIgnoreCase);
                }
                return true;
            }).ToList();
            GridNetApps.ItemsSource = apps;
        }
        else
        {
            var conns = _latestSnapshot.Connections.Where(c =>
            {
                if (scope != "All" && !c.Scope.Equals(scope, StringComparison.OrdinalIgnoreCase)) return false;
                if (!string.IsNullOrWhiteSpace(q))
                {
                    return c.ProcessName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                           c.RemoteIp.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                           c.RemoteHost.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                           c.GeoSummary.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                           c.RemotePort.ToString().Contains(q);
                }
                return true;
            }).Take(300).ToList();
            GridNetConns.ItemsSource = conns;
        }
    }

    private void ViewOrScopeChanged(object sender, RoutedEventArgs e) => RenderFilteredTables();
    private void TxtNetSearch_TextChanged(object sender, TextChangedEventArgs e) => RenderFilteredTables();

    private void BtnPauseNet_Click(object sender, RoutedEventArgs e)
    {
        _paused = !_paused;
        if (_paused) _pollTimer.Stop();
        else _pollTimer.Start();
        ApplyLocalization();
    }

    private void BtnExportNet_Click(object sender, RoutedEventArgs e)
    {
        if (_latestSnapshot is null) return;
        var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv|JSON (*.json)|*.json", FileName = "wincore-connections.csv" };
        if (dlg.ShowDialog() != true) return;

        if (dlg.FileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            TrafficMonitorService.ExportConnectionsJson(dlg.FileName, _latestSnapshot.Connections);
        else
            TrafficMonitorService.ExportConnectionsCsv(dlg.FileName, _latestSnapshot.Connections);
        StudioLogService.Success("Network", $"Exported connections to {dlg.FileName}");
    }

    private void BtnAppDetail_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not AppTrafficSummary app || _latestSnapshot is null) return;
        var appConns = _latestSnapshot.Connections
            .Where(c => string.Equals(c.ExePath, app.ExePath, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(c.ProcessName, app.ProcessName, StringComparison.OrdinalIgnoreCase))
            .Take(50).ToList();
        var win = new ProcessDetailWindow(_main, app, appConns);
        win.ShowDialog();
    }

    private void BtnBlockApp_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not AppTrafficSummary app) return;
        if (!_main.EnsureAdminOrPrompt()) return;
        var (ok, msg) = _main.Context.Firewall.BlockApplication(app.ExePath);
        if (ok) _main.Context.Alerts.AddEvent("app_blocked", "danger", $"Uygulama engellendi: {app.ProcessName}", $"Blocked app: {app.ProcessName}", app.ExePath);
        StudioLogService.Info("Firewall", msg);
        MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void BtnKillTcp_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not NetworkConnectionInfo conn) return;
        if (!_main.EnsureAdminOrPrompt()) return;
        var (ok, msg) = IpHelperNative.KillTcpConnection(conn.LocalIp, conn.LocalPort, conn.RemoteIp, conn.RemotePort);
        if (ok) _main.Context.Alerts.AddEvent("connection_killed", "danger", $"TCP bağlantısı kesildi: {conn.ProcessName}", $"TCP connection killed: {conn.ProcessName}", conn.RemoteEndpoint);
        StudioLogService.Info("Network", msg);
    }

    private void BtnBlockIp_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not NetworkConnectionInfo conn) return;
        if (!_main.EnsureAdminOrPrompt()) return;
        var (ok, msg) = _main.Context.Firewall.BlockRemoteIp(conn.RemoteIp);
        if (ok) _main.Context.Alerts.AddEvent("ip_blocked", "danger", $"Uzak IP engellendi: {conn.RemoteIp}", $"Remote IP blocked: {conn.RemoteIp}", conn.ProcessName);
        StudioLogService.Info("Firewall", msg);
        MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }
}
