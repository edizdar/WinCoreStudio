using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using WinCore.Network.Models;
using WinCore.Shared;

namespace WinCore.Network.Native;

public sealed class ComFirewallService
{
    private const string StudioPrefix = "WinCore_Block_";
    private const string LegacyPrefix = "NetScope_Block_";

    public IReadOnlyList<ManagedFirewallRule> ListRules(bool includeAllWindowsRules = false)
    {
        var list = new List<ManagedFirewallRule>();
        try
        {
            var policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
            if (policyType is null) return list;
            dynamic? policy = Activator.CreateInstance(policyType);
            if (policy is null) return list;

            var grouped = new Dictionary<string, ManagedFirewallRule>(StringComparer.OrdinalIgnoreCase);
            foreach (dynamic rule in policy.Rules)
            {
                string name;
                try { name = (string?)rule.Name ?? string.Empty; } catch { continue; }
                bool isManaged = name.StartsWith(StudioPrefix, StringComparison.OrdinalIgnoreCase) ||
                                 name.StartsWith(LegacyPrefix, StringComparison.OrdinalIgnoreCase);

                if (!includeAllWindowsRules && !isManaged) continue;

                string app = string.Empty;
                string remote = string.Empty;
                bool enabled = false;
                int dir = 2;
                int action = 0;
                try
                {
                    app = (string?)rule.ApplicationName ?? string.Empty;
                    remote = (string?)rule.RemoteAddresses ?? string.Empty;
                    enabled = (bool)rule.Enabled;
                    dir = (int)rule.Direction;
                    action = (int)rule.Action;
                }
                catch { continue; }

                string dirText = dir == 1 ? "IN" : "OUT";
                string actionText = action == 0 ? "Block" : "Allow";

                if (isManaged)
                {
                    var baseId = StripDirectionSuffix(name);
                    var ruleType = baseId.Contains("_IP_", StringComparison.OrdinalIgnoreCase) ? "IP" : "App";
                    var target = ruleType == "App" ? app : remote;

                    if (grouped.TryGetValue(baseId, out var existing))
                    {
                        var combinedDir = existing.Direction.Contains(dirText) ? existing.Direction : "IN / OUT";
                        grouped[baseId] = new ManagedFirewallRule
                        {
                            Id = baseId,
                            Name = baseId,
                            RuleType = existing.RuleType,
                            Target = string.IsNullOrWhiteSpace(existing.Target) ? target : existing.Target,
                            Direction = combinedDir,
                            Action = existing.Action,
                            Enabled = existing.Enabled || enabled,
                            IsManagedByStudio = true
                        };
                    }
                    else
                    {
                        grouped[baseId] = new ManagedFirewallRule
                        {
                            Id = baseId,
                            Name = baseId,
                            RuleType = ruleType,
                            Target = target,
                            Direction = dirText,
                            Action = actionText,
                            Enabled = enabled,
                            IsManagedByStudio = true
                        };
                    }
                }
                else
                {
                    list.Add(new ManagedFirewallRule
                    {
                        Id = name,
                        Name = name,
                        RuleType = !string.IsNullOrWhiteSpace(app) ? "App" : (!string.IsNullOrWhiteSpace(remote) && remote != "*" ? "IP" : "System"),
                        Target = !string.IsNullOrWhiteSpace(app) ? app : remote,
                        Direction = dirText,
                        Action = actionText,
                        Enabled = enabled,
                        IsManagedByStudio = false
                    });
                }
            }

            list.InsertRange(0, grouped.Values.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase));
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Firewall", $"COM HNetCfg.FwPolicy2 query error: {ex.Message}");
        }

        return list;
    }

    public (bool Success, string Message) BlockApplication(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            return (false, LocalizationService.T("Uygulama dosyası bulunamadı.", "Executable file not found."));

        if (!PrivilegeHelper.IsRunningAsAdministrator())
            return (false, LocalizationService.T("Güvenlik Duvarı kuralları için Yönetici yetkisi gerekir.", "Administrator privileges are required for Firewall rules."));

        var baseName = BuildAppRuleBaseId(exePath);
        return CreateBlockPair(baseName, appPath: Path.GetFullPath(exePath), remoteIp: null);
    }

    public (bool Success, string Message) UnblockApplication(string exePath)
    {
        if (!PrivilegeHelper.IsRunningAsAdministrator())
            return (false, LocalizationService.T("Yönetici yetkisi gerekir.", "Administrator privileges required."));

        var baseName = BuildAppRuleBaseId(exePath);
        return DeleteRulePair(baseName);
    }

    public (bool Success, string Message) BlockRemoteIp(string ip)
    {
        if (!IPAddress.TryParse(ip?.Trim(), out var parsed) || IPAddress.IsLoopback(parsed))
            return (false, LocalizationService.T("Geçersiz veya yerel geri döngü IP adresi.", "Invalid or loopback IP address."));

        if (!PrivilegeHelper.IsRunningAsAdministrator())
            return (false, LocalizationService.T("Güvenlik Duvarı kuralları için Yönetici yetkisi gerekir.", "Administrator privileges are required for Firewall rules."));

        var baseName = BuildIpRuleBaseId(parsed.ToString());
        return CreateBlockPair(baseName, appPath: null, remoteIp: parsed.ToString());
    }

    public (bool Success, string Message) UnblockRemoteIp(string ip)
    {
        if (!IPAddress.TryParse(ip?.Trim(), out var parsed))
            return (false, LocalizationService.T("Geçersiz IP adresi.", "Invalid IP address."));
        return DeleteRulePair(BuildIpRuleBaseId(parsed.ToString()));
    }

    public (bool Success, string Message) ToggleRule(string ruleNameOrBaseId, bool enabled)
    {
        if (!PrivilegeHelper.IsRunningAsAdministrator())
            return (false, LocalizationService.T("Yönetici yetkisi gerekir.", "Administrator privileges required."));

        try
        {
            var policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
            if (policyType is null) return (false, "HNetCfg.FwPolicy2 unavailable.");
            dynamic? policy = Activator.CreateInstance(policyType);
            if (policy is null) return (false, "HNetCfg.FwPolicy2 unavailable.");

            int updated = 0;
            foreach (dynamic rule in policy.Rules)
            {
                string name;
                try { name = (string?)rule.Name ?? string.Empty; } catch { continue; }
                if (name.Equals(ruleNameOrBaseId, StringComparison.OrdinalIgnoreCase) ||
                    name.Equals($"{ruleNameOrBaseId}_OUT", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals($"{ruleNameOrBaseId}_IN", StringComparison.OrdinalIgnoreCase))
                {
                    rule.Enabled = enabled;
                    updated++;
                }
            }

            return updated > 0
                ? (true, LocalizationService.T("Kural durumu güncellendi.", "Rule status updated."))
                : (false, LocalizationService.T("Kural bulunamadı.", "Rule not found."));
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public (bool Success, string Message) DeleteRulePair(string baseId)
    {
        if (!PrivilegeHelper.IsRunningAsAdministrator())
            return (false, LocalizationService.T("Yönetici yetkisi gerekir.", "Administrator privileges required."));

        try
        {
            var policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
            if (policyType is not null)
            {
                dynamic? policy = Activator.CreateInstance(policyType);
                if (policy is not null)
                {
                    foreach (var suffix in new[] { "_OUT", "_IN", "" })
                    {
                        try { policy.Rules.Remove(baseId + suffix); } catch { /* ignore */ }
                    }
                    return (true, LocalizationService.T("Güvenlik Duvarı kuralı kaldırıldı.", "Firewall rule removed."));
                }
            }
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Firewall", $"COM delete fallback to netsh: {ex.Message}");
        }

        // Netsh fallback
        foreach (var suffix in new[] { "_OUT", "_IN" })
        {
            ProcessRunner.RunAsync("netsh.exe", $"advfirewall firewall delete rule name=\"{baseId}{suffix}\"", 8000)
                .GetAwaiter().GetResult();
        }
        return (true, LocalizationService.T("Güvenlik Duvarı kuralı kaldırıldı.", "Firewall rule removed."));
    }

    private (bool Success, string Message) CreateBlockPair(string baseName, string? appPath, string? remoteIp)
    {
        try
        {
            var policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
            var ruleType = Type.GetTypeFromProgID("HNetCfg.FWRule");
            if (policyType is not null && ruleType is not null)
            {
                dynamic? policy = Activator.CreateInstance(policyType);
                if (policy is not null)
                {
                    foreach (var (suffix, dir) in new[] { ("_OUT", 2), ("_IN", 1) })
                    {
                        var ruleName = baseName + suffix;
                        try { policy.Rules.Remove(ruleName); } catch { }
                        dynamic rule = Activator.CreateInstance(ruleType)!;
                        rule.Name = ruleName;
                        rule.Description = "Managed by WinCore Studio";
                        rule.Direction = dir;    // 1=IN, 2=OUT
                        rule.Action = 0;         // 0=BLOCK
                        rule.Profiles = 0x7FFFFFFF; // All profiles
                        rule.Enabled = true;
                        if (!string.IsNullOrWhiteSpace(appPath)) rule.ApplicationName = appPath;
                        if (!string.IsNullOrWhiteSpace(remoteIp)) rule.RemoteAddresses = remoteIp;
                        policy.Rules.Add(rule);
                    }
                    return (true, LocalizationService.T("Engelleme kuralı oluşturuldu.", "Block rule created."));
                }
            }
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Firewall", $"COM add fallback to netsh: {ex.Message}");
        }

        // Netsh fallback
        foreach (var (suffix, dir) in new[] { ("_OUT", "out"), ("_IN", "in") })
        {
            var targetArg = !string.IsNullOrWhiteSpace(appPath)
                ? $"program=\"{appPath}\""
                : $"remoteip={remoteIp}";
            var res = ProcessRunner.RunAsync(
                "netsh.exe",
                $"advfirewall firewall add rule name=\"{baseName}{suffix}\" dir={dir} action=block enable=yes profile=any {targetArg}",
                10_000).GetAwaiter().GetResult();
            if (!res.Success)
                return (false, string.IsNullOrWhiteSpace(res.StandardError) ? res.StandardOutput : res.StandardError);
        }
        return (true, LocalizationService.T("Engelleme kuralı oluşturuldu.", "Block rule created."));
    }

    public static string BuildAppRuleBaseId(string exePath)
    {
        var norm = Path.GetFullPath(exePath).ToLowerInvariant();
        var baseFile = Regex.Replace(Path.GetFileNameWithoutExtension(norm), "[^a-zA-Z0-9._-]", "_");
        if (baseFile.Length > 32) baseFile = baseFile[..32];
        var hash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(norm)))[..8].ToLowerInvariant();
        return $"{StudioPrefix}App_{baseFile}_{hash}";
    }

    public static string BuildIpRuleBaseId(string ip)
    {
        var safe = ip.Replace('.', '_').Replace(':', '_');
        return $"{StudioPrefix}IP_{safe}";
    }

    private static string StripDirectionSuffix(string name)
    {
        if (name.EndsWith("_OUT", StringComparison.OrdinalIgnoreCase)) return name[..^4];
        if (name.EndsWith("_IN", StringComparison.OrdinalIgnoreCase)) return name[..^3];
        return name;
    }
}
