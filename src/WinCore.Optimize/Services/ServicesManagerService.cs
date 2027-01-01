using System.Text.Json;
using System.Text.RegularExpressions;
using WinCore.Optimize.Models;
using WinCore.Shared;

namespace WinCore.Optimize.Services;

public sealed partial class ServicesManagerService
{
    private static readonly HashSet<string> CriticalKernelServices = new(StringComparer.OrdinalIgnoreCase)
    {
        "RpcSs", "RpcEptMapper", "DcomLaunch", "LSM", "SamSs", "Wininit",
        "lsass", "csrss", "PlugPlay", "Power", "EventLog", "BFE", "mpssvc"
    };

    private static readonly HashSet<string> AllowedScStartModes = new(StringComparer.OrdinalIgnoreCase)
    {
        "auto", "delayed-auto", "demand", "disabled"
    };

    public static bool IsProtectedService(string? serviceName) =>
        string.IsNullOrWhiteSpace(serviceName) || CriticalKernelServices.Contains(serviceName.Trim());

    public static bool IsAllowedStartMode(string? scStartMode) =>
        !string.IsNullOrWhiteSpace(scStartMode) && AllowedScStartModes.Contains(scStartMode.Trim());

    public static bool IsValidServiceName(string? serviceName) =>
        !string.IsNullOrWhiteSpace(serviceName) && ValidServiceNameRegex().IsMatch(serviceName.Trim());

    public async Task<List<WindowsServiceItem>> GetServicesAsync(CancellationToken ct = default)
    {
        var script = """
            Get-CimInstance Win32_Service -ErrorAction SilentlyContinue |
                Select-Object Name, DisplayName, State, StartMode, Description |
                Sort-Object DisplayName |
                ConvertTo-Json -Compress
            """;

        var list = new List<WindowsServiceItem>();
        var res = await PowerShellRunner.RunScriptAsync(script, 25_000, null, ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(res.StandardOutput)) return list;

        try
        {
            var idx = res.StandardOutput.IndexOfAny(['[', '{']);
            if (idx < 0) return list;
            using var doc = JsonDocument.Parse(res.StandardOutput[idx..]);
            var items = doc.RootElement.ValueKind == JsonValueKind.Array
                ? doc.RootElement.EnumerateArray().ToList()
                : [doc.RootElement];

            foreach (var el in items)
            {
                if (el.ValueKind != JsonValueKind.Object) continue;
                list.Add(new WindowsServiceItem
                {
                    Name = GetStr(el, "Name"),
                    DisplayName = GetStr(el, "DisplayName"),
                    Status = GetStr(el, "State"),
                    StartType = GetStr(el, "StartMode"),
                    Description = GetStr(el, "Description")
                });
            }
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Services", $"Service query parse error: {ex.Message}");
        }
        return list;
    }

    public async Task<(bool Success, string Message)> StartServiceAsync(string name, CancellationToken ct = default)
    {
        if (!IsValidServiceName(name))
            return (false, LocalizationService.T("Geçersiz hizmet adı.", "Invalid service name."));

        var res = await ProcessRunner.RunAsync("sc.exe", $"start \"{name}\"", 15_000, null, null, ct).ConfigureAwait(false);
        return (res.Success, res.Success
            ? LocalizationService.Format("{0} hizmeti başlatıldı.", "Started service {0}.", name)
            : (string.IsNullOrWhiteSpace(res.StandardError) ? res.StandardOutput : res.StandardError));
    }

    public async Task<(bool Success, string Message)> StopServiceAsync(string name, CancellationToken ct = default)
    {
        if (!IsValidServiceName(name))
            return (false, LocalizationService.T("Geçersiz hizmet adı.", "Invalid service name."));
        if (IsProtectedService(name))
            return (false, LocalizationService.T("Kritik sistem hizmeti durdurulamaz.", "Critical system service cannot be stopped."));
        var res = await ProcessRunner.RunAsync("sc.exe", $"stop \"{name}\"", 15_000, null, null, ct).ConfigureAwait(false);
        return (res.Success, res.Success
            ? LocalizationService.Format("{0} hizmeti durduruldu.", "Stopped service {0}.", name)
            : (string.IsNullOrWhiteSpace(res.StandardError) ? res.StandardOutput : res.StandardError));
    }

    public async Task<(bool Success, string Message)> RestartServiceAsync(string name, CancellationToken ct = default)
    {
        if (!IsValidServiceName(name))
            return (false, LocalizationService.T("Geçersiz hizmet adı.", "Invalid service name."));
        if (IsProtectedService(name))
            return (false, LocalizationService.T("Kritik sistem hizmeti yeniden başlatılamaz.", "Critical system service cannot be restarted."));
        var safe = name.Replace("'", "''");
        var res = await PowerShellRunner.RunScriptAsync($"Restart-Service -Name '{safe}' -Force -ErrorAction Stop; Write-Output 'OK'", 20_000, null, ct).ConfigureAwait(false);
        return (res.Success, res.Success
            ? LocalizationService.Format("{0} hizmeti yeniden başlatıldı.", "Restarted service {0}.", name)
            : res.StandardError);
    }

    public async Task<(bool Success, string Message)> SetStartupTypeAsync(string name, string scStartMode, CancellationToken ct = default)
    {
        if (!IsValidServiceName(name))
            return (false, LocalizationService.T("Geçersiz hizmet adı.", "Invalid service name."));

        var mode = scStartMode.Trim().ToLowerInvariant();
        if (!IsAllowedStartMode(mode))
            return (false, LocalizationService.Format("Geçersiz başlangıç türü: {0}", "Invalid startup mode: {0}", scStartMode));

        if ((mode == "disabled" || mode == "demand") && IsProtectedService(name))
            return (false, LocalizationService.T(
                "Kritik sistem hizmeti devre dışı bırakılamaz veya elle (demand) moduna alınamaz.",
                "Critical system service cannot be disabled or set to manual (demand)."));

        var res = await ProcessRunner.RunAsync("sc.exe", $"config \"{name}\" start= {mode}", 15_000, null, null, ct).ConfigureAwait(false);
        return (res.Success, res.Success
            ? LocalizationService.Format("{0} başlangıç türü '{1}' olarak ayarlandı.", "{0} startup mode set to '{1}'.", name, mode)
            : (string.IsNullOrWhiteSpace(res.StandardError) ? res.StandardOutput : res.StandardError));
    }

    private static string GetStr(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    [GeneratedRegex(@"^[A-Za-z0-9._-]+$")]
    private static partial Regex ValidServiceNameRegex();
}
