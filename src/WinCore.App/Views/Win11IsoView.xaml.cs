using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using WinCore.Optimize.Models;
using WinCore.Shared;

namespace WinCore.App.Views;

public partial class Win11IsoView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private string _preparedIsoContentsDir = string.Empty;

    public Win11IsoView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Win11 Özel ISO / USB Oluşturucu", "Win11 Custom ISO / USB Creator");
        TxtSub.Text = LocalizationService.T(
            "Resmi Windows 11 ISO'sundan bloatware'siz, TPM/Microsoft hesabı engelsiz özel kurulum ISO'su veya format USB'si hazırlayın",
            "Build a debloated, TPM/MS-Account-bypassed custom Windows 11 ISO or bootable USB from an official ISO");
        LblStep1.Text = LocalizationService.T("Adım 1 — Resmi Windows 11 ISO Dosyasını Seçin ve Doğrulayın", "Step 1 — Select & Verify Official Windows 11 ISO");
        BtnBrowseIso.Content = LocalizationService.T("Gözat...", "Browse...");
        BtnInspectIso.Content = LocalizationService.T("ISO'yu Doğrula", "Verify ISO");
        LblEdition.Text = LocalizationService.T("Windows 11 Sürümü:", "Windows 11 Edition:");
        LblStep2.Text = LocalizationService.T("Adım 2 — Özelleştirme Seçenekleri ve Hazırlama", "Step 2 — Customization & Preparation");
        ChkBypass.Content = LocalizationService.T("TPM / Secure Boot / RAM / Microsoft Hesabı engelini kaldır", "Bypass TPM / Secure Boot / RAM / MS Account");
        ChkDebloat.Content = LocalizationService.T("Yerleşik bloatware uygulamalarını temizle", "Remove built-in bloatware apps");
        ChkPrivacy.Content = LocalizationService.T("Telemetri & gizlilik ayarlarını uygula", "Apply privacy & telemetry hardening");
        ChkDrivers.Content = LocalizationService.T("Bu bilgisayarın sürücülerini ISO'ya enjekte et (DISM)", "Inject current host drivers into ISO (DISM)");
        BtnPrepareIso.Content = LocalizationService.T("Çalışma Klasörünü Hazırla", "Prepare Working Directory");
        LblStep3.Text = LocalizationService.T("Adım 3 — Önyüklenebilir ISO Dışa Aktar veya Format USB'si Yaz", "Step 3 — Export Bootable ISO or Write USB");
        LblBuildIso.Text = LocalizationService.T("Özel ISO Oluştur (BIOS + UEFI)", "Build Custom ISO (BIOS + UEFI)");
        BtnBuildIso.Content = LocalizationService.T("ISO Dosyası Oluştur", "Build Bootable ISO");
        LblWriteUsb.Text = LocalizationService.T("Önyüklenebilir USB Hazırla (GPT / FAT32)", "Write Bootable USB (GPT / FAT32)");
        BtnRefreshUsb.Content = LocalizationService.T("Tara", "Scan");
        BtnWriteUsb.Content = LocalizationService.T("USB'ye Yaz (Tüm Verileri Siler!)", "Write to USB (Erases Disk!)");
    }

    public Task OnNavigatedToAsync() => Task.CompletedTask;

    private void BtnBrowseIso_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "ISO Images (*.iso)|*.iso" };
        if (dlg.ShowDialog() == true) TxtIsoPath.Text = dlg.FileName;
    }

    private async void BtnInspectIso_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtIsoPath.Text)) return;
        _main.SetBusy(true, LocalizationService.T("ISO inceleniyor...", "Inspecting ISO..."));
        var (ok, eds, err) = await _main.Context.IsoCreator.InspectIsoAsync(TxtIsoPath.Text);
        _main.SetBusy(false, ok ? LocalizationService.T("ISO doğrulandı.", "ISO verified.") : err);
        if (!ok)
        {
            MessageBox.Show(err, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        CmbEdition.ItemsSource = eds;
        CmbEdition.SelectedItem = eds.FirstOrDefault(x => x.Name.Contains("Pro", StringComparison.OrdinalIgnoreCase)) ?? eds.First();
    }

    private async void BtnPrepareIso_Click(object sender, RoutedEventArgs e)
    {
        if (!_main.EnsureAdminOrPrompt()) return;
        if (CmbEdition.SelectedItem is not Win11EditionInfo ed)
        {
            MessageBox.Show(LocalizationService.T("Lütfen önce ISO'yu doğrulayıp bir sürüm seçin.", "Please verify the ISO and select an edition first."),
                "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _main.SetBusy(true, LocalizationService.T("ISO çalışma klasörü hazırlanıyor...", "Preparing ISO working directory..."));
        var opts = new Win11IsoBuildOptions
        {
            SourceIsoPath = TxtIsoPath.Text,
            EditionIndex = ed.Index,
            BypassRequirements = ChkBypass.IsChecked == true,
            DebloatApps = ChkDebloat.IsChecked == true,
            PrivacyTelemetry = ChkPrivacy.IsChecked == true,
            InjectHostDrivers = ChkDrivers.IsChecked == true
        };
        var progress = new Progress<string>(l => StudioLogService.Info("ISO", l));
        var (ok, _, contentsOrErr) = await _main.Context.IsoCreator.PrepareWorkingDirectoryAsync(opts, progress);
        _main.SetBusy(false, ok ? LocalizationService.T("Hazır.", "Ready.") : contentsOrErr);

        if (ok)
        {
            _preparedIsoContentsDir = contentsOrErr;
            TxtWorkDirStatus.Text = $"✓ {_preparedIsoContentsDir}";
            BtnBuildIso.IsEnabled = true;
            BtnWriteUsb.IsEnabled = true;
        }
        else
        {
            MessageBox.Show(contentsOrErr, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void BtnBuildIso_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_preparedIsoContentsDir)) return;
        var dlg = new SaveFileDialog { Filter = "ISO Image (*.iso)|*.iso", FileName = "WinCore_Win11_Custom.iso" };
        if (dlg.ShowDialog() != true) return;

        _main.SetBusy(true, LocalizationService.T("Önyüklenebilir ISO derleniyor...", "Building bootable ISO..."));
        var progress = new Progress<string>(l => StudioLogService.Info("ISO", l));
        var res = await _main.Context.IsoCreator.BuildBootableIsoAsync(_preparedIsoContentsDir, dlg.FileName, progress);
        _main.SetBusy(false, res.Success ? LocalizationService.T("ISO oluşturuldu.", "ISO created.") : res.StandardError);
        MessageBox.Show(res.Success ? $"ISO oluşturuldu: {dlg.FileName}" : res.StandardError,
            "WinCore Studio", MessageBoxButton.OK, res.Success ? MessageBoxImage.Information : MessageBoxImage.Error);
    }

    private async void BtnRefreshUsb_Click(object sender, RoutedEventArgs e)
    {
        var disks = await _main.Context.IsoCreator.ListUsbDisksAsync();
        CmbUsbDisk.ItemsSource = disks;
        if (disks.Count > 0) CmbUsbDisk.SelectedIndex = 0;
    }

    private async void BtnWriteUsb_Click(object sender, RoutedEventArgs e)
    {
        if (!_main.EnsureAdminOrPrompt()) return;
        if (string.IsNullOrWhiteSpace(_preparedIsoContentsDir) || CmbUsbDisk.SelectedItem is not UsbDiskInfo disk) return;

        var ask = MessageBox.Show(
            LocalizationService.Format(
                "DİKKAT! '{0}' üzerindeki TÜM VERİLER SİLİNECEK ve Windows 11 kurulum USB'si yazılacaktır. Devam etmek istiyor musunuz?",
                "WARNING! ALL DATA on '{0}' will be ERASED to create a bootable Windows 11 USB. Continue?",
                disk.Display),
            "WinCore Studio", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (ask != MessageBoxResult.Yes) return;

        _main.SetBusy(true, LocalizationService.T("USB hazırlanıyor...", "Writing bootable USB..."));
        var progress = new Progress<string>(l => StudioLogService.Info("ISO-USB", l));
        var res = await _main.Context.IsoCreator.WriteBootableUsbAsync(_preparedIsoContentsDir, disk.DiskNumber, progress);
        _main.SetBusy(false, res.Success ? LocalizationService.T("USB hazır!", "USB ready!") : res.StandardError);
        MessageBox.Show(res.Success ? res.StandardOutput : res.StandardError,
            "WinCore Studio", MessageBoxButton.OK, res.Success ? MessageBoxImage.Information : MessageBoxImage.Error);
    }
}
