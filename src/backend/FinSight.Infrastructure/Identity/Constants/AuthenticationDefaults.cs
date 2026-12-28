
namespace FinSight.Infrastructure.Identity.Constants;

public static class AuthenticationDefaults
{
    public static readonly TimeSpan AccessTokenLifetime =
        TimeSpan.FromMinutes(15);

    public static readonly TimeSpan RefreshTokenLifetime =
        TimeSpan.FromDays(7);

    public static readonly TimeSpan SessionLifetime =
        TimeSpan.FromDays(30);

    public const int RefreshTokenSizeInBytes = 32;

    public const int RefreshTokenEncodedLength = 43;

    public const int TokenHashLength = 64;

    public const int MaximumIpAddressLength = 45;

    public const int MaximumUserAgentLength = 512;
}
