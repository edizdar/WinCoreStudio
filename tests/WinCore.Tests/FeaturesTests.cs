using Albacore.ViVe.NativeEnums;
using WinCore.Features.Models;
using WinCore.Features.Services;
using Xunit;

namespace WinCore.Tests;

public sealed class FeaturesTests
{
    [Fact]
    public void ViVeService_Loads17000DictionaryEntries()
    {
        var svc = new ViVeService();
        int count = svc.LoadFeatureDictionary();
        Assert.Equal(17000, count);
        var (ids, unknown) = svc.ResolveFeatureTargets("47205210, ProximityPairing, NonExistentFeatureXYZ");
        Assert.Equal(2, ids.Count);
        Assert.Single(unknown);
    }

    [Fact]
    public void FeatureItem_PriorityTestDisplaysActualValue12()
    {
        // Regression test for WinFeatureLab Bug #1 (previously showed Test (14))
        var item = new FeatureItem
        {
            FeatureId = 12345,
            IsConfigured = true,
            Priority = RTL_FEATURE_CONFIGURATION_PRIORITY.Test
        };
        Assert.Equal("Test (12)", item.PriorityText);
    }

    [Fact]
    public void ComputeCuratedStatusKey_DetectsPartialMultiIdAccurately()
    {
        // Regression test for WinFeatureLab Bug #3
        var map = new Dictionary<uint, RTL_FEATURE_ENABLED_STATE>
        {
            [48822452] = RTL_FEATURE_ENABLED_STATE.Enabled
            // 48433719 intentionally missing (unconfigured)
        };
        var status = ViVeService.ComputeCuratedStatusKey([48822452, 48433719], map);
        Assert.Equal("Partial", status);

        map[48433719] = RTL_FEATURE_ENABLED_STATE.Enabled;
        Assert.Equal("Enabled", ViVeService.ComputeCuratedStatusKey([48822452, 48433719], map));

        Assert.Equal("Default", ViVeService.ComputeCuratedStatusKey([999999], map));
    }

    [Fact]
    public void FilterBackupEntriesForStore_DoesNotDuplicateSingleStoreImport()
    {
        // Regression test for WinFeatureLab Bug #5
        var entries = new List<BackupFeatureEntry>
        {
            new() { FeatureId = 100, Store = "Runtime", Priority = RTL_FEATURE_CONFIGURATION_PRIORITY.User },
            new() { FeatureId = 100, Store = "Boot", Priority = RTL_FEATURE_CONFIGURATION_PRIORITY.User }
        };
        var filtered = ViVeService.FilterBackupEntriesForStore(entries, RTL_FEATURE_CONFIGURATION_TYPE.Runtime, "runtime");
        Assert.Single(filtered);
        Assert.Equal("Runtime", filtered[0].Store);
    }

    [Fact]
    public void CuratedFeatures_Contains22ValidEntries()
    {
        var list = CuratedFeature.GetPopularWindows11Features();
        Assert.Equal(22, list.Count);
        Assert.All(list, f =>
        {
            Assert.NotEmpty(f.FeatureIds);
            Assert.False(string.IsNullOrWhiteSpace(f.TitleTr));
            Assert.False(string.IsNullOrWhiteSpace(f.TitleEn));
        });
    }

    [Fact]
    public void FeatureTranslator_FlagsMaintenanceAndCategorizes()
    {
        var (cat, _, _, isMaint) = FeatureTranslator.Analyze("Servicing_TaskbarFix_12345678");
        Assert.True(isMaint);
        Assert.Equal("Taskbar", cat);
    }
}
