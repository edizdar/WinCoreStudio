using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using WinCore.Shared;

namespace WinCore.Network.Services;

public sealed partial class NetworkDiagnosticsService
{
    public static string SanitizeTarget(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var clean = SanitizeRegex().Replace(raw.Trim(), "");
        return clean.Length > 253 ? clean[..253] : clean;
    }

    public async Task<string> RunPingAsync(string target, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var clean = SanitizeTarget(target);
        if (string.IsNullOrEmpty(clean))
            return LocalizationService.T("Geçersiz hedef adresi.", "Invalid target host.");

        var sb = new StringBuilder();
        var header = $"PING {clean} (4 packets)...";
        sb.AppendLine(header);
        progress?.Report(header);

        using var ping = new Ping();
        var rtts = new List<long>();
        int lost = 0;

        for (int i = 1; i <= 4; i++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var reply = await ping.SendPingAsync(clean, 2000).ConfigureAwait(false);
                string line = reply.Status == IPStatus.Success
                    ? $"Reply from {reply.Address}: bytes={reply.Buffer.Length} time={reply.RoundtripTime}ms TTL={reply.Options?.Ttl}"
                    : $"Request #{i}: {reply.Status}";
                if (reply.Status == IPStatus.Success) rtts.Add(reply.RoundtripTime);
                else lost++;
                sb.AppendLine(line);
                progress?.Report(line);
            }
            catch (Exception ex)
            {
                lost++;
                var line = $"Error #{i}: {ex.Message}";
                sb.AppendLine(line);
                progress?.Report(line);
            }
            if (i < 4) await Task.Delay(300, ct).ConfigureAwait(false);
        }

        string summary = rtts.Count > 0
            ? $"\nSummary: Sent=4, Received={rtts.Count}, Lost={lost} | Min={rtts.Min()}ms, Avg={rtts.Average():0.#}ms, Max={rtts.Max()}ms"
            : $"\nSummary: Sent=4, Received=0, Lost={lost}";
        sb.AppendLine(summary);
        progress?.Report(summary);
        return sb.ToString().Trim();
    }

    public async Task<string> RunDnsLookupAsync(string target, CancellationToken ct = default)
    {
        var clean = SanitizeTarget(target);
        if (string.IsNullOrEmpty(clean))
            return LocalizationService.T("Geçersiz hedef adresi.", "Invalid target host.");

        var sb = new StringBuilder();
        sb.AppendLine($"DNS Lookup: {clean}");
        try
        {
            var entry = await Dns.GetHostEntryAsync(clean, ct).ConfigureAwait(false);
            sb.AppendLine($"Canonical Name: {entry.HostName}");
            foreach (var addr in entry.AddressList)
                sb.AppendLine($"  {addr.AddressFamily}: {addr}");
            if (entry.Aliases.Length > 0)
                sb.AppendLine("Aliases: " + string.Join(", ", entry.Aliases));
        }
        catch (Exception ex)
        {
            sb.AppendLine($"Lookup failed: {ex.Message}");
        }
        return sb.ToString().Trim();
    }

    public async Task<string> RunTracerouteAsync(string target, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var clean = SanitizeTarget(target);
        if (string.IsNullOrEmpty(clean))
            return LocalizationService.T("Geçersiz hedef adresi.", "Invalid target host.");

        var res = await ProcessRunner.RunAsync("tracert.exe", $"-d -h 15 -w 800 {clean}", 25_000, null, progress, ct)
            .ConfigureAwait(false);
        return string.IsNullOrWhiteSpace(res.StandardOutput) ? res.StandardError : res.StandardOutput;
    }

    [GeneratedRegex("[^a-zA-Z0-9.\\-:]")]
    private static partial Regex SanitizeRegex();
}
