using System.Diagnostics;
using System.Net.Sockets;
using WinCore.Optimize.Models;
using WinCore.Shared;

namespace WinCore.Optimize.Services;

public sealed class DnsService
{
    public async Task BenchmarkProvidersAsync(IReadOnlyList<DnsProviderInfo> providers, CancellationToken ct = default)
    {
        var tasks = providers.Select(async p =>
        {
            if (string.IsNullOrWhiteSpace(p.Primary)) return;
            var sw = Stopwatch.StartNew();
            try
            {
                using var tcp = new TcpClient();
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(1500);
                await tcp.ConnectAsync(p.Primary, 53, timeout.Token).ConfigureAwait(false);
                sw.Stop();
                p.LatencyMs = Math.Max(1, sw.ElapsedMilliseconds);
            }
            catch
            {
                p.LatencyMs = null;
            }
        });
        await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    private static string PsEscape(string? value) => (value ?? string.Empty).Replace("'", "''");

    public async Task<ProcessExecutionResult> ApplyDnsAsync(
        DnsProviderInfo provider, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var p1 = PsEscape(provider.Primary);
        var p2 = PsEscape(provider.Secondary);
        var p6_1 = PsEscape(provider.Primary6);
        var p6_2 = PsEscape(provider.Secondary6);
        var doh = PsEscape(provider.DohTemplate);
        var name = PsEscape(provider.DisplayName);

        var v4 = string.IsNullOrWhiteSpace(provider.Secondary)
            ? $"'{p1}'"
            : $"'{p1}','{p2}'";

        var v6Addrs = string.IsNullOrWhiteSpace(provider.Secondary6)
            ? $"'{p6_1}'"
            : $"'{p6_1}','{p6_2}'";

        var v6Block = !string.IsNullOrWhiteSpace(provider.Primary6)
            ? $"try {{ Set-DnsClientServerAddress -InterfaceIndex $a.ifIndex -ServerAddresses @({v6Addrs}) -ErrorAction Stop }} catch {{}}"
            : "";

        var dohBlock = !string.IsNullOrWhiteSpace(provider.DohTemplate)
            ? $"if (Get-Command Add-DnsClientDohServerAddress -ErrorAction SilentlyContinue) {{ try {{ Add-DnsClientDohServerAddress -ServerAddress '{p1}' -DohTemplate '{doh}' -AllowFallbackToUdp $false -AutoUpgrade $true -ErrorAction SilentlyContinue }} catch {{}} }}"
            : "";

        var script = $$"""
            $adapters = Get-NetAdapter | Where-Object { $_.Status -eq 'Up' }
            foreach ($a in $adapters) {
                Set-DnsClientServerAddress -InterfaceIndex $a.ifIndex -ServerAddresses @({{v4}}) -ErrorAction Stop
                {{v6Block}}
            }
            {{dohBlock}}
            ipconfig /flushdns | Out-Null
            Write-Output ('DNS applied: ' + '{{name}}' + ' (' + '{{p1}}' + ')')
            """;

        StudioLogService.Command("DNS", $"Applying DNS: {provider.DisplayName}");
        return await PowerShellRunner.RunScriptAsync(script, 25_000, progress, ct).ConfigureAwait(false);
    }

    public async Task<ProcessExecutionResult> ResetToDhcpAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var script = """
            $adapters = Get-NetAdapter | Where-Object { $_.Status -eq 'Up' }
            foreach ($a in $adapters) {
                Set-DnsClientServerAddress -InterfaceIndex $a.ifIndex -ResetServerAddresses -ErrorAction SilentlyContinue
            }
            ipconfig /flushdns | Out-Null
            Write-Output 'DNS reset to Automatic (DHCP).'
            """;
        StudioLogService.Command("DNS", "Resetting DNS to DHCP");
        return await PowerShellRunner.RunScriptAsync(script, 20_000, progress, ct).ConfigureAwait(false);
    }
}
