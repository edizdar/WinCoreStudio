using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using WinCore.Optimize.Models;
using WinCore.Shared;

namespace WinCore.Optimize.Services;

public sealed partial class TweakEngineService
{
    private const uint WmSettingChange = 0x001A;
    private const uint SmtoAbortIfHung = 0x0002;
    private static readonly HttpClient SharedHttp = new() { Timeout = TimeSpan.FromSeconds(60) };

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
            int checkedCount = 0;
            int matchedCount = 0;
            foreach (var s in tweak.Services)
            {
                var current = ReadServiceStartType(s.Name);
                var expected = MapStartTypeToDword(s.StartupType);
                if (!current.HasValue || !expected.HasValue)
                    return false;

                checkedCount++;
                if (current.Value == expected.Value)
                    matchedCount++;
            }
            return checkedCount > 0 && matchedCount == checkedCount;
        }

        // Script-only well-known checks
        if (tweak.Key == "WPFTweaksRightClickMenu")
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32");
            return k != null;
        }

        if (tweak.Key == "WPFTweaksSvcHostSplitting")
        {
            return ReadRegistryValueAsString(@"HKLM:\SYSTEM\CurrentControlSet\Control", "SvcHostSplitThresholdInKB") is string sv &&
                   uint.TryParse(sv, out var kb) && kb > 4_000_000;
        }

        return false;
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
            progress?.Report(LocalizationService.Format("[Uygula] {0}...", "[Apply] {0}...", tweak.Content));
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
            progress?.Report(LocalizationService.Format("[Geri Al] {0}...", "[Undo] {0}...", tweak.Content));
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
        var dest = Path.Combine(AppPaths.ToolsCacheDir, "OOSU10.exe");
        var temp = dest + ".tmp";
        try
        {
            Directory.CreateDirectory(AppPaths.ToolsCacheDir);
            if (!File.Exists(dest))
            {
                progress?.Report(LocalizationService.T("O&O ShutUp10++ indiriliyor...", "Downloading O&O ShutUp10++..."));
                var bytes = await SharedHttp.GetByteArrayAsync("https://dl5.oo-software.com/files/ooshutup10/OOSU10.exe", ct).ConfigureAwait(false);
                await File.WriteAllBytesAsync(temp, bytes, ct).ConfigureAwait(false);

                progress?.Report(LocalizationService.T("Authenticode dijital imzası doğrulanıyor...", "Verifying Authenticode digital signature..."));
                var (sigOk, sigMsg) = await VerifyAuthenticodeSignatureAsync(temp, "O&O Software", ct).ConfigureAwait(false);
                if (!sigOk)
                {
                    TryDeleteFile(temp);
                    StudioLogService.Warn("Optimize", $"OOSU10 signature check failed: {sigMsg}");
                    return (false, LocalizationService.Format(
                        "O&O ShutUp10++ imza doğrulaması başarısız oldu, çalıştırılmadı: {0}",
                        "O&O ShutUp10++ signature verification failed, execution blocked: {0}",
                        sigMsg));
                }

                File.Move(temp, dest, overwrite: true);
            }
            else
            {
                var (sigOk, sigMsg) = await VerifyAuthenticodeSignatureAsync(dest, "O&O Software", ct).ConfigureAwait(false);
                if (!sigOk)
                {
                    TryDeleteFile(dest);
                    StudioLogService.Warn("Optimize", $"Cached OOSU10 signature check failed: {sigMsg}");
                    return (false, LocalizationService.Format(
                        "Önbellekteki O&O ShutUp10++ imza doğrulaması başarısız oldu ve silindi: {0}",
                        "Cached O&O ShutUp10++ signature verification failed and was removed: {0}",
                        sigMsg));
                }
            }

            Process.Start(new ProcessStartInfo(dest) { UseShellExecute = true });
            return (true, LocalizationService.T("O&O ShutUp10++ başlatıldı.", "O&O ShutUp10++ launched."));
        }
        catch (Exception ex)
        {
            TryDeleteFile(temp);
            StudioLogService.Warn("Optimize", $"LaunchOosu10Async failed: {ex.Message}");
            return (false, ex.Message);
        }
    }

    public static async Task<(bool Valid, string Detail)> VerifyAuthenticodeSignatureAsync(
        string filePath, string? expectedPublisherSubstring, CancellationToken ct = default)
    {
        if (!File.Exists(filePath))
            return (false, LocalizationService.T("Dosya bulunamadı.", "File not found."));

        var safePath = filePath.Replace("'", "''");
        var script = $$"""
            $sig = Get-AuthenticodeSignature -LiteralPath '{{safePath}}' -ErrorAction Stop
            [pscustomobject]@{
                Status = "$($sig.Status)"
                Subject = if ($sig.SignerCertificate) { "$($sig.SignerCertificate.Subject)" } else { '' }
                StatusMessage = "$($sig.StatusMessage)"
            } | ConvertTo-Json -Compress
            """;

        var res = await PowerShellRunner.RunScriptAsync(script, 20_000, null, ct).ConfigureAwait(false);
        if (!res.Success || string.IsNullOrWhiteSpace(res.StandardOutput))
            return (false, string.IsNullOrWhiteSpace(res.StandardError)
                ? LocalizationService.T("İmza durumu okunamadı.", "Could not read signature status.")
                : res.StandardError.Trim());

        try
        {
            var idx = res.StandardOutput.IndexOf('{');
            if (idx < 0) return (false, LocalizationService.T("İmza yanıtı geçersiz.", "Invalid signature response."));
            using var doc = JsonDocument.Parse(res.StandardOutput[idx..]);
            var root = doc.RootElement;
            var status = root.TryGetProperty("Status", out var st) ? st.GetString() ?? "" : "";
            var subject = root.TryGetProperty("Subject", out var sb) ? sb.GetString() ?? "" : "";
            var message = root.TryGetProperty("StatusMessage", out var sm) ? sm.GetString() ?? "" : "";

            if (!status.Equals("Valid", StringComparison.OrdinalIgnoreCase))
                return (false, $"{status}: {message}");

            if (!string.IsNullOrWhiteSpace(expectedPublisherSubstring) &&
                !subject.Contains(expectedPublisherSubstring, StringComparison.OrdinalIgnoreCase))
            {
                return (false, LocalizationService.Format(
                    "Beklenmeyen yayıncı: {0}", "Unexpected publisher: {0}", subject));
            }

            return (true, subject);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public static bool IsValidServiceName(string? serviceName) =>
        !string.IsNullOrWhiteSpace(serviceName) && ValidServiceNameRegex().IsMatch(serviceName.Trim());

    public static bool TryParseDwordValue(string raw, out int result)
    {
        result = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var s = raw.Trim();
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            if (uint.TryParse(s[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var uHex))
            {
                result = unchecked((int)uHex);
                return true;
            }
            return false;
        }
        if (uint.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var uVal))
        {
            result = unchecked((int)uVal);
            return true;
        }
        return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
    }

    public static bool TryParseBinaryValue(string raw, out byte[] bytes)
    {
        bytes = [];
        if (string.IsNullOrWhiteSpace(raw)) return true;
        var s = raw.Trim();
        if (s.Contains(',') || s.Contains('-') || s.Contains(' '))
        {
            var tokens = s.Split([',', '-', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var list = new List<byte>(tokens.Length);
            foreach (var tok in tokens)
            {
                var clean = tok.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? tok[2..] : tok;
                if (byte.TryParse(clean, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hb))
                    list.Add(hb);
                else if (byte.TryParse(tok, NumberStyles.Integer, CultureInfo.InvariantCulture, out var db))
                    list.Add(db);
                else
                    return false;
            }
            bytes = list.ToArray();
            return true;
        }

        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            s = s[2..];
        if (s.Length % 2 != 0)
            return false;
        try
        {
            bytes = Convert.FromHexString(s);
            return true;
        }
        catch
        {
            return false;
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
            if (!res.Success)
            {
                allOk = false;
                StudioLogService.Warn("Optimize", $"Script failed ({tweak.Key}): {res.StandardError}");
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
            return val switch
            {
                null => null,
                string[] multi => string.Join("\n", multi),
                byte[] bin => Convert.ToHexString(bin),
                _ => val.ToString()
            };
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Optimize", $"Registry read failed ({path}\\{name}): {ex.Message}");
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
                    writable.SetValue(name, TryParseDwordValue(value, out var dw) ? dw : 0, RegistryValueKind.DWord);
                    break;
                case "qword":
                    long qw = 0;
                    var s = value.Trim();
                    if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
                        ulong.TryParse(s[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var uqHex))
                        qw = unchecked((long)uqHex);
                    else if (ulong.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var uqVal))
                        qw = unchecked((long)uqVal);
                    else if (long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var lVal))
                        qw = lVal;
                    writable.SetValue(name, qw, RegistryValueKind.QWord);
                    break;
                case "binary":
                    if (!TryParseBinaryValue(value, out var bytes))
                        return false;
                    writable.SetValue(name, bytes, RegistryValueKind.Binary);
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
        catch (Exception ex)
        {
            StudioLogService.Warn("Optimize", $"Registry write failed ({path}\\{name}): {ex.Message}");
            return false;
        }
    }

    private static int? ReadServiceStartType(string serviceName)
    {
        if (!IsValidServiceName(serviceName)) return null;
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{serviceName}", false);
            if (key?.GetValue("Start") is int startVal) return startVal;
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Optimize", $"Service Start read failed ({serviceName}): {ex.Message}");
        }
        return null;
    }

    private static int? MapStartTypeToDword(string? type) => type?.ToLowerInvariant() switch
    {
        "automatic" or "auto" or "automaticdelayedstart" or "delayed-auto" => 2,
        "manual" or "demand" => 3,
        "disabled" => 4,
        _ => null
    };

    private static async Task<bool> SetServiceStartTypeSafeAsync(
        string serviceName, string targetType, string expectedCurrent, CancellationToken ct)
    {
        if (!IsValidServiceName(serviceName))
        {
            StudioLogService.Warn("Optimize", $"Rejected invalid service name: '{serviceName}'");
            return false;
        }

        var scStart = targetType.ToLowerInvariant() switch
        {
            "automatic" or "auto" => "auto",
            "automaticdelayedstart" or "delayed-auto" => "delayed-auto",
            "manual" or "demand" => "demand",
            "disabled" => "disabled",
            _ => string.Empty
        };
        if (string.IsNullOrEmpty(scStart)) return true;

        var current = ReadServiceStartType(serviceName);
        if (!current.HasValue)
            return true; // Service does not exist on this edition

        var targetDword = MapStartTypeToDword(scStart);
        var expectedDword = MapStartTypeToDword(expectedCurrent);

        if (targetDword.HasValue && current.Value == targetDword.Value)
            return true;

        if (expectedDword.HasValue && current.Value != expectedDword.Value)
        {
            StudioLogService.Warn("Optimize",
                $"Service '{serviceName}' current Start={current.Value} differs from expected={expectedDword.Value}; applying target='{scStart}'.");
        }

        var res = await ProcessRunner.RunAsync("sc.exe", $"config \"{serviceName}\" start= {scStart}", 10_000, null, null, ct)
            .ConfigureAwait(false);
        return res.ExitCode is 0 or 1060; // 1060 = service does not exist on this edition
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Optimize", $"Temp file cleanup failed ({path}): {ex.Message}");
        }
    }

    public static void BroadcastSettingChange()
    {
        try
        {
            SendMessageTimeout(new IntPtr(0xFFFF), WmSettingChange, UIntPtr.Zero, "ImmersiveColorSet",
                SmtoAbortIfHung, 100, out _);
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Optimize", $"WM_SETTINGCHANGE broadcast warning: {ex.Message}");
        }
    }

    [GeneratedRegex(@"^[A-Za-z0-9._-]+$")]
    private static partial Regex ValidServiceNameRegex();
}
