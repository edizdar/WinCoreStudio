using System.ComponentModel;
using System.Runtime.CompilerServices;
using WinCore.Shared;

namespace WinCore.Optimize.Models;

public abstract class NotifyBase : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class CatalogApp : NotifyBase
{
    private bool _isSelected;
    private bool _isInstalled;

    public string Id { get; init; } = string.Empty;
    public string FullKey => $"WPFInstall{Id}";
    public string Category { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Link { get; init; } = string.Empty;
    public string WingetId { get; init; } = string.Empty;
    public string ChocoId { get; init; } = string.Empty;
    public bool IsFoss { get; init; }
    public string IconPath { get; init; } = string.Empty;

    public bool IsSelected
    {
        get => _isSelected;
        set { if (_isSelected != value) { _isSelected = value; OnPropertyChanged(); } }
    }

    public bool IsInstalled
    {
        get => _isInstalled;
        set { if (_isInstalled != value) { _isInstalled = value; OnPropertyChanged(); } }
    }
}

public sealed class TweakRegistryEntry
{
    public string Path { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Type { get; init; } = "DWord";
    public string Value { get; init; } = string.Empty;
    public string OriginalValue { get; init; } = string.Empty;
    public string? DefaultState { get; init; }
}

public sealed class TweakServiceEntry
{
    public string Name { get; init; } = string.Empty;
    public string StartupType { get; init; } = string.Empty;
    public string OriginalType { get; init; } = string.Empty;
}

public sealed class TweakDefinition : NotifyBase
{
    private bool _isSelected;
    private bool _isApplied;

    public string Key { get; init; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string CategoryRaw { get; set; } = string.Empty;
    public string CategoryDisplay { get; set; } = string.Empty;
    public string Panel { get; init; } = "1";
    public string Type { get; init; } = "Checkbox"; // Checkbox | Toggle | Combobox | Button
    public string Link { get; init; } = string.Empty;
    public List<TweakRegistryEntry> Registry { get; init; } = [];
    public List<TweakServiceEntry> Services { get; init; } = [];
    public List<string> InvokeScripts { get; init; } = [];
    public List<string> UndoScripts { get; init; } = [];
    public List<string> ComboItems { get; set; } = [];

    public bool IsSelected
    {
        get => _isSelected;
        set { if (_isSelected != value) { _isSelected = value; OnPropertyChanged(); } }
    }

    public bool IsApplied
    {
        get => _isApplied;
        set { if (_isApplied != value) { _isApplied = value; OnPropertyChanged(); OnPropertyChanged(nameof(StatusBadgeText)); } }
    }

    public string StatusBadgeText => IsApplied
        ? LocalizationService.T("✓ Uygulu", "✓ Applied")
        : string.Empty;
}

public sealed class WindowsFeatureItem : NotifyBase
{
    private bool _isSelected;
    private bool _isEnabled;

    public string Key { get; init; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string CategoryDisplay { get; set; } = string.Empty;
    public string Type { get; init; } = "Checkbox"; // Checkbox | Button
    public List<string> Features { get; init; } = [];
    public List<string> InvokeScripts { get; init; } = [];
    public string FunctionName { get; init; } = string.Empty;

    public bool IsSelected
    {
        get => _isSelected;
        set { if (_isSelected != value) { _isSelected = value; OnPropertyChanged(); } }
    }

    public bool IsEnabled
    {
        get => _isEnabled;
        set { if (_isEnabled != value) { _isEnabled = value; OnPropertyChanged(); } }
    }
}

public sealed class AppxCatalogItem : NotifyBase
{
    private bool _isSelected;
    private bool _isInstalled;

    public string Key { get; init; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string PackageId { get; init; } = string.Empty;
    public string StoreId { get; init; } = string.Empty;

    public bool IsSelected
    {
        get => _isSelected;
        set { if (_isSelected != value) { _isSelected = value; OnPropertyChanged(); } }
    }

    public bool IsInstalled
    {
        get => _isInstalled;
        set { if (_isInstalled != value) { _isInstalled = value; OnPropertyChanged(); } }
    }
}

public sealed class DnsProviderInfo : NotifyBase
{
    private long? _latencyMs;

    public string Key { get; init; } = string.Empty;
    public string DisplayName => Key.Replace('_', ' ');
    public string Primary { get; init; } = string.Empty;
    public string Secondary { get; init; } = string.Empty;
    public string Primary6 { get; init; } = string.Empty;
    public string Secondary6 { get; init; } = string.Empty;
    public string DohTemplate { get; init; } = string.Empty;
    public bool BenchmarkEligible { get; init; }

    public long? LatencyMs
    {
        get => _latencyMs;
        set { if (_latencyMs != value) { _latencyMs = value; OnPropertyChanged(); OnPropertyChanged(nameof(LatencyText)); } }
    }

    public string LatencyText => LatencyMs.HasValue ? $"{LatencyMs.Value} ms" : "—";
}

public sealed class DriveHealthInfo
{
    public string Name { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public long TotalBytes { get; init; }
    public long FreeBytes { get; init; }
    public long UsedBytes => Math.Max(0, TotalBytes - FreeBytes);
    public double UsedPercent => TotalBytes > 0 ? Math.Round(100.0 * UsedBytes / TotalBytes, 1) : 0;
    public string SummaryText =>
        $"{ByteFormatter.FormatBytes(UsedBytes)} / {ByteFormatter.FormatBytes(TotalBytes)} ({UsedPercent:0}% · {LocalizationService.T("Boş", "Free")}: {ByteFormatter.FormatBytes(FreeBytes)})";
}

public sealed class PhysicalDiskSmartInfo
{
    public string Model { get; init; } = string.Empty;
    public string MediaType { get; init; } = string.Empty;
    public string BusType { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public string HealthStatus { get; init; } = "Healthy";
    public int? TemperatureC { get; init; }
    public int? WearPercent { get; init; }

    public string SizeText => ByteFormatter.FormatBytes(SizeBytes);
    public string TempText => TemperatureC.HasValue && TemperatureC.Value > 0 ? $"{TemperatureC}°C" : "—";
    public string WearText => WearPercent.HasValue ? $"{WearPercent}%" : "—";
}

public sealed class HardwareSummary
{
    public string OsName { get; init; } = string.Empty;
    public string OsBuild { get; init; } = string.Empty;
    public string UptimeText { get; init; } = string.Empty;
    public string CpuName { get; init; } = string.Empty;
    public int CpuCores { get; init; }
    public int CpuThreads { get; init; }
    public int CpuLoadPercent { get; init; }
    public long TotalRamBytes { get; init; }
    public long AvailableRamBytes { get; init; }
    public long UsedRamBytes => Math.Max(0, TotalRamBytes - AvailableRamBytes);
    public double RamUsedPercent => TotalRamBytes > 0 ? Math.Round(100.0 * UsedRamBytes / TotalRamBytes, 1) : 0;
    public string GpuName { get; init; } = string.Empty;
    public string GpuDriverVersion { get; init; } = string.Empty;
    public string Motherboard { get; init; } = string.Empty;
    public string BiosInfo { get; init; } = string.Empty;
    public string SecurityStatus { get; init; } = string.Empty;
    public string LicenseStatus { get; init; } = string.Empty;
    public bool HasBattery { get; init; }
    public int BatteryChargePercent { get; init; }
    public int? BatteryHealthPercent { get; init; }
    public int? BatteryCycleCount { get; init; }
    public string BatteryStatusText { get; init; } = string.Empty;
    public List<DriveHealthInfo> Drives { get; init; } = [];
    public List<PhysicalDiskSmartInfo> PhysicalDisks { get; init; } = [];

    public string RamSummary =>
        $"{ByteFormatter.FormatBytes(UsedRamBytes)} / {ByteFormatter.FormatBytes(TotalRamBytes)} ({RamUsedPercent:0}%)";
}

public sealed class PerformanceSwitchItem : NotifyBase
{
    private bool _isEnabled;

    public string Id { get; init; } = string.Empty;
    public string TitleTr { get; init; } = string.Empty;
    public string TitleEn { get; init; } = string.Empty;
    public string DescriptionTr { get; init; } = string.Empty;
    public string DescriptionEn { get; init; } = string.Empty;
    public string Group { get; init; } = "Boost"; // Boost | QuickSetting

    public string Title => LocalizationService.IsTurkish ? TitleTr : TitleEn;
    public string Description => LocalizationService.IsTurkish ? DescriptionTr : DescriptionEn;

    public bool IsEnabled
    {
        get => _isEnabled;
        set { if (_isEnabled != value) { _isEnabled = value; OnPropertyChanged(); } }
    }
}

public sealed class PowerPlanItem
{
    public string Guid { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public string Display => IsActive ? $"★ {Name}" : Name;
    public override string ToString() => Display;
}

public sealed class MyAppRepoItem
{
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string RepoUrl { get; init; } = string.Empty;
    public string LatestTag { get; init; } = string.Empty;
    public string Platform { get; init; } = "Windows"; // Windows | Android | Other
    public string PreferredAssetName { get; init; } = string.Empty;
    public string PreferredAssetUrl { get; init; } = string.Empty;
    public bool HasDownload => !string.IsNullOrWhiteSpace(PreferredAssetUrl);
}

public sealed class Win11EditionInfo
{
    public int Index { get; init; }
    public string Name { get; init; } = string.Empty;
    public string EditionId { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public string Display => $"[{Index}] {Name} ({ByteFormatter.FormatBytes(SizeBytes)})";
    public override string ToString() => Display;
}

public sealed class UsbDiskInfo
{
    public int DiskNumber { get; init; }
    public string FriendlyName { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public string Display => $"Disk {DiskNumber}: {FriendlyName} ({ByteFormatter.FormatBytes(SizeBytes)})";
    public override string ToString() => Display;
}

public sealed class Win11IsoBuildOptions
{
    public string SourceIsoPath { get; init; } = string.Empty;
    public int EditionIndex { get; init; } = 1;
    public bool BypassRequirements { get; init; } = true;
    public bool DebloatApps { get; init; } = true;
    public bool PrivacyTelemetry { get; init; } = true;
    public bool InjectHostDrivers { get; init; }
    public string LocalAccountName { get; init; } = string.Empty;
}

public sealed class WindowsServiceItem
{
    public string Name { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string StartType { get; set; } = string.Empty;
    public string Description { get; init; } = string.Empty;
}
