using Astrix.Core.Services;

namespace Astrix.Core.Tests;

public class AppVersionTests
{
    [Fact]
    public void Parse_strips_v_prefix_and_prerelease()
    {
        Assert.Equal(new Version(1, 2, 3), AppVersion.Parse("v1.2.3"));
        Assert.Equal(new Version(1, 2, 3), AppVersion.Parse("1.2.3-beta"));
    }

    [Fact]
    public void IsNewer_compares_semver_like_tags()
    {
        Assert.True(AppVersion.IsNewer("1.1.0", "1.0.0"));
        Assert.True(AppVersion.IsNewer("v1.0.1", "1.0.0"));
        Assert.False(AppVersion.IsNewer("1.0.0", "1.0.0"));
        Assert.False(AppVersion.IsNewer("1.0.0", "1.1.0"));
    }
}
