using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using WinCore.Network.Models;

namespace WinCore.Network.Services;

public sealed class GeoIpService : IDisposable
{
    // HTTPS provider (no plaintext HTTP leakage) with <= 15 req/min rate limit (4.2s interval = ~14.3 req/min)
    private const string HttpsEndpointFormat = "https://ipwho.is/{0}";
    private const int MaxCacheEntries = 2000;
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
        if (addr.IsIPv4MappedToIPv6) addr = addr.MapToIPv4();
        if (IPAddress.IsLoopback(addr)) return false;

        if (addr.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
        {
            var b = addr.GetAddressBytes();
            if (b[0] == 10) return false;
            if (b[0] == 127) return false;
            if (b[0] == 0) return false;
            if (b[0] == 100 && b[1] >= 64 && b[1] <= 127) return false; // RFC 6598 CGNAT
            if (b[0] == 169 && b[1] == 254) return false;
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return false;
            if (b[0] == 192 && b[1] == 0 && b[2] == 2) return false;   // TEST-NET-1
            if (b[0] == 192 && b[1] == 168) return false;
            if (b[0] == 198 && (b[1] == 18 || b[1] == 19)) return false; // Benchmark
            if (b[0] == 198 && b[1] == 51 && b[2] == 100) return false; // TEST-NET-2
            if (b[0] == 203 && b[1] == 0 && b[2] == 113) return false;  // TEST-NET-3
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
        // Strict <= 15 requests/minute pacing (4.2s between requests)
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(4200));
        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                if (_pending.IsEmpty) continue;
                var ip = _pending.Keys.FirstOrDefault();
                if (string.IsNullOrWhiteSpace(ip)) continue;
                _pending.TryRemove(ip, out _);

                try
                {
                    var url = string.Format(HttpsEndpointFormat, Uri.EscapeDataString(ip));
                    using var resp = await _http.GetAsync(url, ct).ConfigureAwait(false);
                    if (!resp.IsSuccessStatusCode)
                    {
                        SetCache(ip, new GeoIpInfo { Ip = ip }, DateTime.UtcNow + FailureBackoff);
                        continue;
                    }

                    var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                    using var doc = JsonDocument.Parse(json);
                    var el = doc.RootElement;
                    if (el.ValueKind != JsonValueKind.Object)
                    {
                        SetCache(ip, new GeoIpInfo { Ip = ip }, DateTime.UtcNow + FailureBackoff);
                        continue;
                    }

                    var ok = el.TryGetProperty("success", out var succ) && succ.ValueKind == JsonValueKind.True;
                    if (!ok)
                    {
                        SetCache(ip, new GeoIpInfo { Ip = ip }, DateTime.UtcNow + FailureBackoff);
                        continue;
                    }

                    var isp = "";
                    var org = "";
                    if (el.TryGetProperty("connection", out var conn) && conn.ValueKind == JsonValueKind.Object)
                    {
                        isp = conn.TryGetProperty("isp", out var iEl) && iEl.ValueKind == JsonValueKind.String ? iEl.GetString() ?? "" : "";
                        org = conn.TryGetProperty("org", out var oEl) && oEl.ValueKind == JsonValueKind.String ? oEl.GetString() ?? "" : "";
                    }

                    var info = new GeoIpInfo
                    {
                        Ip = ip,
                        Country = el.TryGetProperty("country", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() ?? "" : "",
                        CountryCode = el.TryGetProperty("country_code", out var cc) && cc.ValueKind == JsonValueKind.String ? cc.GetString() ?? "" : "",
                        City = el.TryGetProperty("city", out var ci) && ci.ValueKind == JsonValueKind.String ? ci.GetString() ?? "" : "",
                        Isp = isp,
                        Org = org
                    };
                    SetCache(ip, info, DateTime.UtcNow + CacheTtl);
                }
                catch
                {
                    SetCache(ip, new GeoIpInfo { Ip = ip }, DateTime.UtcNow + FailureBackoff);
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    private void SetCache(string ip, GeoIpInfo info, DateTime expires)
    {
        if (_cache.Count >= MaxCacheEntries)
            EvictOldEntries();

        _cache[ip] = (info, expires);
    }

    private void EvictOldEntries()
    {
        var now = DateTime.UtcNow;
        foreach (var kvp in _cache)
        {
            if (kvp.Value.Expires <= now)
                _cache.TryRemove(kvp.Key, out _);
        }

        if (_cache.Count >= MaxCacheEntries)
        {
            var oldest = _cache
                .OrderBy(kvp => kvp.Value.Expires)
                .Take(_cache.Count - MaxCacheEntries + 200)
                .Select(kvp => kvp.Key)
                .ToList();
            foreach (var key in oldest)
                _cache.TryRemove(key, out _);
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        try { _workerTask.Wait(300); } catch { }
        _cts.Dispose();
        _http.Dispose();
    }
}
