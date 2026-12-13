using WinCore.Shared;
using Xunit;

namespace WinCore.Tests;

public sealed class SharedTests
{
    [Fact]
    public void AppPaths_ResolvesDataDirectoryAndAssets()
    {
        Assert.True(Directory.Exists(AppPaths.DataDir));
        Assert.True(Directory.Exists(AppPaths.RulesDir));
        Assert.True(Directory.Exists(AppPaths.WinUtilDataDir));
        Assert.True(File.Exists(AppPaths.FeatureDictionaryPath));
        Assert.True(File.Exists(AppPaths.AutounattendPath));
    }

    [Fact]
    public void LocalizationService_SwitchesLanguageAndRaisesEvent()
    {
        var orig = LocalizationService.ConfiguredLanguage;
        bool fired = false;
        void Handler() => fired = true;
        LocalizationService.LanguageChanged += Handler;
        try
        {
            LocalizationService.SetLanguage("TR");
            Assert.True(LocalizationService.IsTurkish);
            Assert.Equal("Merhaba", LocalizationService.T("Merhaba", "Hello"));

            LocalizationService.SetLanguage("EN");
            Assert.False(LocalizationService.IsTurkish);
            Assert.Equal("Hello", LocalizationService.T("Merhaba", "Hello"));
            Assert.True(fired);
        }
        finally
        {
            LocalizationService.LanguageChanged -= Handler;
            LocalizationService.SetLanguage(orig);
        }
    }

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(1024, "1 KB")]
    [InlineData(1048576, "1 MB")]
    public void ByteFormatter_FormatsSizesCorrectly(long bytes, string expected)
    {
        Assert.Equal(expected, ByteFormatter.FormatBytes(bytes));
    }

    [Fact]
    public void StudioSettings_RoundTripsJson()
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"wincore_settings_{Guid.NewGuid():N}.json");
        try
        {
            var s = new StudioSettings { Language = "EN", Theme = "Light", IsExpertMode = true, FontScale = 1.15 };
            s.Save(tmp);
            var loaded = StudioSettings.Load(tmp);
            Assert.Equal("EN", loaded.Language);
            Assert.Equal("Light", loaded.Theme);
            Assert.True(loaded.IsExpertMode);
            Assert.Equal(1.15, loaded.FontScale);
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }

    [Theory]
    [InlineData("1.1.0", "1.0.0", true)]
    [InlineData("v2.0.0", "1.9.9", true)]
    [InlineData("1.0.0", "1.0.0", false)]
    [InlineData("0.9.5", "1.0.0", false)]
    public void UpdateCheckService_SemVerComparison(string latest, string current, bool expected)
    {
        Assert.Equal(expected, UpdateCheckService.IsNewerVersion(latest, current));
    }
}
