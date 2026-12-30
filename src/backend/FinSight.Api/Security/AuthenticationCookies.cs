namespace FinSight.Api.Security;

public static class AuthenticationCookies
{
    public const string RefreshCookieName =
        "__Secure-FinSight.RefreshToken";

    public const string ChallengeCookieName =
        "__Secure-FinSight.GoogleChallenge";

    public const string RefreshCookiePath =
        "/api/auth";

    public const string ChallengeCookiePath =
        "/api/auth/google";

    public static void AppendRefresh(
        HttpResponse response,
        string token,
        DateTime expiresAtUtc)
    {
        response.Cookies.Append(
            RefreshCookieName,
            token,
            CreateOptions(
                RefreshCookiePath,
                expiresAtUtc));
    }

    public static void DeleteRefresh(
        HttpResponse response)
    {
        response.Cookies.Delete(
            RefreshCookieName,
            CreateOptions(RefreshCookiePath));
    }

    public static void AppendChallenge(
        HttpResponse response,
        string browserBinding,
        DateTime expiresAtUtc)
    {
        response.Cookies.Append(
            ChallengeCookieName,
            browserBinding,
            CreateOptions(
                ChallengeCookiePath,
                expiresAtUtc));
    }

    public static void DeleteChallenge(
        HttpResponse response)
    {
        response.Cookies.Delete(
            ChallengeCookieName,
            CreateOptions(ChallengeCookiePath));
    }

    private static CookieOptions CreateOptions(
        string path,
        DateTime? expiresAtUtc = null)
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = path,
            IsEssential = true,
            Expires = expiresAtUtc.HasValue
                ? new DateTimeOffset(expiresAtUtc.Value)
                : null
        };
    }
}
