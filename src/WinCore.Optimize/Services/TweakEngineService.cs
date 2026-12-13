using System.Diagnostics;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;
using WinCore.Optimize.Models;
using WinCore.Shared;

namespace WinCore.Optimize.Services;

public sealed class TweakEngineService
{
    private const uint WmSettingChange = 0x001A;
    private const uint SmtoAbortIfHung = 0x0002;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(
        IntPtr hWnd, uint msg, UIntPtr wParam, string lParam, uint flags, uint timeout, out UIntPtr result);

    public Task EvaluateAppliedStatesAsync(IEnumerable<TweakDefinition> tweaks, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            foreach (var tweak in tweaks)
            {
                ct.ThrowIfCancellationRequested();
                tweak.IsApplied = CheckTweakApplied(tweak);
            }
        }, ct);
    }

    public bool CheckTweakApplied(TweakDefinition tweak)
    {
        if (tweak.Registry.Count > 0)
        {
            int checkedCount = 0;
            int matchedCount = 0;
            foreach (var r in tweak.Registry)
            {
                if (string.IsNullOrWhiteSpace(r.Path) || string.IsNullOrWhiteSpace(r.Name)) continue;
                checkedCount++;
                var actual = ReadRegistryValueAsString(r.Path, r.Name);
                if (r.Value.Equals("<RemoveEntry>", StringComparison.OrdinalIgnoreCase))
                {
                    if (actual is null) matchedCount++;
                }
                else if (actual is not null && actual.Equals(r.Value, StringComparison.OrdinalIgnoreCase))
                {
                    matchedCount++;
                }
            }
            if (checkedCount > 0)
                return matchedCount == checkedCount;
        }

        if (tweak.Services.Count > 0)
        {
            foreach (var s in tweak.Services)
            {
                var current = ReadServiceStartType(s.Name);
                var expected = MapStartTypeToDword(s.StartupType);
                if (current.HasValue && expected.HasValue && current.Value != expected.Value)
                    return false;
            }
            return true;
        }

        // Script-only well-known checks
        return tweak.Key switch
        {
            "WPFTweaksRightClickMenu" =>
                Registry.CurrentUser.OpenSubKey(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32") != null,
            "WPFTweaksSvcHostSplitting" =>
                ReadRegistryValueAsString(@"HKLM:\SYSTEM\CurrentControlSet\Control", "SvcHostSplitThresholdInKB") is string sv &&
                long.TryParse(sv, out var kb) && kb > 4_000_000,
            _ => false
        };
    }

    public async Task<(int Succeeded, int Failed)> ApplyTweaksAsync(
        IReadOnlyList<TweakDefinition> selectedTweaks,
        IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        // Always run Restore Point first if selected
        var ordered = selectedTweaks
            .OrderByDescending(t => t.Key.Equals("WPFTweaksRestorePoint", StringComparison.OrdinalIgnoreCase))
            .ToList();

        int ok = 0, fail = 0;
        foreach (var tweak in ordered)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report($"[Apply] {tweak.Content}...");
            StudioLogService.Command("Optimize", $"Applying tweak: {tweak.Key} ({tweak.Content})");
            bool success = await ExecuteSingleTweakAsync(tweak, undo: false, progress, ct).ConfigureAwait(false);
            if (success)
            {
                ok++;
                tweak.IsApplied = true;
            }
            else fail++;
        }

        BroadcastSettingChange();
        return (ok, fail);
    }

    public async Task<(int Succeeded, int Failed)> UndoTweaksAsync(
        IReadOnlyList<TweakDefinition> selectedTweaks,
        IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        int ok = 0, fail = 0;
        foreach (var tweak in selectedTweaks)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report($"[Undo] {tweak.Content}...");
            StudioLogService.Command("Optimize", $"Undoing tweak: {tweak.Key} ({tweak.Content})");
            bool success = await ExecuteSingleTweakAsync(tweak, undo: true, progress, ct).ConfigureAwait(false);
            if (success)
            {
                ok++;
                tweak.IsApplied = false;
            }
            else fail++;
        }

        BroadcastSettingChange();
        return (ok, fail);
    }

    public async Task<bool> TogglePreferenceAsync(TweakDefinition toggleTweak, bool enable, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var ok = await ExecuteSingleTweakAsync(toggleTweak, undo: !enable, progress, ct).ConfigureAwait(false);
        if (ok)
        {
            toggleTweak.IsApplied = enable;
            BroadcastSettingChange();
        }
        return ok;
    }

    public static void ExportConfigJson(IEnumerable<string> selectedKeys, string filePath)
    {
        var list = selectedKeys.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        var json = JsonSerializer.Serialize(list, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(filePath, json);
    }

    public static List<string> ImportConfigJson(string filePath)
    {
        var text = File.ReadAllText(filePath);
        using var doc = JsonDocument.Parse(text);
        var keys = new List<string>();

        if (doc.RootElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                if (el.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(el.GetString()))
                    keys.Add(el.GetString()!);
            }
        }
        else if (doc.RootElement.ValueKind == JsonValueKind.Object)
        {
            // Legacy WinUtil object format flattening
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var el in prop.Value.EnumerateArray())
                        if (el.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(el.GetString()))
                            keys.Add(el.GetString()!);
                }
            }
        }
        return keys.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<ProcessExecutionResult> AddUltimatePerformancePlanAsync(CancellationToken ct = default)
    {
        var script = """
            $existing = powercfg /list | Select-String -Pattern 'Ultimate Performance|Nihai Performans'
            if (-not $existing) {
                powercfg -duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61
            }
            $line = powercfg /list | Select-String -Pattern 'Ultimate Performance|Nihai Performans' | Select-Object -First 1
            if ($line -and $line.ToString() -match '([0-9a-fA-F-]{36})') {
                powercfg /setactive $Matches[1]
                Write-Output "Activated Ultimate Performance: $($Matches[1])"
            }
            """;
        return await PowerShellRunner.RunScriptAsync(script, 20_000, null, ct).ConfigureAwait(false);
    }

    public async Task<ProcessExecutionResult> RemoveUltimatePerformancePlanAsync(CancellationToken ct = default) =>
        await ProcessRunner.RunAsync("powercfg.exe", "/restoredefaultschemes", 15_000, null, null, ct).ConfigureAwait(false);

    public async Task<(bool Success, string Message)> LaunchOosu10Async(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        try
        {
            var dest = Path.Combine(AppPaths.ToolsCacheDir, "OOSU10.exe");
            if (!File.Exists(dest))
            {
                progress?.Report(LocalizationService.T("O&O ShutUp10++ indiriliyor...", "Downloading O&O ShutUp10++..."));
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
                var bytes = await http.GetByteArrayAsync("https://dl5.oo-software.com/files/ooshutup10/OOSU10.exe", ct).ConfigureAwait(false);
                await File.WriteAllBytesAsync(dest, bytes, ct).ConfigureAwait(false);
            }
            Process.Start(new ProcessStartInfo(dest) { UseShellExecute = true });
            return (true, LocalizationService.T("O&O ShutUp10++ başlatıldı.", "O&O ShutUp10++ launched."));
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private async Task<bool> ExecuteSingleTweakAsync(
        TweakDefinition tweak, bool undo, IProgress<string>? progress, CancellationToken ct)
    {
        bool allOk = true;

        foreach (var reg in tweak.Registry)
        {
            var targetVal = undo ? reg.OriginalValue : reg.Value;
            if (!WriteRegistryValue(reg.Path, reg.Name, reg.Type, targetVal))
            {
                allOk = false;
                StudioLogService.Warn("Optimize", $"Registry write failed: {reg.Path}\\{reg.Name}");
            }
        }

        foreach (var svc in tweak.Services)
        {
            var targetType = undo ? svc.OriginalType : svc.StartupType;
            var expectedCurrent = undo ? svc.StartupType : svc.OriginalType;
            if (!await SetServiceStartTypeSafeAsync(svc.Name, targetType, expectedCurrent, ct).ConfigureAwait(false))
                allOk = false;
        }

        var scripts = undo ? tweak.UndoScripts : tweak.InvokeScripts;
        foreach (var script in scripts)
        {
            if (string.IsNullOrWhiteSpace(script)) continue;
            var res = await PowerShellRunner.RunScriptAsync(script, 90_000, progress, ct).ConfigureAwait(false);
            if (!res.Success && !string.IsNullOrWhiteSpace(res.StandardError))
            {
                StudioLogService.Warn("Optimize", $"Script warning ({tweak.Key}): {res.StandardError}");
            }
        }

        return allOk;
    }

    private static (RegistryKey? Hive, string SubPath) ParseRegistryPath(string rawPath)
    {
        var p = rawPath.Trim().Replace("HKLM:\\", "HKLM\\").Replace("HKCU:\\", "HKCU\\")
            .Replace("HKCR:\\", "HKCR\\").Replace("HKU:\\", "HKU\\").Replace('/', '\\');

        if (p.StartsWith(@"HKLM\", StringComparison.OrdinalIgnoreCase)) return (Registry.LocalMachine, p[5..]);
        if (p.StartsWith(@"HKEY_LOCAL_MACHINE\", StringComparison.OrdinalIgnoreCase)) return (Registry.LocalMachine, p[19..]);
        if (p.StartsWith(@"HKCU\", StringComparison.OrdinalIgnoreCase)) return (Registry.CurrentUser, p[5..]);
        if (p.StartsWith(@"HKEY_CURRENT_USER\", StringComparison.OrdinalIgnoreCase)) return (Registry.CurrentUser, p[18..]);
        if (p.StartsWith(@"HKCR\", StringComparison.OrdinalIgnoreCase)) return (Registry.ClassesRoot, p[5..]);
        if (p.StartsWith(@"HKU\", StringComparison.OrdinalIgnoreCase)) return (Registry.Users, p[4..]);
        return (null, string.Empty);
    }

    private static string? ReadRegistryValueAsString(string path, string name)
    {
        var (hive, sub) = ParseRegistryPath(path);
        if (hive is null || string.IsNullOrWhiteSpace(sub)) return null;
        try
        {
            using var key = hive.OpenSubKey(sub, writable: false);
            var val = key?.GetValue(name);
            return val?.ToString();
        }
        catch
        {
            return null;
        }
    }

    private static bool WriteRegistryValue(string path, string name, string type, string value)
    {
        var (hive, sub) = ParseRegistryPath(path);
        if (hive is null || string.IsNullOrWhiteSpace(sub)) return false;

        try
        {
            if (value.Equals("<RemoveEntry>", StringComparison.OrdinalIgnoreCase))
            {
                using var key = hive.OpenSubKey(sub, writable: true);
                key?.DeleteValue(name, throwOnMissingValue: false);
                return true;
            }

            using var writable = hive.CreateSubKey(sub, writable: true);
            if (writable is null) return false;

            switch (type.ToLowerInvariant())
            {
                case "dword":
                    writable.SetValue(name, int.TryParse(value, out var dw) ? dw : 0, RegistryValueKind.DWord);
                    break;
                case "qword":
                    writable.SetValue(name, long.TryParse(value, out var qw) ? qw : 0L, RegistryValueKind.QWord);
                    break;
                case "expandstring":
                    writable.SetValue(name, value, RegistryValueKind.ExpandString);
                    break;
                case "multistring":
                    writable.SetValue(name, value.Split('\n'), RegistryValueKind.MultiString);
                    break;
                default:
                    writable.SetValue(name, value, RegistryValueKind.String);
                    break;
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static int? ReadServiceStartType(string serviceName)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{serviceName}", false);
            if (key?.GetValue("Start") is int startVal) return startVal;
        }
        catch { }
        return null;
    }

    private static int? MapStartTypeToDword(string? type) => type?.ToLowerInvariant() switch
    {
        "automatic" or "auto" or "automaticdelayedstart" => 2,
        "manual" or "demand" => 3,
        "disabled" => 4,
        _ => null
    };

    private static async Task<bool> SetServiceStartTypeSafeAsync(
        string serviceName, string targetType, string expectedCurrent, CancellationToken ct)
    {
        var scStart = targetType.ToLowerInvariant() switch
        {
            "automatic" or "auto" => "auto",
            "automaticdelayedstart" => "delayed-auto",
            "manual" => "demand",
            "disabled" => "disabled",
            _ => string.Empty
        };
        if (string.IsNullOrEmpty(scStart)) return true;

        var res = await ProcessRunner.RunAsync("sc.exe", $"config \"{serviceName}\" start= {scStart}", 10_000, null, null, ct)
            .ConfigureAwait(false);
        return res.ExitCode is 0 or 1060; // 1060 = service does not exist on this edition
    }

    public static void BroadcastSettingChange()
    {
        try
        {
            SendMessageTimeout(new IntPtr(0xFFFF), WmSettingChange, UIntPtr.Zero, "ImmersiveColorSet",
                SmtoAbortIfHung, 100, out _);
        }
        catch { }
    }
}
