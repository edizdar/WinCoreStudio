using WinCore.Shared;
using Xunit;

namespace WinCore.Tests;

public class AppPathsTests
{
    [Fact]
    public void ExtractEmbeddedData_ExtractsAllCoreAssets_AndIsIdempotent()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"wincore-test-data-{Guid.NewGuid():N}");
        try
        {
            var extracted1 = AppPaths.ExtractEmbeddedData(tempRoot);
            Assert.True(Directory.Exists(extracted1));
            Assert.True(File.Exists(Path.Combine(extracted1, ".ready")));
            Assert.True(File.Exists(Path.Combine(extracted1, "FeatureDictionary.pfs")));
            Assert.True(Directory.Exists(Path.Combine(extracted1, "rules")));
            Assert.NotEmpty(Directory.GetFiles(Path.Combine(extracted1, "rules"), "*.json"));
            Assert.True(File.Exists(Path.Combine(extracted1, "winutil", "applications.json")));
            Assert.True(File.Exists(Path.Combine(extracted1, "winutil", "autounattend.xml")));

            var extracted2 = AppPaths.ExtractEmbeddedData(tempRoot);
            Assert.Equal(extracted1, extracted2);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                try { Directory.Delete(tempRoot, recursive: true); } catch { }
            }
        }
    }
}
