using System.Diagnostics;
using System.Runtime.InteropServices;
using WinCore.Cleaner.Models;
using WinCore.Cleaner.Native;
using WinCore.Cleaner.Quarantine;
using WinCore.Cleaner.Safety;
using WinCore.Shared;
using Microsoft.Win32;

namespace WinCore.Cleaner.Uninstall;

public sealed class CleanupExecutor
{
    private const uint WmSettingChange = 0x001A;
    private const uint SmtoAbortIfHung = 0x0002;
    private static readonly IntPtr HwndBroadcast = new(0xffff);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SendMessageTimeoutW(
        IntPtr hWnd,
        uint msg,
        UIntPtr wParam,
        string lParam,
        uint fuFlags,
        uint uTimeout,
        out UIntPtr lpdwResult);

    private readonly QuarantineManager _quarantineManager;

    public CleanupExecutor(QuarantineManager? quarantineManager = null)
    {
        _quarantineManager = quarantineManager ?? new QuarantineManager();
    }

    public OperationResult ExecuteCleanup(
        string appName,
        IReadOnlyList<LeftoverItem> selectedItems,
        CleanupOptions? options = null)
    {
        options ??= new CleanupOptions();
        var result = new OperationResult();

        var safeItems = selectedItems.Where(SafetyGuard.IsItemAllowed).ToList();
        var blockedItems = selectedItems.Where(i => !SafetyGuard.IsItemAllowed(i)).ToList();

        foreach (var blocked in blockedItems)
        {
            result.Errors.Add(LocalizationService.Format(
                "SafetyGuard tarafından engellendi: {0}",
                "Blocked by SafetyGuard: {0}",
                blocked.DisplayPath));
            result.Outcomes.Add(new ItemExecutionOutcome
            {
                Target = blocked.DisplayPath,
                Category = blocked.Category,
                Succeeded = false,
                Message = LocalizationService.T(
                    "Korunan sistem yolu olduğu için engellendi.",
                    "Blocked because it is a protected system path.")
            });
        }

        if (safeItems.Count == 0)
        {
            result.Success = blockedItems.Count == 0;
            result.Summary = LocalizationService.T(
                "Temizlenecek geçerli öğe seçilmedi.",
                "No valid items selected for cleanup.");
            return result;
        }

        if (options.DryRun)
        {
            foreach (var item in safeItems)
            {
                result.Outcomes.Add(new ItemExecutionOutcome
                {
                    Target = item.DisplayPath,
                    Category = item.Category,
                    Succeeded = true,
                    Message = LocalizationService.T(
                        "[Önizleme / Dry-Run] Silinmeye hazır.",
                        "[Preview / Dry-Run] Ready to delete.")
                });
            }
            result.Success = true;
            result.Summary = LocalizationService.Format(
                "[Dry-Run] {0} öğe temizlenmek üzere doğrulandı; sistemde değişiklik yapılmadı.",
                "[Dry-Run] {0} items verified for cleanup; no system changes were made.",
                safeItems.Count);
            return result;
        }

        if (options.BackupToQuarantine)
        {
            try
            {
                var session = _quarantineManager.CreateSession(appName, safeItems);
                result.QuarantineSessionId = session.SessionId;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Summary = LocalizationService.Format(
                    "Karantina yedeği alınamadığı için silme işlemi güvenlik amacıyla durduruldu: {0}",
                    "Cleanup aborted for safety because quarantine backup failed: {0}",
                    ex.Message);
                result.Errors.Add(ex.Message);
                return result;
            }
        }

        // Stop services & terminate locking processes if requested (stubborn/forced uninstall)
        if (options.TerminateLockingProcesses)
        {
            StopSelectedServicesFirst(safeItems);
            TerminateAppAndLockingProcesses(safeItems, options.TargetInstallLocation);
        }

        // Execute Services first, then files/directories, then registry & artifacts
        var ordered = safeItems
            .OrderBy(i => i.Category == LeftoverCategory.Service ? 0 : 1)
            .ToList();

        foreach (var item in ordered)
        {
            var outcome = ExecuteSingleItem(item, options);
            result.Outcomes.Add(outcome);
            if (!outcome.Succeeded && !outcome.ScheduledForReboot)
            {
                result.Errors.Add($"{outcome.Target}: {outcome.Message}");
            }
        }

        int succeededCount = result.Outcomes.Count(o => o.Succeeded);
        int rebootCount = result.Outcomes.Count(o => o.ScheduledForReboot);
        result.Success = result.Errors.Count == 0;
        if (LocalizationService.IsTurkish)
        {
            result.Summary = $"Temizlik tamamlandı: {succeededCount} öğe silindi" +
                             (rebootCount > 0 ? $", {rebootCount} öğe yeniden başlatmada silinmek üzere işaretlendi" : string.Empty) +
                             (result.Errors.Count > 0 ? $", {result.Errors.Count} hata" : string.Empty) + ".";
        }
        else
        {
            result.Summary = $"Cleanup completed: {succeededCount} items removed" +
                             (rebootCount > 0 ? $", {rebootCount} scheduled for deletion on reboot" : string.Empty) +
                             (result.Errors.Count > 0 ? $", {result.Errors.Count} errors" : string.Empty) + ".";
        }
        return result;
    }

    private static void StopSelectedServicesFirst(IEnumerable<LeftoverItem> items)
    {
        foreach (var svc in items.Where(i => i.Category == LeftoverCategory.Service))
        {
            try { RunExternalTool("sc.exe", ["stop", svc.Path]); }
            catch (Exception ex) { StudioLogService.Warn("CleanupExecutor", $"Failed to stop service {svc.Path}: {ex.Message}"); }
        }
    }

    private static void TerminateAppAndLockingProcesses(IEnumerable<LeftoverItem> items, string? targetInstallLocation)
    {
        var pidsToKill = new HashSet<int>();
        foreach (var item in items)
        {
            foreach (var lp in item.LockingProcesses)
            {
                if (lp.Pid != Environment.ProcessId && !SafetyGuard.IsProtectedProcessName(lp.ProcessName))
                    pidsToKill.Add(lp.Pid);
            }
        }

        string normLoc = !string.IsNullOrWhiteSpace(targetInstallLocation)
            ? SafetyGuard.NormalizeFilePath(targetInstallLocation)
            : string.Empty;

        if (!string.IsNullOrEmpty(normLoc))
        {
            try
            {
                foreach (var proc in Process.GetProcesses())
                {
                    try
                    {
                        if (proc.Id == Environment.ProcessId || SafetyGuard.IsProtectedProcessName(proc.ProcessName))
                            continue;

                        string? exePath = proc.MainModule?.FileName;
                        if (!string.IsNullOrEmpty(exePath) &&
                            SafetyGuard.ContainsPathBoundary(exePath, normLoc))
                        {
                            pidsToKill.Add(proc.Id);
                        }
                    }
                    catch (Exception ex)
                    {
                        StudioLogService.Warn("CleanupExecutor", $"Process inspection skipped (PID {proc.Id}): {ex.Message}");
                    }
                    finally
                    {
                        proc.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                StudioLogService.Warn("CleanupExecutor", $"Process enumeration failed: {ex.Message}");
            }
        }

        bool killedAny = false;
        foreach (int pid in pidsToKill)
        {
            try
            {
                using var proc = Process.GetProcessById(pid);
                if (!SafetyGuard.IsProtectedProcessName(proc.ProcessName))
                {
                    proc.Kill(entireProcessTree: true);
                    killedAny = true;
                }
            }
            catch (Exception ex)
            {
                StudioLogService.Warn("CleanupExecutor", $"Failed to terminate PID {pid}: {ex.Message}");
            }
        }

        if (killedAny)
            Thread.Sleep(400);
    }

    private static ItemExecutionOutcome ExecuteSingleItem(LeftoverItem item, CleanupOptions options)
    {
        try
        {
            switch (item.Category)
            {
                case LeftoverCategory.File:
                    return DeleteFileWithFallback(item.Path, options.ScheduleRebootOnLocked);

                case LeftoverCategory.Directory:
                    return DeleteDirectoryWithFallback(item.Path, options.ScheduleRebootOnLocked);

                case LeftoverCategory.RegistryKey:
                    DeleteRegistryKey(item.Path);
                    return new ItemExecutionOutcome
                    {
                        Target = item.DisplayPath,
                        Category = item.Category,
                        Succeeded = true,
                        Message = LocalizationService.T("Kayıt defteri anahtarı silindi.", "Registry key deleted.")
                    };

                case LeftoverCategory.RegistryValue:
                case LeftoverCategory.FirewallRule:
                    DeleteRegistryValue(item.Path, item.ValueName!);
                    return new ItemExecutionOutcome
                    {
                        Target = item.DisplayPath,
                        Category = item.Category,
                        Succeeded = true,
                        Message = LocalizationService.T(
                            "Kayıt defteri/Güvenlik duvarı değeri silindi.",
                            "Registry/Firewall value deleted.")
                    };

                case LeftoverCategory.Service:
                    RunExternalTool("sc.exe", ["stop", item.Path]);
                    int scCode = RunExternalTool("sc.exe", ["delete", item.Path]);
                    return new ItemExecutionOutcome
                    {
                        Target = item.Path,
                        Category = item.Category,
                        Succeeded = scCode == 0,
                        Message = scCode == 0
                            ? LocalizationService.T("Windows servisi kaldırıldı.", "Windows service removed.")
                            : LocalizationService.Format("sc delete çıkış kodu: {0}", "sc delete exit code: {0}", scCode)
                    };

                case LeftoverCategory.ScheduledTask:
                    int taskCode = RunExternalTool("schtasks.exe", ["/Delete", "/TN", item.Path, "/F"]);
                    return new ItemExecutionOutcome
                    {
                        Target = item.Path,
                        Category = item.Category,
                        Succeeded = taskCode == 0,
                        Message = taskCode == 0
                            ? LocalizationService.T("Zamanlanmış görev silindi.", "Scheduled task deleted.")
                            : LocalizationService.Format("schtasks çıkış kodu: {0}", "schtasks exit code: {0}", taskCode)
                    };

                case LeftoverCategory.EnvironmentPath:
                    RemoveFromPath(item.Path, item.ValueName ?? @"HKCU\Environment");
                    return new ItemExecutionOutcome
                    {
                        Target = item.Path,
                        Category = item.Category,
                        Succeeded = true,
                        Message = LocalizationService.T(
                            "PATH ortam değişkeninden kaldırıldı.",
                            "Removed from PATH environment variable.")
                    };

                default:
                    return new ItemExecutionOutcome
                    {
                        Target = item.DisplayPath,
                        Category = item.Category,
                        Succeeded = false,
                        Message = LocalizationService.T("Desteklenmeyen kategori.", "Unsupported category.")
                    };
            }
        }
        catch (Exception ex)
        {
            return new ItemExecutionOutcome
            {
                Target = item.DisplayPath,
                Category = item.Category,
                Succeeded = false,
                Message = ex.Message
            };
        }
    }

    private static ItemExecutionOutcome DeleteFileWithFallback(string path, bool scheduleReboot)
    {
        if (!File.Exists(path))
        {
            return new ItemExecutionOutcome
            {
                Target = path,
                Category = LeftoverCategory.File,
                Succeeded = true,
                Message = LocalizationService.T("Dosya zaten mevcut değil.", "File no longer exists.")
            };
        }

        try
        {
            File.SetAttributes(path, FileAttributes.Normal);
            File.Delete(path);
            return new ItemExecutionOutcome
            {
                Target = path,
                Category = LeftoverCategory.File,
                Succeeded = true,
                Message = LocalizationService.T("Dosya silindi.", "File deleted.")
            };
        }
        catch (Exception ex) when (scheduleReboot && (ex is IOException || ex is UnauthorizedAccessException))
        {
            bool scheduled = NativeFileOps.ScheduleDeleteOnReboot(path);
            return new ItemExecutionOutcome
            {
                Target = path,
                Category = LeftoverCategory.File,
                Succeeded = false,
                ScheduledForReboot = scheduled,
                Message = scheduled
                    ? LocalizationService.T(
                        "Dosya kilitli; yeniden başlatmada silinmek üzere işaretlendi.",
                        "File is locked; scheduled for deletion on reboot.")
                    : LocalizationService.Format("Dosya silinemedi: {0}", "Failed to delete file: {0}", ex.Message)
            };
        }
    }

    private static ItemExecutionOutcome DeleteDirectoryWithFallback(string path, bool scheduleReboot)
    {
        if (!Directory.Exists(path))
        {
            return new ItemExecutionOutcome
            {
                Target = path,
                Category = LeftoverCategory.Directory,
                Succeeded = true,
                Message = LocalizationService.T("Klasör zaten mevcut değil.", "Folder no longer exists.")
            };
        }

        try
        {
            ClearStubbornAttributesRecursive(path);
            Directory.Delete(path, recursive: true);
            return new ItemExecutionOutcome
            {
                Target = path,
                Category = LeftoverCategory.Directory,
                Succeeded = true,
                Message = LocalizationService.T("Klasör tamamen silindi.", "Folder completely deleted.")
            };
        }
        catch (Exception ex) when (scheduleReboot && (ex is IOException || ex is UnauthorizedAccessException))
        {
            bool anyScheduled = false;
            try
            {
                var enumOpts = new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    AttributesToSkip = FileAttributes.ReparsePoint,
                    IgnoreInaccessible = true
                };
                foreach (string f in Directory.EnumerateFiles(path, "*", enumOpts))
                {
                    try
                    {
                        File.SetAttributes(f, FileAttributes.Normal);
                        File.Delete(f);
                    }
                    catch (Exception fex)
                    {
                        StudioLogService.Warn("CleanupExecutor", $"Locked file scheduled for reboot ({f}): {fex.Message}");
                        anyScheduled |= NativeFileOps.ScheduleDeleteOnReboot(f);
                    }
                }
                anyScheduled |= NativeFileOps.ScheduleDeleteOnReboot(path);
            }
            catch (Exception dex)
            {
                StudioLogService.Warn("CleanupExecutor", $"Failed enumerating locked directory ({path}): {dex.Message}");
            }

            return new ItemExecutionOutcome
            {
                Target = path,
                Category = LeftoverCategory.Directory,
                Succeeded = false,
                ScheduledForReboot = anyScheduled,
                Message = anyScheduled
                    ? LocalizationService.T(
                        "Klasörde kilitli dosyalar var; yeniden başlatmada silinmek üzere işaretlendi.",
                        "Folder contains locked files; scheduled for deletion on reboot.")
                    : LocalizationService.Format("Klasör silinemedi: {0}", "Failed to delete folder: {0}", ex.Message)
            };
        }
    }

    private static void ClearStubbornAttributesRecursive(string dirPath)
    {
        try
        {
            var enumOpts = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                IgnoreInaccessible = true
            };
            foreach (string file in Directory.EnumerateFiles(dirPath, "*", enumOpts))
            {
                try { File.SetAttributes(file, FileAttributes.Normal); }
                catch (Exception ex) { StudioLogService.Warn("CleanupExecutor", $"SetAttributes failed ({file}): {ex.Message}"); }
            }
            foreach (string dir in Directory.EnumerateDirectories(dirPath, "*", enumOpts))
            {
                try { File.SetAttributes(dir, FileAttributes.Normal); }
                catch (Exception ex) { StudioLogService.Warn("CleanupExecutor", $"SetAttributes failed ({dir}): {ex.Message}"); }
            }
            File.SetAttributes(dirPath, FileAttributes.Normal);
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("CleanupExecutor", $"ClearStubbornAttributes failed ({dirPath}): {ex.Message}");
        }
    }

    private static void DeleteRegistryKey(string fullPath)
    {
        if (!RegistryExportHelper.TryParseRegistryPath(fullPath, out var hive, out string subKeyPath, out _))
            throw new InvalidOperationException(LocalizationService.Format(
                "Geçersiz kayıt defteri yolu: {0}",
                "Invalid registry path: {0}",
                fullPath));

        using var base64 = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        base64.DeleteSubKeyTree(subKeyPath, throwOnMissingSubKey: false);

        using var base32 = RegistryKey.OpenBaseKey(hive, RegistryView.Registry32);
        base32.DeleteSubKeyTree(subKeyPath, throwOnMissingSubKey: false);
    }

    private static void DeleteRegistryValue(string fullPath, string valueName)
    {
        if (!RegistryExportHelper.TryParseRegistryPath(fullPath, out var hive, out string subKeyPath, out _))
            throw new InvalidOperationException(LocalizationService.Format(
                "Geçersiz kayıt defteri yolu: {0}",
                "Invalid registry path: {0}",
                fullPath));

        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var subKey = baseKey.OpenSubKey(subKeyPath, writable: true);
            subKey?.DeleteValue(valueName, throwOnMissingValue: false);
        }
    }

    public static string RemovePathSegment(string currentRawPath, string targetSegment)
    {
        if (string.IsNullOrWhiteSpace(currentRawPath) || string.IsNullOrWhiteSpace(targetSegment))
            return currentRawPath ?? string.Empty;

        string normTarget = SafetyGuard.NormalizeFilePath(targetSegment);
        var kept = currentRawPath
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(s => !SafetyGuard.NormalizeFilePath(s).Equals(normTarget, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        return string.Join(";", kept);
    }

    private static void RemoveFromPath(string targetSegment, string scopeHint)
    {
        bool isMachine = scopeHint.StartsWith("HKLM", StringComparison.OrdinalIgnoreCase);
        var hive = isMachine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
        string subKeyPath = isMachine
            ? @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment"
            : @"Environment";

        using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        using var envKey = baseKey.OpenSubKey(subKeyPath, writable: true);
        if (envKey == null) return;

        object? rawObj = envKey.GetValue("Path", null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (rawObj is not string rawPath || string.IsNullOrWhiteSpace(rawPath))
            return;

        RegistryValueKind kind = envKey.GetValueKind("Path");
        if (kind != RegistryValueKind.ExpandString && kind != RegistryValueKind.String)
            kind = RegistryValueKind.ExpandString;

        string updated = RemovePathSegment(rawPath, targetSegment);
        if (string.Equals(updated, rawPath, StringComparison.Ordinal))
            return;

        envKey.SetValue("Path", updated, kind);
        BroadcastEnvironmentChange();
    }

    public static void BroadcastEnvironmentChange()
    {
        try
        {
            SendMessageTimeoutW(
                HwndBroadcast,
                WmSettingChange,
                UIntPtr.Zero,
                "Environment",
                SmtoAbortIfHung,
                2000,
                out _);
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("CleanupExecutor", $"WM_SETTINGCHANGE broadcast failed: {ex.Message}");
        }
    }

    private static int RunExternalTool(string fileName, IReadOnlyList<string> args)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (string arg in args)
            psi.ArgumentList.Add(arg);

        using var proc = Process.Start(psi);
        if (proc == null) return -1;
        if (!proc.WaitForExit(10_000))
        {
            try { proc.Kill(entireProcessTree: true); }
            catch (Exception ex) { StudioLogService.Warn("CleanupExecutor", $"Kill on timeout failed ({fileName}): {ex.Message}"); }
            return -1;
        }
        return proc.ExitCode;
    }
}
