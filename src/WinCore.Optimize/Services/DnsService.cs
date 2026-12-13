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

    public async Task<ProcessExecutionResult> ApplyDnsAsync(
        DnsProviderInfo provider, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var v4 = string.IsNullOrWhiteSpace(provider.Secondary)
            ? $"'{provider.Primary}'"
            : $"'{provider.Primary}','{provider.Secondary}'";

        var v6Block = !string.IsNullOrWhiteSpace(provider.Primary6)
            ? $"try {{ Set-DnsClientServerAddress -InterfaceIndex $a.ifIndex -ServerAddresses @('{provider.Primary6}','{provider.Secondary6}') -ErrorAction Stop }} catch {{}}"
            : "";

        var dohBlock = !string.IsNullOrWhiteSpace(provider.DohTemplate)
            ? $"if (Get-Command Add-DnsClientDohServerAddress -ErrorAction SilentlyContinue) {{ try {{ Add-DnsClientDohServerAddress -ServerAddress '{provider.Primary}' -DohTemplate '{provider.DohTemplate}' -AllowFallbackToUdp $false -AutoUpgrade $true -ErrorAction SilentlyContinue }} catch {{}} }}"
            : "";

        var script = $$"""
            $adapters = Get-NetAdapter | Where-Object { $_.Status -eq 'Up' }
            foreach ($a in $adapters) {
                Set-DnsClientServerAddress -InterfaceIndex $a.ifIndex -ServerAddresses @({{v4}}) -ErrorAction SilentlyContinue
                {{v6Block}}
            }
            {{dohBlock}}
            ipconfig /flushdns | Out-Null
            Write-Output "DNS applied: {{provider.DisplayName}} ({{provider.Primary}})"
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
