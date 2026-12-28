using FinSight.Infrastructure.Identity.Configuration;

namespace FinSight.Infrastructure.UnitTests.Identity;

public sealed class GoogleSettingsTests
{
    [Fact]
    public void Constructor_ValidClientId_PreservesValue()
    {
        const string clientId =
            "123456789-finsight-test.apps.googleusercontent.com";

        var settings = new GoogleSettings(clientId);

        Assert.Equal(clientId, settings.ClientId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("invalid-client-id")]
    [InlineData("example.com")]
    [InlineData("test.apps.googleusercontent.com.evil.test")]
    [InlineData("test.apps.googleusercontent.com ")]
    [InlineData("test.APPS.GOOGLEUSERCONTENT.COM")]
    public void Constructor_InvalidClientId_Throws(
        string? clientId)
    {
        Assert.Throws<InvalidOperationException>(
            () => new GoogleSettings(clientId!));
    }
}
