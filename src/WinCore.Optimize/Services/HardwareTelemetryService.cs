using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using WinCore.Optimize.Models;
using WinCore.Shared;

namespace WinCore.Optimize.Services;

public sealed class HardwareTelemetryService
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MemoryStatusEx
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);

    public async Task<HardwareSummary> CollectAsync(CancellationToken ct = default)
    {
        var mem = new MemoryStatusEx { dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        GlobalMemoryStatusEx(ref mem);

        var drives = new List<DriveHealthInfo>();
        foreach (var d in DriveInfo.GetDrives())
        {
            if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
            drives.Add(new DriveHealthInfo
            {
                Name = d.Name.TrimEnd('\\'),
                Label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? LocalizationService.T("Yerel Disk", "Local Disk") : d.VolumeLabel,
                TotalBytes = d.TotalSize,
                FreeBytes = d.AvailableFreeSpace
            });
        }

        var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
        var uptimeText = $"{(int)uptime.TotalDays}d {uptime.Hours}h {uptime.Minutes}m";

        var script = """
            $os = Get-CimInstance Win32_OperatingSystem -ErrorAction SilentlyContinue
            $cpu = Get-CimInstance Win32_Processor -ErrorAction SilentlyContinue | Select-Object -First 1
            $gpus = Get-CimInstance Win32_VideoController -ErrorAction SilentlyContinue | Where-Object {
                $_.Name -notmatch 'Basic Display|Virtual|Parsec|Indirect|RDP|Remote'
            }
            $gpu = if ($gpus) { $gpus | Select-Object -First 1 } else { Get-CimInstance Win32_VideoController -ErrorAction SilentlyContinue | Select-Object -First 1 }
            $board = Get-CimInstance Win32_BaseBoard -ErrorAction SilentlyContinue | Select-Object -First 1
            $bios = Get-CimInstance Win32_BIOS -ErrorAction SilentlyContinue | Select-Object -First 1
            $bat = Get-CimInstance Win32_Battery -ErrorAction SilentlyContinue | Select-Object -First 1
            $batHealth = $null; $batCycles = $null
            if ($bat) {
                try {
                    $des = (Get-CimInstance -Namespace root\wmi -ClassName BatteryStaticData -ErrorAction Stop | Select-Object -First 1).DesignedCapacity
                    $full = (Get-CimInstance -Namespace root\wmi -ClassName BatteryFullChargedCapacity -ErrorAction Stop | Select-Object -First 1).FullChargedCapacity
                    if ($des -gt 0 -and $full -gt 0) { $batHealth = [int][Math]::Min(100, [Math]::Round(100.0 * $full / $des)) }
                    $cyc = (Get-CimInstance -Namespace root\wmi -ClassName BatteryCycleCount -ErrorAction SilentlyContinue | Select-Object -First 1).CycleCount
                    if ($cyc -gt 0) { $batCycles = [int]$cyc }
                } catch {}
            }
            $sb = 'Unknown'; try { $sb = if (Confirm-SecureBootUEFI) { 'On' } else { 'Off' } } catch {}
            $tpm = 'Unknown'; try { $t = Get-Tpm -ErrorAction Stop; $tpm = if ($t.TpmPresent -and $t.TpmReady) { 'Ready' } elseif ($t.TpmPresent) { 'Present' } else { 'None' } } catch {}
            $lic = Get-CimInstance SoftwareLicensingProduct -Filter "ApplicationID='55c92734-d682-4d71-98e3-d6ec3f16059f' AND PartialProductKey IS NOT NULL" -ErrorAction SilentlyContinue | Select-Object -First 1
            $licText = if ($lic) {
                $st = if ($lic.LicenseStatus -eq 1) { 'Activated' } else { "Status=$($lic.LicenseStatus)" }
                "$st (...$($lic.PartialProductKey))"
            } else { 'Unknown' }
            $pdisks = @()
            try {
                foreach ($d in (Get-PhysicalDisk -ErrorAction Stop)) {
                    $rel = $null
                    try { $rel = $d | Get-StorageReliabilityCounter -ErrorAction SilentlyContinue } catch {}
                    $pdisks += [pscustomobject]@{
                        Model = "$($d.FriendlyName)"
                        MediaType = "$($d.MediaType)"
                        BusType = "$($d.BusType)"
                        SizeBytes = [long]$d.Size
                        HealthStatus = "$($d.HealthStatus)"
                        TemperatureC = if ($rel -and $rel.Temperature) { [int]$rel.Temperature } else { $null }
                        WearPercent = if ($rel -and $null -ne $rel.Wear) { [int]$rel.Wear } else { $null }
                    }
                }
            } catch {}
            [pscustomobject]@{
                OsName = "$($os.Caption)"
                OsBuild = "$($os.BuildNumber)"
                CpuName = "$($cpu.Name)".Trim()
                CpuCores = [int]$cpu.NumberOfCores
                CpuThreads = [int]$cpu.NumberOfLogicalProcessors
                CpuLoad = [int]$cpu.LoadPercentage
                GpuName = "$($gpu.Name)"
                GpuDriver = "$($gpu.DriverVersion)"
                Motherboard = "$($board.Manufacturer) $($board.Product)".Trim()
                Bios = "$($bios.SMBIOSBIOSVersion)".Trim()
                Security = "Secure Boot: $sb | TPM: $tpm"
                License = $licText
                HasBattery = ($null -ne $bat)
                BatteryCharge = if ($bat) { [int]$bat.EstimatedChargeRemaining } else { 0 }
                BatteryHealth = $batHealth
                BatteryCycles = $batCycles
                PhysicalDisks = $pdisks
            } | ConvertTo-Json -Depth 4 -Compress
            """;

        string osName = RuntimeInformation.OSDescription;
        string osBuild = Environment.OSVersion.Version.Build.ToString();
        string cpuName = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "CPU";
        int cores = Environment.ProcessorCount;
        int threads = Environment.ProcessorCount;
        int cpuLoad = 0;
        string gpuName = "—";
        string gpuDriver = "—";
        string board = "—";
        string bios = "—";
        string sec = "—";
        string lic = "—";
        bool hasBat = false;
        int batCharge = 0;
        int? batHealth = null;
        int? batCycles = null;
        var disks = new List<PhysicalDiskSmartInfo>();

        var res = await PowerShellRunner.RunScriptAsync(script, 15_000, null, ct).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(res.StandardOutput))
        {
            try
            {
                var start = res.StandardOutput.IndexOf('{');
                if (start >= 0)
                {
                    using var doc = JsonDocument.Parse(res.StandardOutput[start..]);
                    var r = doc.RootElement;
                    osName = GetStr(r, "OsName", osName);
                    osBuild = GetStr(r, "OsBuild", osBuild);
                    cpuName = GetStr(r, "CpuName", cpuName);
                    cores = GetInt(r, "CpuCores", cores);
                    threads = GetInt(r, "CpuThreads", threads);
                    cpuLoad = GetInt(r, "CpuLoad", 0);
                    gpuName = GetStr(r, "GpuName", gpuName);
                    gpuDriver = GetStr(r, "GpuDriver", gpuDriver);
                    board = GetStr(r, "Motherboard", board);
                    bios = GetStr(r, "Bios", bios);
                    sec = GetStr(r, "Security", sec);
                    lic = GetStr(r, "License", lic);
                    hasBat = r.TryGetProperty("HasBattery", out var hb) && hb.ValueKind == JsonValueKind.True;
                    batCharge = GetInt(r, "BatteryCharge", 0);
                    batHealth = GetNullableInt(r, "BatteryHealth");
                    batCycles = GetNullableInt(r, "BatteryCycles");

                    if (r.TryGetProperty("PhysicalDisks", out var pd))
                    {
                        var items = pd.ValueKind == JsonValueKind.Array ? pd.EnumerateArray().ToList() : [pd];
                        foreach (var d in items)
                        {
                            if (d.ValueKind != JsonValueKind.Object) continue;
                            disks.Add(new PhysicalDiskSmartInfo
                            {
                                Model = GetStr(d, "Model", "Disk"),
                                MediaType = GetStr(d, "MediaType", "—"),
                                BusType = GetStr(d, "BusType", "—"),
                                SizeBytes = d.TryGetProperty("SizeBytes", out var sb) && sb.ValueKind == JsonValueKind.Number && sb.TryGetInt64(out var sz) ? sz : 0,
                                HealthStatus = GetStr(d, "HealthStatus", "Healthy"),
                                TemperatureC = GetNullableInt(d, "TemperatureC"),
                                WearPercent = GetNullableInt(d, "WearPercent")
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                StudioLogService.Warn("Hardware", $"Telemetry JSON parse warning: {ex.Message}");
            }
        }

        string batStatus = !hasBat
            ? LocalizationService.T("Masaüstü / Pil Yok", "Desktop / No Battery")
            : batHealth.HasValue
                ? LocalizationService.Format("Şarj: %{0} · Sağlık: %{1}{2}", "Charge: {0}% · Health: {1}%{2}",
                    batCharge, batHealth.Value, batCycles.HasValue ? $" · {batCycles.Value} cycles" : "")
                : LocalizationService.Format("Şarj: %{0}", "Charge: {0}%", batCharge);

        return new HardwareSummary
        {
            OsName = osName,
            OsBuild = osBuild,
            UptimeText = uptimeText,
            CpuName = cpuName,
            CpuCores = cores,
            CpuThreads = threads,
            CpuLoadPercent = cpuLoad,
            TotalRamBytes = (long)mem.ullTotalPhys,
            AvailableRamBytes = (long)mem.ullAvailPhys,
            GpuName = gpuName,
            GpuDriverVersion = gpuDriver,
            Motherboard = board,
            BiosInfo = bios,
            SecurityStatus = sec,
            LicenseStatus = lic,
            HasBattery = hasBat,
            BatteryChargePercent = batCharge,
            BatteryHealthPercent = batHealth,
            BatteryCycleCount = batCycles,
            BatteryStatusText = batStatus,
            Drives = drives,
            PhysicalDisks = disks
        };
    }

    public async Task<(bool Success, string PathOrError)> GenerateAndOpenBatteryReportAsync(CancellationToken ct = default)
    {
        var outPath = Path.Combine(AppPaths.AppDataDir, "battery-report.html");
        var res = await ProcessRunner.RunAsync("powercfg.exe", $"/batteryreport /output \"{outPath}\"", 15_000, null, null, ct).ConfigureAwait(false);
        if (File.Exists(outPath))
        {
            Process.Start(new ProcessStartInfo(outPath) { UseShellExecute = true });
            return (true, outPath);
        }
        return (false, string.IsNullOrWhiteSpace(res.StandardError) ? res.StandardOutput : res.StandardError);
    }

    public async Task ExportEnvironmentReportAsync(string filePath, CancellationToken ct = default)
    {
        var hw = await CollectAsync(ct).ConfigureAwait(false);
        var report = new
        {
            SchemaVersion = "1.0",
            GeneratedAt = DateTimeOffset.Now,
            AppVersion = UpdateCheckService.GetCurrentVersion(),
            IsAdministrator = PrivilegeHelper.IsRunningAsAdministrator(),
            Hardware = hw
        };
        var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(filePath, json, ct).ConfigureAwait(false);
    }

    private static string GetStr(JsonElement el, string prop, string fallback) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString())
            ? v.GetString()!
            : fallback;

    private static int GetInt(JsonElement el, string prop, int fallback) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var val) ? val : fallback;

    private static int? GetNullableInt(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var val) ? val : null;
}
