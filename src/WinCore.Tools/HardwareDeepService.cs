using System.Runtime.Intrinsics.X86;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using WinCore.Shared;

namespace WinCore.Tools;

public sealed class DeepHardwareSnapshot
{
    public DateTime CapturedAt { get; set; } = DateTime.Now;
    public Dictionary<string, string> SystemInfo { get; set; } = new();
    public Dictionary<string, string> CpuInfo { get; set; } = new();
    public List<RamModuleInfo> RamModules { get; set; } = [];
    public List<PagefileInfo> Pagefiles { get; set; } = [];
    public List<GpuDeepInfo> Gpus { get; set; } = [];
    public List<DiskDeepInfo> Disks { get; set; } = [];
    public List<SensorReading> Sensors { get; set; } = [];
    public string CpuExtensions { get; set; } = string.Empty;
}

public sealed class RamModuleInfo
{
    public string Slot { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public string PartNumber { get; set; } = string.Empty;
    public string CapacityText { get; set; } = string.Empty;
    public string SpeedText { get; set; } = string.Empty;
    public string MemoryType { get; set; } = string.Empty;
}

public sealed class PagefileInfo
{
    public string Name { get; set; } = string.Empty;
    public string AllocatedText { get; set; } = string.Empty;
    public string CurrentUsageText { get; set; } = string.Empty;
}

public sealed class GpuDeepInfo
{
    public string Name { get; set; } = string.Empty;
    public string DriverVersion { get; set; } = string.Empty;
    public string VramText { get; set; } = string.Empty;
    public string PciLocation { get; set; } = string.Empty;
    public string VideoProcessor { get; set; } = string.Empty;
    public string Resolution { get; set; } = string.Empty;
}

public sealed class DiskDeepInfo
{
    public string Model { get; set; } = string.Empty;
    public string MediaType { get; set; } = string.Empty;
    public string BusType { get; set; } = string.Empty;
    public string Serial { get; set; } = string.Empty;
    public string Firmware { get; set; } = string.Empty;
    public string HealthStatus { get; set; } = string.Empty;
    public string SizeText { get; set; } = string.Empty;
    public string TemperatureC { get; set; } = "-";
    public string PowerOnHours { get; set; } = "-";
    public string ReadErrors { get; set; } = "-";
    public string WearPercent { get; set; } = "-";
}

public sealed class SensorReading
{
    public string Category { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public double ValueCelsius { get; set; }
    public string DisplayValue(bool fahrenheit) =>
        fahrenheit ? $"{ValueCelsius * 9 / 5 + 32:F1} °F" : $"{ValueCelsius:F1} °C";
}

public sealed class HardwareDeepService
{
    public static string DetectCpuInstructionSets()
    {
        var list = new List<string>();
        if (Sse.IsSupported) list.Add("SSE");
        if (Sse2.IsSupported) list.Add("SSE2");
        if (Sse3.IsSupported) list.Add("SSE3");
        if (Ssse3.IsSupported) list.Add("SSSE3");
        if (Sse41.IsSupported) list.Add("SSE4.1");
        if (Sse42.IsSupported) list.Add("SSE4.2");
        if (Avx.IsSupported) list.Add("AVX");
        if (Avx2.IsSupported) list.Add("AVX2");
        if (Fma.IsSupported) list.Add("FMA");
        if (Aes.IsSupported) list.Add("AES-NI");
        if (Bmi1.IsSupported) list.Add("BMI1");
        if (Bmi2.IsSupported) list.Add("BMI2");
        if (Popcnt.IsSupported) list.Add("POPCNT");
        return list.Count > 0 ? string.Join(", ", list) : Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE") ?? "N/A";
    }

    public async Task<DeepHardwareSnapshot> CaptureAsync(bool includeThermalZones = false, CancellationToken ct = default)
    {
        var snap = new DeepHardwareSnapshot
        {
            CapturedAt = DateTime.Now,
            CpuExtensions = DetectCpuInstructionSets()
        };

        // Fast registry OS details (no driver required)
        try
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var cv = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", false);
            if (cv is not null)
            {
                var rawProduct = cv.GetValue("ProductName")?.ToString() ?? Environment.OSVersion.VersionString;
                var buildStr = cv.GetValue("CurrentBuild")?.ToString() ?? "";
                if (int.TryParse(buildStr, out var buildNum) && buildNum >= 22000 && rawProduct.Contains("Windows 10", StringComparison.OrdinalIgnoreCase))
                    rawProduct = rawProduct.Replace("Windows 10", "Windows 11", StringComparison.OrdinalIgnoreCase);

                snap.SystemInfo[LocalizationService.T("İşletim Sistemi", "OS Name")] = rawProduct;
                snap.SystemInfo[LocalizationService.T("Sürüm / DisplayVersion", "Display Version")] = cv.GetValue("DisplayVersion")?.ToString() ?? cv.GetValue("ReleaseId")?.ToString() ?? "-";
                snap.SystemInfo[LocalizationService.T("Derleme (Build)", "Build")] = $"{buildStr}.{cv.GetValue("UBR")}";
                snap.SystemInfo[LocalizationService.T("Kurulum Türü", "Installation Type")] = cv.GetValue("InstallationType")?.ToString() ?? "-";
                snap.SystemInfo[LocalizationService.T("Kayıtlı Kullanıcı", "Registered Owner")] = cv.GetValue("RegisteredOwner")?.ToString() ?? "-";
                snap.SystemInfo[LocalizationService.T("Kayıtlı Kuruluş", "Registered Org")] = cv.GetValue("RegisteredOrganization")?.ToString() ?? "-";
                snap.SystemInfo[LocalizationService.T("Ürün Kimliği (ProductId)", "Product ID")] = cv.GetValue("ProductId")?.ToString() ?? "-";
                if (cv.GetValue("InstallDate") is int epoch && epoch > 0)
                    snap.SystemInfo[LocalizationService.T("Kurulum Tarihi", "Install Date")] = DateTimeOffset.FromUnixTimeSeconds(epoch).LocalDateTime.ToString("yyyy-MM-dd HH:mm");
            }
            using var bios = hklm.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS", false);
            if (bios is not null)
            {
                snap.SystemInfo[LocalizationService.T("Anakart", "Mainboard")] = $"{bios.GetValue("BaseBoardManufacturer")} {bios.GetValue("BaseBoardProduct")}".Trim();
                snap.SystemInfo[LocalizationService.T("BIOS Sürümü / Tarihi", "BIOS Version / Date")] = $"{bios.GetValue("BIOSVersion")} ({bios.GetValue("BIOSReleaseDate")})".Trim();
            }
            using var sb = hklm.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State", false);
            if (sb?.GetValue("UEFISecureBootEnabled") is int sbVal)
                snap.SystemInfo[LocalizationService.T("Güvenli Önyükleme (Secure Boot)", "Secure Boot")] = sbVal == 1
                    ? LocalizationService.T("Etkin", "Enabled")
                    : LocalizationService.T("Devre Dışı", "Disabled");
        }
        catch { }

        snap.SystemInfo[LocalizationService.T("Bilgisayar Adı", "Machine Name")] = Environment.MachineName;
        snap.SystemInfo[LocalizationService.T("Son Önyükleme", "Last Boot")] = (DateTime.Now - TimeSpan.FromMilliseconds(Environment.TickCount64)).ToString("yyyy-MM-dd HH:mm");

        // PowerShell CIM query for CPU, RAM modules, Pagefiles, GPU, Disks + optional thermal zone
        var thermalCmd = includeThermalZones
            ? "$tz = @(Get-CimInstance -Namespace root/wmi -ClassName MSAcpi_ThermalZoneTemperature -ErrorAction SilentlyContinue | ForEach-Object { [pscustomobject]@{ Category='ACPI'; Name=$_.InstanceName; C=[math]::Round(($_.CurrentTemperature - 2732) / 10.0, 1) } })"
            : "$tz = @()";

        var script = $$"""
            $cpu = Get-CimInstance Win32_Processor -ErrorAction SilentlyContinue | Select-Object -First 1
            $ram = @(Get-CimInstance Win32_PhysicalMemory -ErrorAction SilentlyContinue | ForEach-Object {
                [pscustomobject]@{
                    Slot = "$($_.DeviceLocator)"
                    Manufacturer = "$($_.Manufacturer)"
                    PartNumber = "$($_.PartNumber)".Trim()
                    Capacity = [long]$_.Capacity
                    Speed = [int]$_.Speed
                    Type = [int]$_.SMBIOSMemoryType
                }
            })
            $pf = @(Get-CimInstance Win32_PageFileUsage -ErrorAction SilentlyContinue | ForEach-Object {
                [pscustomobject]@{ Name="$($_.Name)"; AllocMB=[int]$_.AllocatedBaseSize; UseMB=[int]$_.CurrentUsage }
            })
            $gpu = @(Get-CimInstance Win32_VideoController -ErrorAction SilentlyContinue | ForEach-Object {
                [pscustomobject]@{
                    Name = "$($_.Name)"
                    Driver = "$($_.DriverVersion)"
                    Vram = [long]$_.AdapterRAM
                    Pci = "$($_.PNPDeviceID)"
                    Proc = "$($_.VideoProcessor)"
                    Res = "$($_.CurrentHorizontalResolution)x$($_.CurrentVerticalResolution)"
                }
            })
            $disks = @(Get-PhysicalDisk -ErrorAction SilentlyContinue | ForEach-Object {
                $rc = $_ | Get-StorageReliabilityCounter -ErrorAction SilentlyContinue
                [pscustomobject]@{
                    Model = "$($_.FriendlyName)"
                    Media = "$($_.MediaType)"
                    Bus = "$($_.BusType)"
                    Serial = "$($_.SerialNumber)".Trim()
                    Fw = "$($_.FirmwareVersion)"
                    Health = "$($_.HealthStatus)"
                    Size = [long]$_.Size
                    Temp = if ($rc -and $rc.Temperature) { "$($rc.Temperature)" } else { "-" }
                    Hours = if ($rc -and $rc.PowerOnHours) { "$($rc.PowerOnHours)" } else { "-" }
                    ReadErr = if ($rc -and $null -ne $rc.ReadErrorsTotal) { "$($rc.ReadErrorsTotal)" } else { "-" }
                    Wear = if ($rc -and $null -ne $rc.Wear) { "$($rc.Wear)%" } else { "-" }
                }
            })
            {{thermalCmd}}
            [pscustomobject]@{
                CpuName = if ($cpu) { "$($cpu.Name)".Trim() } else { "" }
                CpuVendor = if ($cpu) { "$($cpu.Manufacturer)" } else { "" }
                CpuCores = if ($cpu) { "$($cpu.NumberOfCores)" } else { "" }
                CpuThreads = if ($cpu) { "$($cpu.NumberOfLogicalProcessors)" } else { "" }
                CpuMhz = if ($cpu) { "$($cpu.MaxClockSpeed) MHz" } else { "" }
                CpuL2 = if ($cpu) { "$($cpu.L2CacheSize) KB" } else { "" }
                CpuL3 = if ($cpu) { "$($cpu.L3CacheSize) KB" } else { "" }
                Ram = $ram
                Pagefiles = $pf
                Gpus = $gpu
                Disks = $disks
                Thermals = $tz
            } | ConvertTo-Json -Depth 5 -Compress
            """;

        var res = await PowerShellRunner.RunScriptAsync(script, 30_000, null, ct).ConfigureAwait(false);
        if (res.Success && !string.IsNullOrWhiteSpace(res.StandardOutput))
        {
            try
            {
                var idx = res.StandardOutput.IndexOf('{');
                if (idx >= 0)
                {
                    using var doc = JsonDocument.Parse(res.StandardOutput[idx..]);
                    var r = doc.RootElement;
                    snap.CpuInfo[LocalizationService.T("Model", "Model")] = GetStr(r, "CpuName");
                    snap.CpuInfo[LocalizationService.T("Üretici", "Vendor")] = GetStr(r, "CpuVendor");
                    snap.CpuInfo[LocalizationService.T("Çekirdek / İş Parçacığı", "Cores / Threads")] = $"{GetStr(r, "CpuCores")} / {GetStr(r, "CpuThreads")}";
                    snap.CpuInfo[LocalizationService.T("Maks. Saat Hızı", "Max Clock")] = GetStr(r, "CpuMhz");
                    snap.CpuInfo["L2 / L3 Cache"] = $"{GetStr(r, "CpuL2")} / {GetStr(r, "CpuL3")}";
                    snap.CpuInfo[LocalizationService.T("Komut Setleri", "Extensions")] = snap.CpuExtensions;

                    if (r.TryGetProperty("Ram", out var ramArr) && ramArr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var el in ramArr.EnumerateArray())
                        {
                            long cap = el.TryGetProperty("Capacity", out var c) && c.TryGetInt64(out var cv) ? cv : 0;
                            int spd = el.TryGetProperty("Speed", out var sp) && sp.TryGetInt32(out var sv) ? sv : 0;
                            int mt = el.TryGetProperty("Type", out var t) && t.TryGetInt32(out var tv) ? tv : 0;
                            snap.RamModules.Add(new RamModuleInfo
                            {
                                Slot = GetStr(el, "Slot"),
                                Manufacturer = GetStr(el, "Manufacturer"),
                                PartNumber = GetStr(el, "PartNumber"),
                                CapacityText = ByteFormatter.FormatBytes(cap),
                                SpeedText = spd > 0 ? $"{spd} MHz" : "-",
                                MemoryType = mt switch { 26 => "DDR4", 34 => "DDR5", 24 => "DDR3", _ => mt > 0 ? $"Type {mt}" : "-" }
                            });
                        }
                    }

                    if (r.TryGetProperty("Pagefiles", out var pfArr) && pfArr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var el in pfArr.EnumerateArray())
                        {
                            snap.Pagefiles.Add(new PagefileInfo
                            {
                                Name = GetStr(el, "Name"),
                                AllocatedText = $"{GetInt(el, "AllocMB")} MB",
                                CurrentUsageText = $"{GetInt(el, "UseMB")} MB"
                            });
                        }
                    }

                    if (r.TryGetProperty("Gpus", out var gpuArr) && gpuArr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var el in gpuArr.EnumerateArray())
                        {
                            long vram = el.TryGetProperty("Vram", out var v) && v.TryGetInt64(out var vv) ? vv : 0;
                            snap.Gpus.Add(new GpuDeepInfo
                            {
                                Name = GetStr(el, "Name"),
                                DriverVersion = GetStr(el, "Driver"),
                                VramText = vram > 0 ? ByteFormatter.FormatBytes(vram) : "-",
                                PciLocation = GetStr(el, "Pci"),
                                VideoProcessor = GetStr(el, "Proc"),
                                Resolution = GetStr(el, "Res")
                            });
                        }
                    }

                    if (r.TryGetProperty("Disks", out var diskArr) && diskArr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var el in diskArr.EnumerateArray())
                        {
                            long sz = el.TryGetProperty("Size", out var s) && s.TryGetInt64(out var sv) ? sv : 0;
                            var tempStr = GetStr(el, "Temp");
                            snap.Disks.Add(new DiskDeepInfo
                            {
                                Model = GetStr(el, "Model"),
                                MediaType = GetStr(el, "Media"),
                                BusType = GetStr(el, "Bus"),
                                Serial = GetStr(el, "Serial"),
                                Firmware = GetStr(el, "Fw"),
                                HealthStatus = GetStr(el, "Health"),
                                SizeText = ByteFormatter.FormatBytes(sz),
                                TemperatureC = tempStr,
                                PowerOnHours = GetStr(el, "Hours"),
                                ReadErrors = GetStr(el, "ReadErr"),
                                WearPercent = GetStr(el, "Wear")
                            });
                            if (double.TryParse(tempStr, out var dt) && dt > 0 && dt < 150)
                                snap.Sensors.Add(new SensorReading { Category = "Disk", Name = GetStr(el, "Model"), ValueCelsius = dt });
                        }
                    }

                    if (r.TryGetProperty("Thermals", out var tzArr) && tzArr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var el in tzArr.EnumerateArray())
                        {
                            double c = el.TryGetProperty("C", out var cv) && cv.TryGetDouble(out var d) ? d : 0;
                            if (c > 0 && c < 140)
                                snap.Sensors.Add(new SensorReading { Category = GetStr(el, "Category"), Name = GetStr(el, "Name"), ValueCelsius = c });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                StudioLogService.Warn("HardwareDeep", $"Parse error: {ex.Message}");
            }
        }

        return snap;
    }

    public string ExportHtmlReport(DeepHardwareSnapshot snap, string outputPath)
    {
        static string H(string? s) => System.Net.WebUtility.HtmlEncode(s ?? string.Empty);
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html lang=\"tr\"><head><meta charset=\"utf-8\">");
        sb.AppendLine("<title>WinCore Studio — System Report</title>");
        sb.AppendLine("<style>body{font-family:'Segoe UI',sans-serif;background:#0f172a;color:#e2e8f0;margin:24px;}h1{color:#38bdf8;}h2{border-bottom:1px solid #334155;padding-bottom:6px;margin-top:24px;color:#7dd3fc;}table{border-collapse:collapse;width:100%;margin-top:8px;}th,td{border:1px solid #334155;padding:8px 10px;text-align:left;font-size:13px;}th{background:#1e293b;}</style></head><body>");
        sb.AppendLine($"<h1>WinCore Studio — Sistem Raporu / System Report</h1><p>Tarih / Date: {snap.CapturedAt:yyyy-MM-dd HH:mm:ss} | v{UpdateCheckService.GetCurrentVersion()}</p>");

        AppendKvTable(sb, "Sistem / System", snap.SystemInfo);
        AppendKvTable(sb, "CPU", snap.CpuInfo);

        sb.AppendLine("<h2>RAM</h2><table><tr><th>Slot</th><th>Manufacturer</th><th>Part</th><th>Capacity</th><th>Speed</th><th>Type</th></tr>");
        foreach (var m in snap.RamModules)
            sb.AppendLine($"<tr><td>{H(m.Slot)}</td><td>{H(m.Manufacturer)}</td><td>{H(m.PartNumber)}</td><td>{H(m.CapacityText)}</td><td>{H(m.SpeedText)}</td><td>{H(m.MemoryType)}</td></tr>");
        sb.AppendLine("</table>");

        sb.AppendLine("<h2>GPU</h2><table><tr><th>Name</th><th>Driver</th><th>VRAM</th><th>Resolution</th><th>PCI</th></tr>");
        foreach (var g in snap.Gpus)
            sb.AppendLine($"<tr><td>{H(g.Name)}</td><td>{H(g.DriverVersion)}</td><td>{H(g.VramText)}</td><td>{H(g.Resolution)}</td><td>{H(g.PciLocation)}</td></tr>");
        sb.AppendLine("</table>");

        sb.AppendLine("<h2>Disks &amp; S.M.A.R.T.</h2><table><tr><th>Model</th><th>Type</th><th>Bus</th><th>Size</th><th>Health</th><th>Temp °C</th><th>Hours</th><th>Wear</th></tr>");
        foreach (var d in snap.Disks)
            sb.AppendLine($"<tr><td>{H(d.Model)}</td><td>{H(d.MediaType)}</td><td>{H(d.BusType)}</td><td>{H(d.SizeText)}</td><td>{H(d.HealthStatus)}</td><td>{H(d.TemperatureC)}</td><td>{H(d.PowerOnHours)}</td><td>{H(d.WearPercent)}</td></tr>");
        sb.AppendLine("</table></body></html>");

        File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(true));
        return outputPath;

        static void AppendKvTable(StringBuilder b, string title, Dictionary<string, string> dict)
        {
            b.AppendLine($"<h2>{System.Net.WebUtility.HtmlEncode(title)}</h2><table>");
            foreach (var kv in dict)
                b.AppendLine($"<tr><th style=\"width:260px\">{System.Net.WebUtility.HtmlEncode(kv.Key)}</th><td>{System.Net.WebUtility.HtmlEncode(kv.Value)}</td></tr>");
            b.AppendLine("</table>");
        }
    }

    private static string GetStr(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? string.Empty : string.Empty;
    private static int GetInt(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.TryGetInt32(out var v) ? v : 0;
}
