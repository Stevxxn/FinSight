
using FinSight.Infrastructure.Identity.Configuration;
using FinSight.Infrastructure.Identity.Google;

namespace FinSight.Infrastructure.UnitTests.Identity;

public sealed class GoogleTokenValidatorTests
{
    private readonly GoogleTokenValidator _validator = new(
        new GoogleSettings(
            "123456789-finsight-test.apps.googleusercontent.com"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    [InlineData("\r\n")]
    public async Task ValidateAsync_EmptyToken_ReturnsNull(
        string? token)
    {
        var result = await _validator.ValidateAsync(token!);

        Assert.Null(result);
    }

    [Fact]
    public async Task ValidateAsync_OversizedToken_ReturnsNull()
    {
        var token = new string('a', 8193);

        var result = await _validator.ValidateAsync(token);

        Assert.Null(result);
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("invalid.token")]
    public async Task ValidateAsync_MalformedToken_ReturnsNull(
        string token)
    {
        var result = await _validator.ValidateAsync(token);

        Assert.Null(result);
    }

    [Fact]
    public async Task ValidateAsync_CancelledRequest_Throws()
    {
        using var cancellation = new CancellationTokenSource();

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _validator.ValidateAsync(
                "invalid-token",
                cancellation.Token));
    }
}
