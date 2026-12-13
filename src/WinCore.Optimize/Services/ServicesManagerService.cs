using System.Text.Json;
using WinCore.Optimize.Models;
using WinCore.Shared;

namespace WinCore.Optimize.Services;

public sealed class ServicesManagerService
{
    private static readonly HashSet<string> CriticalKernelServices = new(StringComparer.OrdinalIgnoreCase)
    {
        "RpcSs", "RpcEptMapper", "DcomLaunch", "LSM", "SamSs", "Wininit",
        "lsass", "csrss", "PlugPlay", "Power", "EventLog", "BFE", "mpssvc"
    };

    public static bool IsProtectedService(string? serviceName) =>
        string.IsNullOrWhiteSpace(serviceName) || CriticalKernelServices.Contains(serviceName.Trim());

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
        var res = await ProcessRunner.RunAsync("sc.exe", $"start \"{name}\"", 15_000, null, null, ct).ConfigureAwait(false);
        return (res.Success, res.Success ? $"Started {name}" : (string.IsNullOrWhiteSpace(res.StandardError) ? res.StandardOutput : res.StandardError));
    }

    public async Task<(bool Success, string Message)> StopServiceAsync(string name, CancellationToken ct = default)
    {
        if (IsProtectedService(name))
            return (false, LocalizationService.T("Kritik sistem hizmeti durdurulamaz.", "Critical system service cannot be stopped."));
        var res = await ProcessRunner.RunAsync("sc.exe", $"stop \"{name}\"", 15_000, null, null, ct).ConfigureAwait(false);
        return (res.Success, res.Success ? $"Stopped {name}" : (string.IsNullOrWhiteSpace(res.StandardError) ? res.StandardOutput : res.StandardError));
    }

    public async Task<(bool Success, string Message)> RestartServiceAsync(string name, CancellationToken ct = default)
    {
        if (IsProtectedService(name))
            return (false, LocalizationService.T("Kritik sistem hizmeti yeniden başlatılamaz.", "Critical system service cannot be restarted."));
        var safe = name.Replace("'", "''");
        var res = await PowerShellRunner.RunScriptAsync($"Restart-Service -Name '{safe}' -Force -ErrorAction Stop; Write-Output 'Restarted {safe}'", 20_000, null, ct).ConfigureAwait(false);
        return (res.Success, res.Success ? res.StandardOutput : res.StandardError);
    }

    public async Task<(bool Success, string Message)> SetStartupTypeAsync(string name, string scStartMode, CancellationToken ct = default)
    {
        if (scStartMode.Equals("disabled", StringComparison.OrdinalIgnoreCase) && IsProtectedService(name))
            return (false, LocalizationService.T("Kritik sistem hizmeti devre dışı bırakılamaz.", "Critical system service cannot be disabled."));
        var res = await ProcessRunner.RunAsync("sc.exe", $"config \"{name}\" start= {scStartMode}", 15_000, null, null, ct).ConfigureAwait(false);
        return (res.Success, res.Success ? $"{name} -> {scStartMode}" : (string.IsNullOrWhiteSpace(res.StandardError) ? res.StandardOutput : res.StandardError));
    }

    private static string GetStr(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
