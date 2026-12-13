using Albacore.ViVe.NativeEnums;
using WinCore.Features.Services;

using WinCore.Shared;
namespace WinCore.Features.Models;

public class FeatureItem
{
    public uint FeatureId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string DisplayName => string.IsNullOrWhiteSpace(Name)
        ? (LocalizationService.IsTurkish ? "(Sözlükte kayıtlı değil)" : "(Not in dictionary)")
        : Name;

    public string CategoryKey { get; set; } = "Other";
    public string Category => FeatureCategories.GetCategoryName(CategoryKey);
    public string SummaryTr { get; set; } = string.Empty;
    public string SummaryEn { get; set; } = string.Empty;
    public string LocalizedSummary => LocalizationService.IsTurkish ? SummaryTr : SummaryEn;
    public bool IsInternalMaintenance { get; set; }

    public bool IsConfigured { get; set; }
    public RTL_FEATURE_ENABLED_STATE EnabledState { get; set; } = RTL_FEATURE_ENABLED_STATE.Default;
    public RTL_FEATURE_CONFIGURATION_PRIORITY? Priority { get; set; }
    public uint Variant { get; set; }
    public RTL_FEATURE_VARIANT_PAYLOAD_KIND VariantPayloadKind { get; set; } = RTL_FEATURE_VARIANT_PAYLOAD_KIND.None;
    public uint VariantPayload { get; set; }
    public bool IsExperiment { get; set; }
    public bool HasSubscriptions { get; set; }

    public string StateKey => !IsConfigured ? "Unconfigured" : EnabledState.ToString();

    public string StateText => !IsConfigured
        ? (LocalizationService.IsTurkish ? "Yapılandırılmamış" : "Unconfigured")
        : EnabledState switch
        {
            RTL_FEATURE_ENABLED_STATE.Enabled => LocalizationService.IsTurkish ? "Etkin" : "Enabled",
            RTL_FEATURE_ENABLED_STATE.Disabled => LocalizationService.IsTurkish ? "Devre Dışı" : "Disabled",
            _ => LocalizationService.IsTurkish ? "Varsayılan" : "Default"
        };

    public string PriorityText => Priority switch
    {
        null => "—",
        RTL_FEATURE_CONFIGURATION_PRIORITY.ImageDefault => LocalizationService.IsTurkish ? "Sistem Varsayılanı (0)" : "ImageDefault (0)",
        RTL_FEATURE_CONFIGURATION_PRIORITY.EKB => "EKB (1)",
        RTL_FEATURE_CONFIGURATION_PRIORITY.Safeguard => LocalizationService.IsTurkish ? "Koruma (2)" : "Safeguard (2)",
        RTL_FEATURE_CONFIGURATION_PRIORITY.ImageDefaultEditionOverride => LocalizationService.IsTurkish ? "Sürüm Geçersiz Kılma (3)" : "EditionOverride (3)",
        RTL_FEATURE_CONFIGURATION_PRIORITY.Service => LocalizationService.IsTurkish ? "Servis (4)" : "Service (4)",
        RTL_FEATURE_CONFIGURATION_PRIORITY.Dynamic => LocalizationService.IsTurkish ? "Dinamik (6)" : "Dynamic (6)",
        RTL_FEATURE_CONFIGURATION_PRIORITY.User => LocalizationService.IsTurkish ? "Kullanıcı (8)" : "User (8)",
        RTL_FEATURE_CONFIGURATION_PRIORITY.Security => LocalizationService.IsTurkish ? "Güvenlik (9)" : "Security (9)",
        RTL_FEATURE_CONFIGURATION_PRIORITY.UserPolicy => LocalizationService.IsTurkish ? "Kullanıcı İlkesi (10)" : "UserPolicy (10)",
        RTL_FEATURE_CONFIGURATION_PRIORITY.Test => "Test (12)",
        RTL_FEATURE_CONFIGURATION_PRIORITY.ImageOverride => LocalizationService.IsTurkish ? "Görüntü Geçersiz Kılma (15)" : "ImageOverride (15)",
        _ => Priority.Value.ToString()
    };

    public string VariantText => !IsConfigured ? "—" : Variant.ToString();
    public string ExperimentText => !IsConfigured ? "—" : (IsExperiment
        ? (LocalizationService.IsTurkish ? "Evet" : "Yes")
        : (LocalizationService.IsTurkish ? "Hayır" : "No"));
}

public class SubscriptionItem
{
    public uint FeatureId { get; set; }
    public string FeatureName { get; set; } = string.Empty;
    public string DisplayName => string.IsNullOrWhiteSpace(FeatureName)
        ? (LocalizationService.IsTurkish ? "(Sözlükte kayıtlı değil)" : "(Not in dictionary)")
        : FeatureName;
    public ushort ReportingKind { get; set; }
    public ushort ReportingOptions { get; set; }
    public ulong ReportingTarget { get; set; }
    public string ReportingTargetHex => ReportingTarget.ToString("x16");
}

public class CommandResult
{
    public string CommandLine { get; set; } = string.Empty;
    public int ExitCode { get; set; }
    public string StandardOutput { get; set; } = string.Empty;
    public string StandardError { get; set; } = string.Empty;
    public bool Success => ExitCode == 0;
}
