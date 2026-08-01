using D2ST.Protocol.Versioning;
using Xunit;

namespace D2ST.Tests;

public sealed class VersionProfileTests
{
    [Fact]
    public void Resolves722gForClientUnderTest()
    {
        var profile = VersionProfiles.Resolve(3756);
        Assert.Equal(VersionProfiles.V722g, profile);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3756)]
    public void ResolvesLegacyProfileAtAndBelowBound(int clientVersion)
    {
        Assert.Equal("v722g", VersionProfiles.Resolve(clientVersion).Name);
    }

    [Theory]
    [InlineData(3757)]
    [InlineData(8600)]
    [InlineData(0)]
    public void ResolvesModernForNewerOrUnknownBuilds(int clientVersion)
    {
        Assert.Equal("modern", VersionProfiles.Resolve(clientVersion).Name);
    }
}
