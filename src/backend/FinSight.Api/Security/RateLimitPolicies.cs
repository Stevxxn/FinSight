namespace FinSight.Api.Security;

public static class RateLimitPolicies
{
    public const string Register = "register";

    public const string Login = "login";

    public const string GoogleChallenge = "google-challenge";

    public const string GoogleLogin = "google-login";

    public const string Refresh = "refresh";

    public const string ChangePassword = "change-password";

    public const string AdministrativeRead = "administrative-read";

    public const string AdministrativeWrite = "administrative-write";
}
