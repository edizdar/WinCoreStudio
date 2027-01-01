using System.Globalization;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Albacore.ViVe;
using Albacore.ViVe.NativeEnums;
using Albacore.ViVe.NativeStructs;
using WinCore.Features.Models;

using WinCore.Shared;
namespace WinCore.Features.Services;

public class BackupFeatureEntry
{
    public uint FeatureId { get; set; }
    public string Store { get; set; } = "Runtime";
    public RTL_FEATURE_ENABLED_STATE EnabledState { get; set; }
    public RTL_FEATURE_CONFIGURATION_PRIORITY Priority { get; set; }
    public uint Variant { get; set; }
    public RTL_FEATURE_VARIANT_PAYLOAD_KIND VariantPayloadKind { get; set; }
    public uint VariantPayload { get; set; }
    public bool IsExperiment { get; set; }
}

public class ViVeService
{
    private static readonly RTL_FEATURE_CONFIGURATION_PRIORITY[] MutablePriorities =
    {
        RTL_FEATURE_CONFIGURATION_PRIORITY.Safeguard,
        RTL_FEATURE_CONFIGURATION_PRIORITY.Service,
        RTL_FEATURE_CONFIGURATION_PRIORITY.Dynamic,
        RTL_FEATURE_CONFIGURATION_PRIORITY.User,
        RTL_FEATURE_CONFIGURATION_PRIORITY.UserPolicy,
        RTL_FEATURE_CONFIGURATION_PRIORITY.Test
    };

    public string DictionaryPath
    {
        get
        {
            if (File.Exists(AppPaths.FeatureDictionaryPath)) return AppPaths.FeatureDictionaryPath;
            var localData = Path.Combine(AppContext.BaseDirectory, "Data", "FeatureDictionary.pfs");
            if (File.Exists(localData)) return localData;
            return Path.Combine(AppContext.BaseDirectory, "FeatureDictionary.pfs");
        }
    }

    public Dictionary<uint, string> DictionaryById { get; private set; } = new();
    public Dictionary<string, uint> DictionaryByName { get; private set; } = new(StringComparer.OrdinalIgnoreCase);
    public int DictionaryCount => DictionaryById.Count;

    public static bool IsRunningAsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public int LoadFeatureDictionary()
    {
        var byId = new Dictionary<uint, string>(20000);
        var byName = new Dictionary<string, uint>(20000, StringComparer.OrdinalIgnoreCase);

        if (File.Exists(DictionaryPath))
        {
            foreach (var line in File.ReadLines(DictionaryPath))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var idx = line.LastIndexOf(',');
                if (idx <= 0 || idx >= line.Length - 1) continue;

                var name = line[..idx].Trim();
                var idPart = line[(idx + 1)..].Trim();
                if (uint.TryParse(idPart, out var id))
                {
                    if (!byId.ContainsKey(id)) byId[id] = name;
                    if (!byName.ContainsKey(name)) byName[name] = id;
                }
            }
        }

        DictionaryById = byId;
        DictionaryByName = byName;
        return byId.Count;
    }

    public (List<uint> Ids, List<string> UnknownNames) ResolveFeatureTargets(string rawInput)
    {
        var ids = new List<uint>();
        var unknown = new List<string>();

        var tokens = rawInput
            .Split(new[] { ',', ';', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim())
            .Where(t => !string.IsNullOrEmpty(t))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var token in tokens)
        {
            if (uint.TryParse(token, out var id))
                ids.Add(id);
            else if (DictionaryByName.TryGetValue(token, out var mappedId))
                ids.Add(mappedId);
            else
                unknown.Add(token);
        }

        return (ids.Distinct().ToList(), unknown);
    }

    public List<FeatureItem> QueryConfiguredFeatures(RTL_FEATURE_CONFIGURATION_TYPE storeType)
    {
        var list = new List<FeatureItem>();
        var configs = FeatureManager.QueryAllFeatureConfigurations(storeType);
        if (configs == null) return list;

        foreach (var cfg in configs)
        {
            DictionaryById.TryGetValue(cfg.FeatureId, out var name);
            var (catKey, sumTr, sumEn, isMaint) = FeatureTranslator.Analyze(name ?? string.Empty);
            list.Add(new FeatureItem
            {
                FeatureId = cfg.FeatureId,
                Name = name ?? string.Empty,
                CategoryKey = catKey,
                SummaryTr = sumTr,
                SummaryEn = sumEn,
                IsInternalMaintenance = isMaint,
                IsConfigured = true,
                EnabledState = cfg.EnabledState,
                Priority = cfg.Priority,
                Variant = cfg.Variant,
                VariantPayloadKind = cfg.VariantPayloadKind,
                VariantPayload = cfg.VariantPayload,
                IsExperiment = cfg.IsWexpConfiguration,
                HasSubscriptions = cfg.HasSubscriptions
            });
        }

        return list;
    }

    public List<FeatureItem> GetAllDictionaryFeaturesWithState(RTL_FEATURE_CONFIGURATION_TYPE storeType)
    {
        var configured = QueryConfiguredFeatures(storeType);
        var byId = new Dictionary<uint, FeatureItem>(configured.Count);

        foreach (var item in configured)
        {
            if (!byId.TryGetValue(item.FeatureId, out var existing) ||
                (item.Priority ?? 0) > (existing.Priority ?? 0))
            {
                byId[item.FeatureId] = item;
            }
        }

        var result = new List<FeatureItem>(DictionaryById.Count + 100);
        foreach (var kvp in DictionaryById)
        {
            if (byId.TryGetValue(kvp.Key, out var cfg))
            {
                result.Add(cfg);
            }
            else
            {
                var (catKey, sumTr, sumEn, isMaint) = FeatureTranslator.Analyze(kvp.Value);
                result.Add(new FeatureItem
                {
                    FeatureId = kvp.Key,
                    Name = kvp.Value,
                    CategoryKey = catKey,
                    SummaryTr = sumTr,
                    SummaryEn = sumEn,
                    IsInternalMaintenance = isMaint,
                    IsConfigured = false
                });
            }
        }

        foreach (var kvp in byId)
        {
            if (!DictionaryById.ContainsKey(kvp.Key))
            {
                result.Add(kvp.Value);
            }
        }

        return result;
    }

    public static string ComputeCuratedStatusKey(
        uint[] featureIds,
        IReadOnlyDictionary<uint, RTL_FEATURE_ENABLED_STATE> runtimeStates)
    {
        if (featureIds == null || featureIds.Length == 0)
            return "Default";

        var configuredCount = 0;
        var enabledCount = 0;
        var disabledCount = 0;

        foreach (var id in featureIds)
        {
            if (runtimeStates.TryGetValue(id, out var state))
            {
                configuredCount++;
                if (state == RTL_FEATURE_ENABLED_STATE.Enabled) enabledCount++;
                else if (state == RTL_FEATURE_ENABLED_STATE.Disabled) disabledCount++;
            }
        }

        if (configuredCount == 0) return "Default";
        if (enabledCount == featureIds.Length) return "Enabled";
        if (disabledCount == featureIds.Length) return "Disabled";
        return "Partial";
    }

    public CommandResult QueryFeaturesText(IEnumerable<uint> featureIds, RTL_FEATURE_CONFIGURATION_TYPE storeType)
    {
        var sb = new StringBuilder();
        foreach (var id in featureIds)
        {
            var cfg = FeatureManager.QueryFeatureConfiguration(id, storeType);
            DictionaryById.TryGetValue(id, out var name);
            var label = string.IsNullOrEmpty(name) ? $"[{id}]" : $"[{id}] ({name})";

            if (cfg == null)
            {
                sb.AppendLine(LocalizationService.T(
                    $"{label}: {storeType} deposunda yapılandırma bulunamadı.",
                    $"{label}: No configuration found in {storeType} store."));
            }
            else
            {
                var c = cfg.Value;
                sb.AppendLine($"{label} -> State: {c.EnabledState} | Priority: {c.Priority} | Variant: {c.Variant} | Experiment: {c.IsWexpConfiguration}");
            }
        }

        return new CommandResult
        {
            CommandLine = $"Query({storeType})",
            ExitCode = 0,
            StandardOutput = sb.ToString().Trim()
        };
    }

    public CommandResult SetFeatureStates(
        IEnumerable<uint> featureIds,
        RTL_FEATURE_ENABLED_STATE targetState,
        string storeMode = "both",
        RTL_FEATURE_CONFIGURATION_PRIORITY priority = RTL_FEATURE_CONFIGURATION_PRIORITY.User,
        uint variant = 0,
        RTL_FEATURE_VARIANT_PAYLOAD_KIND payloadKind = RTL_FEATURE_VARIANT_PAYLOAD_KIND.None,
        uint payload = 0,
        bool isExperiment = false)
    {
        var ids = featureIds.Distinct().ToList();
        if (ids.Count == 0)
            return new CommandResult { ExitCode = -1, StandardError = LocalizationService.T("Özellik ID belirtilmedi.", "No feature IDs specified.") };

        var op = RTL_FEATURE_CONFIGURATION_OPERATION.FeatureState;
        if (variant > 0 || payloadKind != RTL_FEATURE_VARIANT_PAYLOAD_KIND.None || payload > 0)
            op |= RTL_FEATURE_CONFIGURATION_OPERATION.VariantState;

        var updates = ids.Select(id => new RTL_FEATURE_CONFIGURATION_UPDATE
        {
            FeatureId = id,
            Priority = priority,
            EnabledState = targetState,
            EnabledStateOptions = isExperiment ? RTL_FEATURE_ENABLED_STATE_OPTIONS.WexpConfig : RTL_FEATURE_ENABLED_STATE_OPTIONS.None,
            Variant = variant,
            VariantPayloadKind = payloadKind,
            VariantPayload = payload,
            Operation = op
        }).ToArray();

        return ApplyUpdatesToStores(updates, storeMode, $"{targetState} [{string.Join(", ", ids)}]");
    }

    public CommandResult ResetFeatures(
        IEnumerable<uint> featureIds,
        string storeMode = "both",
        RTL_FEATURE_CONFIGURATION_PRIORITY? specificPriority = null)
    {
        var ids = featureIds.Distinct().ToList();
        if (ids.Count == 0)
            return new CommandResult { ExitCode = -1, StandardError = LocalizationService.T("Özellik ID belirtilmedi.", "No feature IDs specified.") };

        var priorities = specificPriority.HasValue
            ? new[] { specificPriority.Value }
            : MutablePriorities;

        var updates = new List<RTL_FEATURE_CONFIGURATION_UPDATE>();
        foreach (var id in ids)
        {
            foreach (var p in priorities)
            {
                updates.Add(new RTL_FEATURE_CONFIGURATION_UPDATE
                {
                    FeatureId = id,
                    Priority = p,
                    Operation = RTL_FEATURE_CONFIGURATION_OPERATION.ResetState
                });
            }
        }

        return ApplyUpdatesToStores(updates.ToArray(), storeMode, $"Reset [{string.Join(", ", ids)}]");
    }

    public CommandResult FullReset(string storeMode = "both", RTL_FEATURE_CONFIGURATION_PRIORITY? specificPriority = null)
    {
        var sb = new StringBuilder();
        int lastStatus = 0;

        foreach (var store in ResolveStores(storeMode))
        {
            var configs = FeatureManager.QueryAllFeatureConfigurations(store);
            if (configs == null || configs.Length == 0) continue;

            var updates = configs
                .Where(c => MutablePriorities.Contains(c.Priority))
                .Where(c => !specificPriority.HasValue || c.Priority == specificPriority.Value)
                .Select(c => new RTL_FEATURE_CONFIGURATION_UPDATE
                {
                    FeatureId = c.FeatureId,
                    Priority = c.Priority,
                    Operation = RTL_FEATURE_CONFIGURATION_OPERATION.ResetState
                })
                .ToArray();

            if (updates.Length == 0)
            {
                sb.AppendLine(LocalizationService.T(
                    $"{store}: Sıfırlanacak özel yapılandırma yok.",
                    $"{store}: No custom overrides to reset."));
                continue;
            }

            int status = FeatureManager.SetFeatureConfigurations(updates, store);
            if (status != 0) lastStatus = status;
            else if (store == RTL_FEATURE_CONFIGURATION_TYPE.Boot) TryMarkBootPending();

            sb.AppendLine(status == 0
                ? LocalizationService.T($"{store}: {updates.Length} özel yapılandırma sıfırlandı.", $"{store}: Reset {updates.Length} custom overrides.")
                : $"{store}: NTSTATUS 0x{status:X8}");
        }

        return new CommandResult
        {
            CommandLine = $"FullReset(store={storeMode})",
            ExitCode = lastStatus,
            StandardOutput = sb.ToString().Trim(),
            StandardError = lastStatus != 0 ? $"NTSTATUS 0x{lastStatus:X8}" : ""
        };
    }

    public CommandResult FixLkgStore()
    {
        bool ok = FeatureManager.FixLKGStore();
        return new CommandResult
        {
            CommandLine = "FixLKGStore()",
            ExitCode = ok ? 0 : 1,
            StandardOutput = ok
                ? LocalizationService.T("LKG geri alma deposu başarıyla onarıldı.", "LKG rollback store repaired successfully.")
                : "",
            StandardError = ok ? "" : LocalizationService.T("LKG onarımı başarısız oldu (yönetici yetkisi gerekir).", "LKG repair failed (administrator privileges required).")
        };
    }

    public CommandResult FixServicePriorityOverrides()
    {
        int lastStatus = 0;
        var sb = new StringBuilder();

        foreach (var store in ResolveStores("both"))
        {
            var configs = FeatureManager.QueryAllFeatureConfigurations(store);
            if (configs == null) continue;

            var serviceOverrides = configs
                .Where(c => c.Priority == RTL_FEATURE_CONFIGURATION_PRIORITY.Service && !c.IsWexpConfiguration)
                .ToList();

            if (serviceOverrides.Count == 0)
            {
                sb.AppendLine(LocalizationService.T(
                    $"{store}: Taşınacak Servis öncelikli geçersiz kılma bulunamadı.",
                    $"{store}: No Service-priority overrides found."));
                continue;
            }

            var updates = new List<RTL_FEATURE_CONFIGURATION_UPDATE>();
            foreach (var c in serviceOverrides)
            {
                var op = RTL_FEATURE_CONFIGURATION_OPERATION.FeatureState;
                if (c.Variant > 0 || c.VariantPayloadKind != RTL_FEATURE_VARIANT_PAYLOAD_KIND.None || c.VariantPayload > 0)
                    op |= RTL_FEATURE_CONFIGURATION_OPERATION.VariantState;

                updates.Add(new RTL_FEATURE_CONFIGURATION_UPDATE
                {
                    FeatureId = c.FeatureId,
                    Priority = RTL_FEATURE_CONFIGURATION_PRIORITY.Service,
                    Operation = RTL_FEATURE_CONFIGURATION_OPERATION.ResetState
                });
                updates.Add(new RTL_FEATURE_CONFIGURATION_UPDATE
                {
                    FeatureId = c.FeatureId,
                    Priority = RTL_FEATURE_CONFIGURATION_PRIORITY.User,
                    EnabledState = c.EnabledState,
                    Variant = c.Variant,
                    VariantPayloadKind = c.VariantPayloadKind,
                    VariantPayload = c.VariantPayload,
                    Operation = op
                });
            }

            int status = FeatureManager.SetFeatureConfigurations(updates.ToArray(), store);
            if (status != 0) lastStatus = status;
            else if (store == RTL_FEATURE_CONFIGURATION_TYPE.Boot) TryMarkBootPending();

            sb.AppendLine(status == 0
                ? LocalizationService.T($"{store}: {serviceOverrides.Count} kayıt Kullanıcı önceliğine taşındı.", $"{store}: Moved {serviceOverrides.Count} entries to User priority.")
                : $"{store}: NTSTATUS 0x{status:X8}");
        }

        return new CommandResult
        {
            CommandLine = "FixPriority()",
            ExitCode = lastStatus,
            StandardOutput = sb.ToString().Trim(),
            StandardError = lastStatus != 0 ? $"NTSTATUS 0x{lastStatus:X8}" : ""
        };
    }

    public CommandResult ExportBackup(string filePath, string storeMode = "both")
    {
        try
        {
            var entries = new List<BackupFeatureEntry>();
            foreach (var store in ResolveStores(storeMode))
            {
                var configs = FeatureManager.QueryAllFeatureConfigurations(store);
                if (configs == null) continue;

                foreach (var c in configs.Where(x => MutablePriorities.Contains(x.Priority)))
                {
                    entries.Add(new BackupFeatureEntry
                    {
                        FeatureId = c.FeatureId,
                        Store = store.ToString(),
                        EnabledState = c.EnabledState,
                        Priority = c.Priority,
                        Variant = c.Variant,
                        VariantPayloadKind = c.VariantPayloadKind,
                        VariantPayload = c.VariantPayload,
                        IsExperiment = c.IsWexpConfiguration
                    });
                }
            }

            var json = JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(filePath, json, Encoding.UTF8);

            return new CommandResult
            {
                CommandLine = $"ExportBackup({Path.GetFileName(filePath)})",
                ExitCode = 0,
                StandardOutput = LocalizationService.T(
                    $"{entries.Count} özellik yapılandırması dışa aktarıldı: {filePath}",
                    $"Exported {entries.Count} feature configurations to: {filePath}")
            };
        }
        catch (Exception ex)
        {
            return new CommandResult { ExitCode = -1, StandardError = ex.Message };
        }
    }

    public CommandResult ImportBackup(string filePath, string storeMode = "both", bool replaceExisting = false)
    {
        try
        {
            var json = File.ReadAllText(filePath, Encoding.UTF8);
            var entries = JsonSerializer.Deserialize<List<BackupFeatureEntry>>(json) ?? new();

            if (entries.Count == 0)
            {
                return new CommandResult
                {
                    CommandLine = $"ImportBackup({Path.GetFileName(filePath)})",
                    ExitCode = 0,
                    StandardOutput = LocalizationService.T(
                        "Yedek dosyasında geri yüklenecek özellik yapılandırması bulunamadı.",
                        "No feature configurations found in the backup file.")
                };
            }

            var targetStores = ResolveStores(storeMode).ToHashSet();
            var prepared = new List<(RTL_FEATURE_CONFIGURATION_TYPE Store, RTL_FEATURE_CONFIGURATION_UPDATE[] Updates)>();
            foreach (var store in targetStores)
            {
                var filtered = FilterBackupEntriesForStore(entries, store, storeMode);
                var updates = filtered
                    .Where(e => MutablePriorities.Contains(e.Priority))
                    .Select(e =>
                    {
                        var op = RTL_FEATURE_CONFIGURATION_OPERATION.FeatureState;
                        if (e.Variant > 0 || e.VariantPayloadKind != RTL_FEATURE_VARIANT_PAYLOAD_KIND.None || e.VariantPayload > 0)
                            op |= RTL_FEATURE_CONFIGURATION_OPERATION.VariantState;

                        return new RTL_FEATURE_CONFIGURATION_UPDATE
                        {
                            FeatureId = e.FeatureId,
                            Priority = e.Priority,
                            EnabledState = e.EnabledState,
                            EnabledStateOptions = e.IsExperiment ? RTL_FEATURE_ENABLED_STATE_OPTIONS.WexpConfig : RTL_FEATURE_ENABLED_STATE_OPTIONS.None,
                            Variant = e.Variant,
                            VariantPayloadKind = e.VariantPayloadKind,
                            VariantPayload = e.VariantPayload,
                            Operation = op
                        };
                    })
                    .ToArray();

                if (updates.Length > 0)
                    prepared.Add((store, updates));
            }

            if (prepared.Count == 0)
            {
                return new CommandResult
                {
                    CommandLine = $"ImportBackup({Path.GetFileName(filePath)})",
                    ExitCode = -1,
                    StandardError = LocalizationService.T(
                        "Yedek dosyasında hedef depolar için uygulanabilir geçerli özellik kaydı bulunamadı.",
                        "No applicable feature entries for the target stores were found in the backup file.")
                };
            }

            if (replaceExisting)
            {
                var resetRes = FullReset(storeMode);
                if (!resetRes.Success) return resetRes;
            }

            int lastStatus = 0;
            var sb = new StringBuilder();

            foreach (var (store, updates) in prepared)
            {
                int status = FeatureManager.SetFeatureConfigurations(updates, store);
                if (status != 0) lastStatus = status;
                else if (store == RTL_FEATURE_CONFIGURATION_TYPE.Boot) TryMarkBootPending();

                sb.AppendLine(status == 0
                    ? LocalizationService.T($"{store}: {updates.Length} yapılandırma geri yüklendi.", $"{store}: Restored {updates.Length} configurations.")
                    : $"{store}: NTSTATUS 0x{status:X8}");
            }

            return new CommandResult
            {
                CommandLine = $"ImportBackup({Path.GetFileName(filePath)})",
                ExitCode = lastStatus,
                StandardOutput = sb.ToString().Trim(),
                StandardError = lastStatus != 0 ? $"NTSTATUS 0x{lastStatus:X8}" : ""
            };
        }
        catch (Exception ex)
        {
            return new CommandResult { ExitCode = -1, StandardError = ex.Message };
        }
    }

    public CommandResult AddSubscription(IEnumerable<uint> featureIds, ushort kind, ushort options, string targetHex)
    {
        if (!ulong.TryParse(targetHex.Replace("0x", "", StringComparison.OrdinalIgnoreCase), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var target))
            return new CommandResult { ExitCode = -1, StandardError = LocalizationService.T("Geçersiz Hex WNF State ID.", "Invalid Hex WNF State ID.") };

        var subs = featureIds.Select(id => new RTL_FEATURE_USAGE_SUBSCRIPTION_DETAILS
        {
            FeatureId = id,
            ReportingKind = kind,
            ReportingOptions = options,
            ReportingTarget = target
        }).ToArray();

        int s1 = FeatureManager.AddFeatureUsageSubscriptions(subs);
        int s2 = FeatureManager.AddFeatureUsageSubscriptionsToRegistry(subs);
        int code = s1 != 0 ? s1 : s2;

        return new CommandResult
        {
            CommandLine = "AddSubscription()",
            ExitCode = code,
            StandardOutput = code == 0 ? LocalizationService.T("Abonelik eklendi.", "Subscription added.") : "",
            StandardError = code != 0 ? $"NTSTATUS 0x{code:X8}" : ""
        };
    }

    public CommandResult RemoveSubscription(IEnumerable<uint> featureIds, ushort kind, string targetHex)
    {
        if (!ulong.TryParse(targetHex.Replace("0x", "", StringComparison.OrdinalIgnoreCase), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var target))
            return new CommandResult { ExitCode = -1, StandardError = LocalizationService.T("Geçersiz Hex WNF State ID.", "Invalid Hex WNF State ID.") };

        var subs = featureIds.Select(id => new RTL_FEATURE_USAGE_SUBSCRIPTION_DETAILS
        {
            FeatureId = id,
            ReportingKind = kind,
            ReportingTarget = target
        }).ToArray();

        int s1 = FeatureManager.RemoveFeatureUsageSubscriptions(subs);
        int s2 = FeatureManager.RemoveFeatureUsageSubscriptionsFromRegistry(subs);
        int code = s1 != 0 ? s1 : s2;

        return new CommandResult
        {
            CommandLine = "RemoveSubscription()",
            ExitCode = code,
            StandardOutput = code == 0 ? LocalizationService.T("Abonelik silindi.", "Subscription removed.") : "",
            StandardError = code != 0 ? $"NTSTATUS 0x{code:X8}" : ""
        };
    }

    public CommandResult NotifyUsage(IEnumerable<uint> featureIds, ushort kind, ushort options)
    {
        int lastCode = 0;
        foreach (var id in featureIds)
        {
            var report = new RTL_FEATURE_USAGE_REPORT
            {
                FeatureId = id,
                ReportingKind = kind,
                ReportingOptions = options
            };
            int code = FeatureManager.NotifyFeatureUsage(ref report);
            if (code != 0) lastCode = code;
        }

        return new CommandResult
        {
            CommandLine = "NotifyUsage()",
            ExitCode = lastCode,
            StandardOutput = lastCode == 0 ? LocalizationService.T("Kullanım bildirimi gönderildi.", "Usage notification fired.") : "",
            StandardError = lastCode != 0 ? $"NTSTATUS 0x{lastCode:X8}" : ""
        };
    }

    public ulong GetChangestamp()
    {
        try { return FeatureManager.QueryFeatureConfigurationChangeStamp(); }
        catch { return 0; }
    }

    public (BSD_FEATURE_CONFIGURATION_STATE State, string Label, string Description) GetLkgStatus()
    {
        try
        {
            int status = FeatureManager.GetBootFeatureConfigurationState(out BSD_FEATURE_CONFIGURATION_STATE state);
            if (status != 0)
            {
                return (BSD_FEATURE_CONFIGURATION_STATE.Uninitialized,
                    LocalizationService.T("Okunamadı", "Unavailable"),
                    LocalizationService.T($"Durum kodu: 0x{status:X8}", $"Status code: 0x{status:X8}"));
            }

            return state switch
            {
                BSD_FEATURE_CONFIGURATION_STATE.Committed => (state,
                    LocalizationService.T("Onaylandı (Committed)", "Committed"),
                    LocalizationService.T(
                        "Önyüklemeden bu yana değişiklik yapılmadı; LKG yedeği mevcut yapılandırmayla eşleşiyor.",
                        "No feature changes since boot; LKG snapshot matches current configuration.")),
                BSD_FEATURE_CONFIGURATION_STATE.BootPending => (state,
                    LocalizationService.T("Yeniden Başlatma Bekliyor", "Boot Pending"),
                    LocalizationService.T(
                        "Özellik yapılandırmaları değişti. Değişikliklerin onaylanması için yeniden başlatma gerekiyor.",
                        "Feature configurations changed; a reboot is required to confirm.")),
                BSD_FEATURE_CONFIGURATION_STATE.LKGPending => (state,
                    LocalizationService.T("LKG Bekliyor", "LKG Pending"),
                    LocalizationService.T(
                        "Sistem değişiklik sonrası başarıyla açıldı; mevcut durum kısa süre içinde yeni LKG olacak.",
                        "System booted successfully after changes; current state will become LKG shortly.")),
                BSD_FEATURE_CONFIGURATION_STATE.RollbackPending => (state,
                    LocalizationService.T("Geri Alma Bekliyor", "Rollback Pending"),
                    LocalizationService.T(
                        "Son değişikliklerde sorun tespit edildi; sistem kısa süre içinde LKG durumuna dönecek.",
                        "Recent changes caused issues; system will revert to LKG snapshot shortly.")),
                _ => (state,
                    LocalizationService.T("Başlatılmamış", "Uninitialized"),
                    LocalizationService.T("LKG durumu henüz başlatılmamış.", "LKG state is not initialized."))
            };
        }
        catch (Exception ex)
        {
            return (BSD_FEATURE_CONFIGURATION_STATE.Uninitialized,
                LocalizationService.T("Hata", "Error"), ex.Message);
        }
    }

    public List<SubscriptionItem> QuerySubscriptions()
    {
        var result = new List<SubscriptionItem>();
        try
        {
            var subs = FeatureManager.QueryFeatureUsageSubscriptions();
            if (subs == null) return result;

            foreach (var s in subs)
            {
                DictionaryById.TryGetValue(s.FeatureId, out var name);
                result.Add(new SubscriptionItem
                {
                    FeatureId = s.FeatureId,
                    FeatureName = name ?? string.Empty,
                    ReportingKind = s.ReportingKind,
                    ReportingOptions = s.ReportingOptions,
                    ReportingTarget = s.ReportingTarget
                });
            }
        }
        catch { }

        return result;
    }

    public static IReadOnlyList<BackupFeatureEntry> FilterBackupEntriesForStore(
        IReadOnlyList<BackupFeatureEntry> entries,
        RTL_FEATURE_CONFIGURATION_TYPE targetStore,
        string storeMode)
    {
        if (string.Equals(storeMode, "both", StringComparison.OrdinalIgnoreCase))
        {
            return entries
                .Where(e => string.Equals(e.Store, targetStore.ToString(), StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        // Single-store import: prefer entries tagged for targetStore; avoid duplicating same FeatureId+Priority
        var matching = entries
            .Where(e => string.Equals(e.Store, targetStore.ToString(), StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (matching.Count > 0)
            return matching;

        return entries
            .GroupBy(e => (e.FeatureId, e.Priority))
            .Select(g => g.First())
            .ToList();
    }

    private static IEnumerable<RTL_FEATURE_CONFIGURATION_TYPE> ResolveStores(string storeMode) => storeMode.ToLowerInvariant() switch
    {
        "runtime" => new[] { RTL_FEATURE_CONFIGURATION_TYPE.Runtime },
        "boot" => new[] { RTL_FEATURE_CONFIGURATION_TYPE.Boot },
        _ => new[] { RTL_FEATURE_CONFIGURATION_TYPE.Runtime, RTL_FEATURE_CONFIGURATION_TYPE.Boot }
    };

    private static CommandResult ApplyUpdatesToStores(RTL_FEATURE_CONFIGURATION_UPDATE[] updates, string storeMode, string label)
    {
        var sb = new StringBuilder();
        int lastStatus = 0;

        foreach (var store in ResolveStores(storeMode))
        {
            int status = FeatureManager.SetFeatureConfigurations(updates, store);
            if (status != 0) lastStatus = status;
            else if (store == RTL_FEATURE_CONFIGURATION_TYPE.Boot) TryMarkBootPending();

            sb.AppendLine(status == 0
                ? LocalizationService.T($"{store} deposu güncellendi ({updates.Length} işlem).", $"{store} store updated ({updates.Length} operations).")
                : $"{store}: NTSTATUS 0x{status:X8}");
        }

        return new CommandResult
        {
            CommandLine = $"{label} (store={storeMode})",
            ExitCode = lastStatus,
            StandardOutput = sb.ToString().Trim(),
            StandardError = lastStatus != 0 ? $"NTSTATUS 0x{lastStatus:X8}" : ""
        };
    }

    private static void TryMarkBootPending()
    {
        try { FeatureManager.SetBootFeatureConfigurationState(BSD_FEATURE_CONFIGURATION_STATE.BootPending); }
        catch { }
    }
}
