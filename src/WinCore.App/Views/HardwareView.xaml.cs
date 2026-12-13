using System.Windows;
using System.Windows.Controls;
using WinCore.Shared;

namespace WinCore.App.Views;

public partial class HardwareView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private bool _loadedOnce;

    public HardwareView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Donanım & Sistem Sağlığı", "Hardware & System Health");
        TxtSub.Text = LocalizationService.T(
            "Canlı OS, CPU, RAM, GPU, Pil Sağlığı, BIOS/TPM/Lisans ve S.M.A.R.T. disk durumu",
            "Live OS, CPU, RAM, GPU, Battery Health, BIOS/TPM/License, and S.M.A.R.T. disk status");
        BtnRefresh.Content = LocalizationService.T("Yenile", "Refresh");
        BtnBatteryReport.Content = LocalizationService.T("HTML Pil Raporu", "HTML Battery Report");
        LblOs.Text = LocalizationService.T("İşletim Sistemi", "Operating System");
        LblCpu.Text = LocalizationService.T("İşlemci (CPU)", "Processor (CPU)");
        LblRam.Text = LocalizationService.T("Bellek (RAM)", "Memory (RAM)");
        LblGpu.Text = LocalizationService.T("Ekran Kartı (GPU)", "Graphics (GPU)");
        LblBatteryCard.Text = LocalizationService.T("Pil Sağlığı ve Güç Durumu", "Battery Health & Power");
        LblBiosCard.Text = LocalizationService.T("Sistem Kimliği, BIOS ve Lisans", "System Identity, BIOS & License");
        LblBoard.Text = LocalizationService.T("Anakart:", "Motherboard:");
        LblBios.Text = "BIOS / UEFI:";
        LblSec.Text = LocalizationService.T("Güvenlik:", "Security:");
        LblLic.Text = LocalizationService.T("Windows Lisansı:", "Windows License:");
        LblDrivesCard.Text = LocalizationService.T("Mantıksal Sürücüler", "Logical Drives");
        LblSmartCard.Text = LocalizationService.T("Fiziksel Disk S.M.A.R.T. Sağlığı", "Physical Disk S.M.A.R.T. Health");

        ColModel.Header = LocalizationService.T("Model", "Model");
        ColMedia.Header = LocalizationService.T("Tür", "Media");
        ColBus.Header = LocalizationService.T("Arayüz", "Bus");
        ColSize.Header = LocalizationService.T("Boyut", "Size");
        ColHealth.Header = LocalizationService.T("Durum", "Health");
        ColTemp.Header = LocalizationService.T("Sıcaklık", "Temp");
        ColWear.Header = LocalizationService.T("Aşınma", "Wear");
    }

    public async Task OnNavigatedToAsync()
    {
        if (!_loadedOnce)
        {
            _loadedOnce = true;
            await RefreshAsync();
        }
    }

    private async Task RefreshAsync()
    {
        _main.SetBusy(true, LocalizationService.T("Donanım bilgileri okunuyor...", "Reading hardware telemetry..."));
        try
        {
            var hw = await _main.Context.Hardware.CollectAsync();
            ValOs.Text = $"{hw.OsName} ({hw.OsBuild})";
            ValUptime.Text = $"{LocalizationService.T("Çalışma süresi", "Uptime")}: {hw.UptimeText}";
            ValCpu.Text = hw.CpuName;
            ValCpuMeta.Text = $"{hw.CpuCores}C / {hw.CpuThreads}T · {LocalizationService.T("Yük", "Load")}: {hw.CpuLoadPercent}%";
            ValRam.Text = hw.RamSummary;
            BarRam.Value = hw.RamUsedPercent;
            ValGpu.Text = hw.GpuName;
            ValGpuDriver.Text = $"{LocalizationService.T("Sürücü", "Driver")}: {hw.GpuDriverVersion}";
            ValBattery.Text = hw.BatteryStatusText;
            ValBoard.Text = hw.Motherboard;
            ValBios.Text = hw.BiosInfo;
            ValSec.Text = hw.SecurityStatus;
            ValLic.Text = hw.LicenseStatus;
            ListDrives.ItemsSource = hw.Drives;
            GridSmart.ItemsSource = hw.PhysicalDisks;
        }
        finally
        {
            _main.SetBusy(false, LocalizationService.T("Donanım özeti güncel.", "Hardware telemetry up to date."));
        }
    }

    private async void BtnRefresh_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    private async void BtnBatteryReport_Click(object sender, RoutedEventArgs e)
    {
        var (ok, msg) = await _main.Context.Hardware.GenerateAndOpenBatteryReportAsync();
        if (!ok) MessageBox.Show(msg, "WinCore Studio", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
