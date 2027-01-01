using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using WinCore.Shared;
using WinCore.Tools;

namespace WinCore.App.Views;

public partial class HardwareDeepView : UserControl, IStudioView
{
    private readonly MainWindow _main;
    private DeepHardwareSnapshot? _snapshot;
    private bool _loadedOnce;

    public HardwareDeepView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
    }

    public void ApplyLocalization()
    {
        TxtTitle.Text = LocalizationService.T("Derin Donanım & Sensörler", "Deep Hardware & Sensors");
        TxtSub.Text = LocalizationService.T(
            "PC Internals düzeyinde Sistem, CPU komut setleri, RAM modül, GPU, Disk ömür/sıcaklık ve HTML rapor",
            "PC Internals-level System, CPU extensions, RAM modules, GPU, Disk wear/temp & HTML report");
        ChkThermal.Content = LocalizationService.T("ACPI Sıcaklık", "ACPI Thermal");
        BtnRefresh.Content = LocalizationService.T("Yenile", "Refresh");
        BtnExportHtml.Content = LocalizationService.T("HTML Rapor", "HTML Report");
        TabSysCpu.Header = LocalizationService.T("Sistem & CPU", "System & CPU");
        TabRamGpu.Header = LocalizationService.T("RAM & GPU", "RAM & GPU");
        TabDiskSensors.Header = LocalizationService.T("Disk Ömür & Sıcaklık", "Disk Wear & Temp");
        ColSysK.Header = LocalizationService.T("Alan", "Field");
        ColSysV.Header = LocalizationService.T("Değer", "Value");
        ColCpuK.Header = LocalizationService.T("CPU Alanı", "CPU Field");
        ColCpuV.Header = LocalizationService.T("Değer", "Value");
        RenderSensors();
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
        BtnRefresh.IsEnabled = false;
        _main.SetBusy(true, LocalizationService.T("Derin donanım bilgileri toplanıyor...", "Collecting deep hardware info..."));
        try
        {
            _snapshot = await _main.Context.HardwareDeep.CaptureAsync(includeThermalZones: ChkThermal.IsChecked == true);
            GridSystem.ItemsSource = _snapshot.SystemInfo.ToList();
            GridCpu.ItemsSource = _snapshot.CpuInfo.ToList();
            GridRam.ItemsSource = _snapshot.RamModules;
            GridGpu.ItemsSource = _snapshot.Gpus;
            GridDisks.ItemsSource = _snapshot.Disks;
            TxtPagefile.Text = _snapshot.Pagefiles.Count > 0
                ? LocalizationService.T("Sanal Bellek (Pagefile): ", "Pagefile: ") +
                  string.Join(" | ", _snapshot.Pagefiles.Select(p => $"{p.Name} ({p.CurrentUsageText} / {p.AllocatedText})"))
                : LocalizationService.T("Sanal Bellek bilgisi yok.", "No pagefile info.");
            RenderSensors();
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("HardwareDeep", ex.Message);
        }
        finally
        {
            _main.SetBusy(false, LocalizationService.T("Donanım raporu hazır.", "Hardware report ready."));
            BtnRefresh.IsEnabled = true;
        }
    }

    private void RenderSensors()
    {
        if (_snapshot is null || GridSensors is null) return;
        bool f = ChkFahrenheit.IsChecked == true;
        GridSensors.ItemsSource = _snapshot.Sensors
            .Select(s => new { s.Category, s.Name, Value = s.DisplayValue(f) })
            .ToList();
    }

    private void Unit_Changed(object sender, RoutedEventArgs e) => RenderSensors();

    private async void BtnRefresh_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    private void BtnExportHtml_Click(object sender, RoutedEventArgs e)
    {
        if (_snapshot is null)
        {
            MessageBox.Show(LocalizationService.T("Önce yenileyip verileri yükleyin.", "Refresh first to load hardware data."), "WinCore Studio");
            return;
        }

        var dlg = new SaveFileDialog { Filter = "HTML (*.html)|*.html", FileName = "wincore-system-report.html" };
        if (dlg.ShowDialog() == true)
        {
            _main.Context.HardwareDeep.ExportHtmlReport(_snapshot, dlg.FileName);
            try { Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true }); } catch { }
            StudioLogService.Success("HardwareDeep", $"HTML report saved: {dlg.FileName}");
        }
    }
}
