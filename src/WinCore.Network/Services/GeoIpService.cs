using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using WinCore.Network.Models;

namespace WinCore.Network.Services;

public sealed class GeoIpService : IDisposable
{
    private const string BatchUrl = "http://ip-api.com/batch?fields=status,query,country,countryCode,city,isp,org";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromHours(1);
    private static readonly TimeSpan FailureBackoff = TimeSpan.FromMinutes(2);

    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(4) };
    private readonly ConcurrentDictionary<string, (GeoIpInfo Info, DateTime Expires)> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _workerTask;

    public GeoIpService()
    {
        _workerTask = Task.Run(() => WorkerLoopAsync(_cts.Token));
    }

    public GeoIpInfo? Lookup(string ip)
    {
        if (string.IsNullOrWhiteSpace(ip) || !IsPublicIp(ip))
            return null;

        if (_cache.TryGetValue(ip, out var entry) && entry.Expires > DateTime.UtcNow)
            return string.IsNullOrWhiteSpace(entry.Info.CountryCode) ? null : entry.Info;

        _pending.TryAdd(ip, 0);
        return null;
    }

    public static bool IsPublicIp(string ip)
    {
        if (!IPAddress.TryParse(ip, out var addr)) return false;
        if (IPAddress.IsLoopback(addr)) return false;

        if (addr.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
        {
            var b = addr.GetAddressBytes();
            if (b[0] == 10) return false;
            if (b[0] == 127) return false;
            if (b[0] == 0) return false;
            if (b[0] == 169 && b[1] == 254) return false;
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return false;
            if (b[0] == 192 && b[1] == 168) return false;
            if (b[0] >= 224) return false; // multicast/reserved
            return true;
        }

        if (addr.IsIPv6LinkLocal || addr.IsIPv6Multicast || addr.IsIPv6SiteLocal || addr.Equals(IPAddress.IPv6Any))
            return false;

        var bytes = addr.GetAddressBytes();
        if ((bytes[0] & 0xFE) == 0xFC) return false; // fc00::/7 ULA
        return true;
    }

    private async Task WorkerLoopAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(1500));
        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                if (_pending.IsEmpty) continue;
                var batch = _pending.Keys.Take(50).ToList();
                foreach (var ip in batch) _pending.TryRemove(ip, out _);
                if (batch.Count == 0) continue;

                try
                {
                    var payload = JsonSerializer.Serialize(batch);
                    using var content = new StringContent(payload, Encoding.UTF8, "application/json");
                    using var resp = await _http.PostAsync(BatchUrl, content, ct).ConfigureAwait(false);
                    if (!resp.IsSuccessStatusCode)
                    {
                        MarkBackoff(batch);
                        continue;
                    }

                    var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                    using var doc = JsonDocument.Parse(json);
                    if (doc.RootElement.ValueKind != JsonValueKind.Array) continue;

                    var expiry = DateTime.UtcNow + CacheTtl;
                    foreach (var el in doc.RootElement.EnumerateArray())
                    {
                        var query = el.TryGetProperty("query", out var q) ? q.GetString() ?? "" : "";
                        var status = el.TryGetProperty("status", out var s) ? s.GetString() ?? "" : "";
                        if (string.IsNullOrWhiteSpace(query)) continue;

                        if (status == "success")
                        {
                            var info = new GeoIpInfo
                            {
                                Ip = query,
                                Country = el.TryGetProperty("country", out var c) ? c.GetString() ?? "" : "",
                                CountryCode = el.TryGetProperty("countryCode", out var cc) ? cc.GetString() ?? "" : "",
                                City = el.TryGetProperty("city", out var ci) ? ci.GetString() ?? "" : "",
                                Isp = el.TryGetProperty("isp", out var isp) ? isp.GetString() ?? "" : "",
                                Org = el.TryGetProperty("org", out var org) ? org.GetString() ?? "" : ""
                            };
                            _cache[query] = (info, expiry);
                        }
                        else
                        {
                            _cache[query] = (new GeoIpInfo { Ip = query }, DateTime.UtcNow + FailureBackoff);
                        }
                    }
                }
                catch
                {
                    MarkBackoff(batch);
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    private void MarkBackoff(IEnumerable<string> ips)
    {
        var exp = DateTime.UtcNow + FailureBackoff;
        foreach (var ip in ips)
            _cache[ip] = (new GeoIpInfo { Ip = ip }, exp);
    }

    public void Dispose()
    {
        _cts.Cancel();
        try { _workerTask.Wait(300); } catch { }
        _cts.Dispose();
        _http.Dispose();
    }
}
