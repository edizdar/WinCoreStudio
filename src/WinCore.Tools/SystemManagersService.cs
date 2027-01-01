using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using WinCore.Shared;

namespace WinCore.Tools;

public sealed class ProcessEntry
{
    public int Pid { get; set; }
    public string Name { get; set; } = string.Empty;
    public long WorkingSetBytes { get; set; }
    public string MemoryText => ByteFormatter.FormatBytes(WorkingSetBytes);
    public string Priority { get; set; } = "Normal";
    public int Threads { get; set; }
    public string FilePath { get; set; } = string.Empty;
}

public sealed class RestorePointEntry
{
    public int SequenceNumber { get; set; }
    public string Description { get; set; } = string.Empty;
    public string CreationTime { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
}

public sealed class CrashEntry
{
    public DateTime Time { get; set; }
    public string Source { get; set; } = string.Empty;
    public int EventId { get; set; }
    public string Summary { get; set; } = string.Empty;
}

public sealed class BootTimeEntry
{
    public DateTime BootTime { get; set; }
    public double TotalSeconds { get; set; }
    public double MainPathSeconds { get; set; }
    public double PostBootSeconds { get; set; }
}

public sealed class BenchmarkResult
{
    public DateTime RunAt { get; set; } = DateTime.Now;
    public double CpuOpsPerSec { get; set; }
    public double RamMbPerSec { get; set; }
    public double DiskWriteMbPerSec { get; set; }
    public double DiskReadMbPerSec { get; set; }
    public int OverallScore { get; set; }
}

public sealed class SystemManagersService
{
    // ── Full Process Manager ────────────────────────────────────────────
    [DllImport("ntdll.dll", SetLastError = true)]
    private static extern int NtSuspendProcess(IntPtr processHandle);

    [DllImport("ntdll.dll", SetLastError = true)]
    private static extern int NtResumeProcess(IntPtr processHandle);

    public List<ProcessEntry> ListProcesses()
    {
        var list = new List<ProcessEntry>();
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    if (p.Id <= 4) continue;
                    string path = string.Empty;
                    string prio = "Normal";
                    try { path = p.MainModule?.FileName ?? string.Empty; } catch { }
                    try { prio = p.PriorityClass.ToString(); } catch { }
                    list.Add(new ProcessEntry
                    {
                        Pid = p.Id,
                        Name = p.ProcessName,
                        WorkingSetBytes = p.WorkingSet64,
                        Priority = prio,
                        Threads = p.Threads.Count,
                        FilePath = path
                    });
                }
                catch { }
            }
        }
        return list.OrderByDescending(e => e.WorkingSetBytes).ToList();
    }

    public (bool Success, string Message) KillProcessTree(int pid)
    {
        if (pid <= 4 || pid == Environment.ProcessId)
            return (false, LocalizationService.T("Bu sistem süreci sonlandırılamaz.", "This system process cannot be terminated."));
        try
        {
            using var p = Process.GetProcessById(pid);
            p.Kill(entireProcessTree: true);
            return (true, LocalizationService.Format("PID {0} sonlandırıldı.", "PID {0} terminated.", pid));
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public (bool Success, string Message) SetProcessPriority(int pid, ProcessPriorityClass priority)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            p.PriorityClass = priority;
            return (true, LocalizationService.Format("PID {0} önceliği {1} yapıldı.", "PID {0} priority set to {1}.", pid, priority));
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public (bool Success, string Message) ToggleSuspend(int pid, bool suspend)
    {
        if (pid <= 4 || pid == Environment.ProcessId)
            return (false, LocalizationService.T("Bu süreç askıya alınamaz.", "This process cannot be suspended."));
        try
        {
            using var p = Process.GetProcessById(pid);
            int rc = suspend ? NtSuspendProcess(p.Handle) : NtResumeProcess(p.Handle);
            return rc == 0
                ? (true, suspend ? LocalizationService.T("Süreç askıya alındı.", "Process suspended.") : LocalizationService.T("Süreç devam ettirildi.", "Process resumed."))
                : (false, $"NTSTATUS 0x{rc:X8}");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    // ── Restore Point Manager ───────────────────────────────────────────
    public async Task<List<RestorePointEntry>> ListRestorePointsAsync(CancellationToken ct = default)
    {
        var list = new List<RestorePointEntry>();
        var script = "Get-ComputerRestorePoint -ErrorAction SilentlyContinue | Select-Object SequenceNumber, Description, CreationTime, RestorePointType | ConvertTo-Json -Compress";
        var res = await PowerShellRunner.RunScriptAsync(script, 20_000, null, ct).ConfigureAwait(false);
        if (!res.Success || string.IsNullOrWhiteSpace(res.StandardOutput)) return list;
        try
        {
            var idx = res.StandardOutput.IndexOfAny(['[', '{']);
            if (idx < 0) return list;
            using var doc = JsonDocument.Parse(res.StandardOutput[idx..]);
            var items = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.EnumerateArray().ToList() : [doc.RootElement];
            foreach (var el in items)
            {
                list.Add(new RestorePointEntry
                {
                    SequenceNumber = el.TryGetProperty("SequenceNumber", out var s) && s.TryGetInt32(out var sv) ? sv : 0,
                    Description = el.TryGetProperty("Description", out var d) ? d.GetString() ?? "" : "",
                    CreationTime = el.TryGetProperty("CreationTime", out var c) ? c.GetString() ?? "" : "",
                    Type = el.TryGetProperty("RestorePointType", out var t) ? t.ToString() : ""
                });
            }
        }
        catch { }
        return list.OrderByDescending(r => r.SequenceNumber).ToList();
    }

    // ── Crash Analyzer (Event Log + Minidump) ───────────────────────────
    public List<CrashEntry> ScanCrashes(int maxEvents = 40)
    {
        var list = new List<CrashEntry>();
        try
        {
            var script = $"@(Get-WinEvent -FilterHashtable @{{LogName='System'; Id=@(41,1001,6008)}} -MaxEvents {Math.Clamp(maxEvents, 1, 200)} -ErrorAction SilentlyContinue | ForEach-Object {{ [pscustomobject]@{{ Time=$_.TimeCreated.ToString('o'); Source=$_.ProviderName; EventId=[int]$_.Id; Summary=($_.Message -replace '[\\r\\n]+',' ') }} }}) | ConvertTo-Json -Compress";
            var res = PowerShellRunner.RunScriptAsync(script, 20_000).GetAwaiter().GetResult();
            if (res.Success && !string.IsNullOrWhiteSpace(res.StandardOutput))
            {
                var idx = res.StandardOutput.IndexOfAny(['[', '{']);
                if (idx >= 0)
                {
                    using var doc = JsonDocument.Parse(res.StandardOutput[idx..]);
                    var items = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.EnumerateArray().ToList() : [doc.RootElement];
                    foreach (var el in items)
                    {
                        DateTime.TryParse(el.TryGetProperty("Time", out var t) ? t.GetString() : null, out var dt);
                        var msg = el.TryGetProperty("Summary", out var s) ? s.GetString() ?? "" : "";
                        if (msg.Length > 200) msg = msg[..200] + "...";
                        list.Add(new CrashEntry
                        {
                            Time = dt,
                            Source = el.TryGetProperty("Source", out var src) ? src.GetString() ?? "System" : "System",
                            EventId = el.TryGetProperty("EventId", out var eid) && eid.TryGetInt32(out var iv) ? iv : 0,
                            Summary = msg
                        });
                    }
                }
            }
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("CrashAnalyzer", $"Event log read skipped: {ex.Message}");
        }

        try
        {
            var minidumpDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Minidump");
            if (Directory.Exists(minidumpDir))
            {
                foreach (var dmp in Directory.EnumerateFiles(minidumpDir, "*.dmp").OrderByDescending(File.GetLastWriteTime).Take(10))
                {
                    list.Add(new CrashEntry
                    {
                        Time = File.GetLastWriteTime(dmp),
                        Source = "Minidump",
                        EventId = 0,
                        Summary = Path.GetFileName(dmp)
                    });
                }
            }
        }
        catch { }

        return list.OrderByDescending(c => c.Time).ToList();
    }

    // ── Boot Time Analyzer (Event ID 100) ───────────────────────────────
    public List<BootTimeEntry> ScanBootTimes(int maxEntries = 15)
    {
        var list = new List<BootTimeEntry>();
        try
        {
            var script = $"@(Get-WinEvent -FilterHashtable @{{LogName='Microsoft-Windows-Diagnostics-Performance/Operational'; Id=100}} -MaxEvents {Math.Clamp(maxEntries, 1, 50)} -ErrorAction SilentlyContinue | ForEach-Object {{ $x=[xml]$_.ToXml(); $d=@{{}}; foreach($n in $x.Event.EventData.Data){{ $d[$n.Name]=$n.'#text' }}; [pscustomobject]@{{ Time=$_.TimeCreated.ToString('o'); Total=[double]($d['BootTime']); Main=[double]($d['MainPathBootTime']); Post=[double]($d['BootPostBootTime']) }} }}) | ConvertTo-Json -Compress";
            var res = PowerShellRunner.RunScriptAsync(script, 20_000).GetAwaiter().GetResult();
            if (res.Success && !string.IsNullOrWhiteSpace(res.StandardOutput))
            {
                var idx = res.StandardOutput.IndexOfAny(['[', '{']);
                if (idx >= 0)
                {
                    using var doc = JsonDocument.Parse(res.StandardOutput[idx..]);
                    var items = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.EnumerateArray().ToList() : [doc.RootElement];
                    foreach (var el in items)
                    {
                        DateTime.TryParse(el.TryGetProperty("Time", out var t) ? t.GetString() : null, out var dt);
                        double totalMs = el.TryGetProperty("Total", out var tv) && tv.TryGetDouble(out var td) ? td : 0;
                        double mainMs = el.TryGetProperty("Main", out var mv) && mv.TryGetDouble(out var md) ? md : 0;
                        double postMs = el.TryGetProperty("Post", out var pv) && pv.TryGetDouble(out var pd) ? pd : 0;
                        if (totalMs > 0)
                        {
                            list.Add(new BootTimeEntry
                            {
                                BootTime = dt,
                                TotalSeconds = Math.Round(totalMs / 1000.0, 2),
                                MainPathSeconds = Math.Round(mainMs / 1000.0, 2),
                                PostBootSeconds = Math.Round(postMs / 1000.0, 2)
                            });
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("BootTime", $"Diagnostics-Performance unavailable: {ex.Message}");
        }
        return list;
    }

    // ── Disk Doctor (read-only chkdsk) & Defrag ─────────────────────────
    public Task<ProcessExecutionResult> RunDiskCheckReadOnlyAsync(string driveLetter, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var clean = driveLetter.Trim().TrimEnd('\\', ':');
        if (clean.Length != 1 || !char.IsLetter(clean[0]))
            return Task.FromResult(new ProcessExecutionResult(-1, string.Empty, "Invalid drive letter."));
        return ProcessRunner.RunAsync("chkdsk.exe", $"{clean}: /scan", 120_000, null, progress, ct, ProcessRunner.GetOemEncoding());
    }

    public Task<ProcessExecutionResult> RunDriveOptimizeAsync(string driveLetter, bool analyzeOnly, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var clean = driveLetter.Trim().TrimEnd('\\', ':');
        if (clean.Length != 1 || !char.IsLetter(clean[0]))
            return Task.FromResult(new ProcessExecutionResult(-1, string.Empty, "Invalid drive letter."));
        var flag = analyzeOnly ? "/A" : "/O";
        return ProcessRunner.RunAsync("defrag.exe", $"{clean}: {flag}", 180_000, null, progress, ct, ProcessRunner.GetOemEncoding());
    }

    // ── Power Plan Timeouts (AC/DC minutes) ─────────────────────────────
    public async Task<ProcessExecutionResult> SetPowerTimeoutsAsync(int monitorAcMin, int sleepAcMin, int monitorDcMin, int sleepDcMin, CancellationToken ct = default)
    {
        var cmds = new[]
        {
            $"powercfg /change monitor-timeout-ac {Math.Max(0, monitorAcMin)}",
            $"powercfg /change standby-timeout-ac {Math.Max(0, sleepAcMin)}",
            $"powercfg /change monitor-timeout-dc {Math.Max(0, monitorDcMin)}",
            $"powercfg /change standby-timeout-dc {Math.Max(0, sleepDcMin)}"
        };
        return await PowerShellRunner.RunScriptAsync(string.Join("; ", cmds), 15_000, null, ct).ConfigureAwait(false);
    }

    // ── Benchmark Center (CPU + RAM + Disk) ─────────────────────────────
    public async Task<BenchmarkResult> RunBenchmarkAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            var result = new BenchmarkResult { RunAt = DateTime.Now };

            // CPU integer prime sieve
            progress?.Report(LocalizationService.T("CPU testi çalışıyor...", "Running CPU test..."));
            var sw = Stopwatch.StartNew();
            long ops = 0;
            for (int n = 2; n < 180_000; n++)
            {
                bool prime = true;
                for (int d = 2; d * d <= n; d++)
                {
                    if (n % d == 0) { prime = false; break; }
                    ops++;
                }
                if (prime) ops++;
            }
            sw.Stop();
            result.CpuOpsPerSec = Math.Round(ops / Math.Max(0.01, sw.Elapsed.TotalSeconds));

            ct.ThrowIfCancellationRequested();

            // RAM copy throughput
            progress?.Report(LocalizationService.T("RAM testi çalışıyor...", "Running RAM test..."));
            var src = new byte[64 * 1024 * 1024];
            var dst = new byte[64 * 1024 * 1024];
            Array.Fill(src, (byte)0x5A);
            sw.Restart();
            for (int i = 0; i < 8; i++) Buffer.BlockCopy(src, 0, dst, 0, src.Length);
            sw.Stop();
            result.RamMbPerSec = Math.Round((64.0 * 8) / Math.Max(0.01, sw.Elapsed.TotalSeconds), 1);

            ct.ThrowIfCancellationRequested();

            // Disk sequential 64 MB write/read in temp
            progress?.Report(LocalizationService.T("Disk hız testi çalışıyor...", "Running Disk speed test..."));
            var tmp = Path.Combine(Path.GetTempPath(), $"wincore_bench_{Guid.NewGuid():N}.bin");
            try
            {
                var block = new byte[4 * 1024 * 1024];
                new Random(42).NextBytes(block);
                sw.Restart();
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, block.Length, FileOptions.WriteThrough))
                {
                    for (int i = 0; i < 16; i++) fs.Write(block);
                    fs.Flush(true);
                }
                sw.Stop();
                result.DiskWriteMbPerSec = Math.Round(64.0 / Math.Max(0.01, sw.Elapsed.TotalSeconds), 1);

                sw.Restart();
                using (var fs = new FileStream(tmp, FileMode.Open, FileAccess.Read, FileShare.Read, block.Length))
                {
                    while (fs.Read(block) > 0) { }
                }
                sw.Stop();
                result.DiskReadMbPerSec = Math.Round(64.0 / Math.Max(0.01, sw.Elapsed.TotalSeconds), 1);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }

            result.OverallScore = (int)Math.Round(
                (result.CpuOpsPerSec / 100000.0) +
                (result.RamMbPerSec / 20.0) +
                ((result.DiskReadMbPerSec + result.DiskWriteMbPerSec) / 4.0));
            return result;
        }, ct).ConfigureAwait(false);
    }

}
