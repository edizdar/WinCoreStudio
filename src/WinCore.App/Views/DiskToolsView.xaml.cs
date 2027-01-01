using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using WinCore.Cleaner.Models;
using WinCore.Shared;
using WinCore.Tools;

namespace WinCore.App.Views;

public partial class DiskToolsView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private List<DuplicateFileItem> _dupes = [];

    public DiskToolsView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        TxtSpacePath.Text = userProfile;
        TxtDupePath.Text = Path.Combine(userProfile, "Downloads");
        TxtAdsPath.Text = Path.Combine(userProfile, "Downloads");
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Disk & Dosya Araçları", "Disk & File Tools");
        TxtSub.Text = LocalizationService.T(
            "Disk alanı analizi, yinelenen dosya bulucu, kilit açıcı, boş alan silici, ADS ve AES-256 şifreleme",
            "Disk space analyzer, duplicate finder, file unlocker, free space wiper, ADS & AES-256 encryption");
        TabSpace.Header = LocalizationService.T("Disk Alanı Analizi", "Disk Space Analyzer");
        TabDupes.Header = LocalizationService.T("Yinelenen Dosyalar", "Duplicate Finder");
        TabUtilities.Header = LocalizationService.T("Kilit Açıcı, ADS & Disk Bakım", "Unlocker, ADS & Maintenance");
        BtnAnalyzeSpace.Content = LocalizationService.T("Analiz Et", "Analyze");
        BtnPickSpace.Content = LocalizationService.T("Klasör Seç", "Browse");
        BtnPickDupe.Content = LocalizationService.T("Klasör Seç", "Browse");
        BtnFindDupes.Content = LocalizationService.T("Tara", "Scan");
        BtnDeleteDupes.Content = LocalizationService.T("Seçilenleri Sil (Karantina)", "Delete Selected (Quarantine)");
        LblUnlock.Text = LocalizationService.T("Kilitli Dosya Açıcı (Restart Manager)", "Locked File Unlocker (Restart Manager)");
        BtnPickLock.Content = LocalizationService.T("Dosya Seç", "Browse");
        BtnCheckLock.Content = LocalizationService.T("Kilidi Tara", "Check Locks");
        LblDiskOps.Text = LocalizationService.T("Disk Doktoru (chkdsk /scan), Defrag & Boş Alan Silici", "Disk Doctor, Defrag & Free Space Wiper");
        BtnDefragAnalyze.Content = LocalizationService.T("Defrag Analiz", "Analyze Defrag");
        BtnDefragOpt.Content = LocalizationService.T("Optimize Et / TRIM", "Optimize / TRIM");
        BtnWipeFree.Content = LocalizationService.T("Boş Alan Sil (1 Geçiş)", "Wipe Free Space (1 Pass)");
        LblAds.Text = LocalizationService.T("NTFS Gizli Akış (ADS) Tarayıcı", "NTFS Alternate Data Streams (ADS)");
        ChkHideZone.Content = LocalizationService.T("Zone.Identifier gizle", "Hide Zone.Identifier");
        BtnScanAds.Content = LocalizationService.T("ADS Tara", "Scan ADS");
        LblCrypto.Text = LocalizationService.T("AES-256 Dosya Şifrele / Çöz & Böl / Birleştir", "AES-256 Encrypt/Decrypt & Split/Join");
        BtnPickCrypto.Content = LocalizationService.T("Dosya Seç", "Browse");
        BtnEncrypt.Content = LocalizationService.T("Şifrele (.wcenc)", "Encrypt (.wcenc)");
        BtnDecrypt.Content = LocalizationService.T("Şifre Çöz", "Decrypt");
        BtnSplit.Content = LocalizationService.T("50 MB Böl", "Split 50 MB");
        BtnJoin.Content = LocalizationService.T("Birleştir", "Join");
    }

    public Task OnNavigatedToAsync() => Task.CompletedTask;

    private static string? PickFolder()
    {
        var dlg = new OpenFolderDialog();
        return dlg.ShowDialog() == true ? dlg.FolderName : null;
    }

    private void BtnPickSpace_Click(object sender, RoutedEventArgs e)
    {
        if (PickFolder() is string p) TxtSpacePath.Text = p;
    }

    private void BtnPickDupe_Click(object sender, RoutedEventArgs e)
    {
        if (PickFolder() is string p) TxtDupePath.Text = p;
    }

    private void BtnPickLock_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog();
        if (dlg.ShowDialog() == true) TxtLockPath.Text = dlg.FileName;
    }

    private void BtnPickCrypto_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog();
        if (dlg.ShowDialog() == true) TxtCryptoPath.Text = dlg.FileName;
    }

    private async void BtnAnalyzeSpace_Click(object sender, RoutedEventArgs e)
    {
        BtnAnalyzeSpace.IsEnabled = false;
        _main.SetBusy(true, LocalizationService.T("Disk alanı analiz ediliyor...", "Analyzing disk space..."));
        try
        {
            var report = await _main.Context.DiskSpace.AnalyzeAsync(TxtSpacePath.Text.Trim());
            GridFolders.ItemsSource = report.TopFolders;
            GridLargeFiles.ItemsSource = report.LargestFiles;
            StudioLogService.Info("DiskSpace", $"{report.TotalFiles} files, {ByteFormatter.FormatBytes(report.TotalBytes)}");
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "WinCore Studio"); }
        finally
        {
            _main.SetBusy(false, LocalizationService.T("Analiz tamamlandı.", "Analysis complete."));
            BtnAnalyzeSpace.IsEnabled = true;
        }
    }

    private async void BtnFindDupes_Click(object sender, RoutedEventArgs e)
    {
        BtnFindDupes.IsEnabled = false;
        _main.SetBusy(true, LocalizationService.T("Yinelenen dosyalar taranıyor...", "Scanning duplicates..."));
        try
        {
            _dupes = await _main.Context.DiskSpace.FindDuplicatesAsync(TxtDupePath.Text.Trim());
            GridDupes.ItemsSource = _dupes;
            StudioLogService.Info("Duplicates", $"Found {_dupes.Count} duplicate entries.");
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "WinCore Studio"); }
        finally
        {
            _main.SetBusy(false, LocalizationService.Format("{0} yinelenen kayıt bulundu.", "{0} duplicate entries found.", _dupes.Count));
            BtnFindDupes.IsEnabled = true;
        }
    }

    private void BtnDeleteDupes_Click(object sender, RoutedEventArgs e)
    {
        var selected = _dupes.Where(d => d.IsSelected && File.Exists(d.FullPath)).ToList();
        if (selected.Count == 0) return;

        var ask = MessageBox.Show(
            LocalizationService.Format("{0} dosya karantinaya yedeklenip silinsin mi?", "Back up to quarantine and delete {0} files?", selected.Count),
            "WinCore Studio", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (ask != MessageBoxResult.Yes) return;

        var leftovers = selected.Select(d => new LeftoverItem
        {
            Category = LeftoverCategory.File,
            Path = d.FullPath,
            SizeBytes = d.SizeBytes,
            IsSelected = true
        }).ToList();

        var session = _main.Context.Quarantine.CreateSession("DuplicateCleanup", leftovers);
        int deleted = 0;
        foreach (var d in selected)
        {
            try { File.Delete(d.FullPath); deleted++; } catch { }
        }
        _dupes.RemoveAll(d => d.IsSelected && !File.Exists(d.FullPath));
        GridDupes.ItemsSource = null;
        GridDupes.ItemsSource = _dupes;
        MessageBox.Show(
            LocalizationService.Format("{0} dosya silindi (Karantina: {1}).", "{0} file(s) deleted (Quarantine: {1}).", deleted, session.SessionId),
            "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnCheckLock_Click(object sender, RoutedEventArgs e)
    {
        var procs = _main.Context.FileUtilities.GetLockingProcesses(TxtLockPath.Text.Trim());
        TxtLockResult.Text = procs.Count == 0
            ? LocalizationService.T("Bu dosyayı kilitleyen çalışan işlem bulunamadı.", "No active process is locking this file.")
            : string.Join(", ", procs.Select(p => $"{p.AppName} (PID {p.Pid})"));
    }

    private async void BtnChkdsk_Click(object sender, RoutedEventArgs e)
    {
        if (!_main.EnsureAdminOrPrompt()) return;
        _main.SetBusy(true, "chkdsk /scan...");
        try
        {
            var res = await _main.Context.SystemManagers.RunDiskCheckReadOnlyAsync(TxtDriveLetter.Text);
            TxtDiskOpOut.Text = string.IsNullOrWhiteSpace(res.StandardOutput) ? res.StandardError : res.StandardOutput;
        }
        finally { _main.SetBusy(false, LocalizationService.T("Hazır.", "Ready.")); }
    }

    private async void BtnDefragAnalyze_Click(object sender, RoutedEventArgs e)
    {
        if (!_main.EnsureAdminOrPrompt()) return;
        _main.SetBusy(true, "defrag /A...");
        try
        {
            var res = await _main.Context.SystemManagers.RunDriveOptimizeAsync(TxtDriveLetter.Text, analyzeOnly: true);
            TxtDiskOpOut.Text = string.IsNullOrWhiteSpace(res.StandardOutput) ? res.StandardError : res.StandardOutput;
        }
        finally { _main.SetBusy(false, LocalizationService.T("Hazır.", "Ready.")); }
    }

    private async void BtnDefragOpt_Click(object sender, RoutedEventArgs e)
    {
        if (!_main.EnsureAdminOrPrompt()) return;
        _main.SetBusy(true, "defrag /O...");
        try
        {
            var res = await _main.Context.SystemManagers.RunDriveOptimizeAsync(TxtDriveLetter.Text, analyzeOnly: false);
            TxtDiskOpOut.Text = string.IsNullOrWhiteSpace(res.StandardOutput) ? res.StandardError : res.StandardOutput;
        }
        finally { _main.SetBusy(false, LocalizationService.T("Hazır.", "Ready.")); }
    }

    private async void BtnWipeFree_Click(object sender, RoutedEventArgs e)
    {
        var ask = MessageBox.Show(
            LocalizationService.T(
                "DİKKAT: SSD sürücülerde boş alan silme ömrü azaltabilir. Devam etmek istiyor musunuz?",
                "WARNING: Free space wiping may reduce SSD lifespan. Continue?"),
            "WinCore Studio", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (ask != MessageBoxResult.Yes) return;

        BtnWipeFree.IsEnabled = false;
        PrgWipe.Visibility = Visibility.Visible;
        try
        {
            var prog = new Progress<double>(p => PrgWipe.Value = p);
            var (ok, msg) = await _main.Context.FileUtilities.WipeFreeSpaceAsync(TxtDriveLetter.Text.Trim(), 1, prog, CancellationToken.None);
            TxtDiskOpOut.Text = msg;
            if (!ok) MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            PrgWipe.Visibility = Visibility.Collapsed;
            BtnWipeFree.IsEnabled = true;
        }
    }

    private async void BtnScanAds_Click(object sender, RoutedEventArgs e)
    {
        BtnScanAds.IsEnabled = false;
        _main.SetBusy(true, LocalizationService.T("ADS akışları taranıyor...", "Scanning ADS streams..."));
        try
        {
            GridAds.ItemsSource = await _main.Context.FileUtilities.ScanAdsAsync(TxtAdsPath.Text.Trim(), ChkHideZone.IsChecked == true);
        }
        finally
        {
            _main.SetBusy(false, LocalizationService.T("Hazır.", "Ready."));
            BtnScanAds.IsEnabled = true;
        }
    }

    private void BtnEncrypt_Click(object sender, RoutedEventArgs e)
    {
        var path = TxtCryptoPath.Text.Trim();
        var (ok, msg) = _main.Context.FileUtilities.EncryptFile(path, path + ".wcenc", PwdCrypto.Password);
        MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void BtnDecrypt_Click(object sender, RoutedEventArgs e)
    {
        var path = TxtCryptoPath.Text.Trim();
        var outPath = path.EndsWith(".wcenc", StringComparison.OrdinalIgnoreCase) ? path[..^6] : path + ".dec";
        var (ok, msg) = _main.Context.FileUtilities.DecryptFile(path, outPath, PwdCrypto.Password);
        MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void BtnSplit_Click(object sender, RoutedEventArgs e)
    {
        var (ok, msg) = _main.Context.FileUtilities.SplitFile(TxtCryptoPath.Text.Trim(), 50L * 1024 * 1024);
        MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void BtnJoin_Click(object sender, RoutedEventArgs e)
    {
        var path = TxtCryptoPath.Text.Trim();
        var outPath = path.EndsWith(".part001", StringComparison.OrdinalIgnoreCase) ? path[..^8] : path + ".joined";
        var (ok, msg) = _main.Context.FileUtilities.JoinFiles(path, outPath);
        MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }
}
