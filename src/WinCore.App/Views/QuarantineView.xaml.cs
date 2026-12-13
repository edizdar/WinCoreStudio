using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using WinCore.Cleaner.Models;
using WinCore.Shared;

namespace WinCore.App.Views;

public partial class QuarantineView : UserControl, IStudioView
{
    private readonly MainWindow _main;

    public QuarantineView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Geri Al (Atomik Karantina)", "Undo (Atomic Quarantine)");
        TxtSub.Text = LocalizationService.T(
            "Silinen dosya, klasör ve kayıt defteri anahtarları ZIP + .reg olarak saklanır ve tek tıkla geri yüklenebilir",
            "Deleted files, folders & registry keys are archived as ZIP + typed .reg backups for one-click restore");
        BtnRestorePoint.Content = LocalizationService.T("+ Sistem Geri Yükleme Noktası", "+ Create Restore Point");
        BtnRefresh.Content = LocalizationService.T("Yenile", "Refresh");
        LblPreview.Text = LocalizationService.T("Karantina İçeriği Önizleme", "Quarantine Contents Preview");
        BtnOpenFolder.Content = LocalizationService.T("Klasörü Aç", "Open Folder");
        BtnPurge.Content = LocalizationService.T("Yedeği Sil", "Purge Backup");
        BtnRestore.Content = LocalizationService.T("Seçili Oturumu Geri Yükle", "Restore Selected Session");
    }

    public Task OnNavigatedToAsync()
    {
        RefreshSessions();
        return Task.CompletedTask;
    }

    private void RefreshSessions()
    {
        var sessions = _main.Context.Quarantine.ListSessions();
        GridSessions.ItemsSource = sessions;
        TxtCount.Text = LocalizationService.Format("{0} karantina oturumu", "{0} quarantine sessions", sessions.Count);
        ListPreview.ItemsSource = null;
    }

    private void BtnRefresh_Click(object sender, RoutedEventArgs e) => RefreshSessions();

    private void GridSessions_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GridSessions.SelectedItem is not QuarantineSession s) { ListPreview.ItemsSource = null; return; }
        var lines = new List<string>();
        foreach (var f in s.Files.Take(200)) lines.Add($"[FILE] {f.OriginalPath}");
        foreach (var k in s.RegistryEntries.Take(200)) lines.Add($"[REG]  {k.FullKeyPath}");
        ListPreview.ItemsSource = lines;
    }

    private void BtnRestore_Click(object sender, RoutedEventArgs e)
    {
        if (GridSessions.SelectedItem is not QuarantineSession s) return;
        var res = _main.Context.Quarantine.RestoreSession(s.SessionId);
        StudioLogService.Info("Quarantine", res.Summary);
        MessageBox.Show(res.Summary, "WinCore Studio", MessageBoxButton.OK, res.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void BtnPurge_Click(object sender, RoutedEventArgs e)
    {
        if (GridSessions.SelectedItem is not QuarantineSession s) return;
        var ask = MessageBox.Show(
            LocalizationService.Format("'{0}' karantina yedeğini kalıcı olarak silmek istiyor musunuz?", "Permanently purge quarantine backup '{0}'?", s.AppName),
            "WinCore Studio", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (ask != MessageBoxResult.Yes) return;

        _main.Context.Quarantine.PurgeSession(s.SessionId);
        RefreshSessions();
    }

    private void BtnOpenFolder_Click(object sender, RoutedEventArgs e)
    {
        Process.Start(new ProcessStartInfo("explorer.exe", _main.Context.Quarantine.QuarantineRoot) { UseShellExecute = true });
    }

    private async void BtnRestorePoint_Click(object sender, RoutedEventArgs e)
    {
        if (!_main.EnsureAdminOrPrompt()) return;
        _main.SetBusy(true, LocalizationService.T("Sistem geri yükleme noktası oluşturuluyor...", "Creating Windows Restore Point..."));
        var res = await WinCore.Cleaner.Tools.SystemHealthService.CreateSystemRestorePointAsync("WinCore Studio Restore Point");
        _main.SetBusy(false, res.Message);
        MessageBox.Show(res.Message, "WinCore Studio", MessageBoxButton.OK, res.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }
}
