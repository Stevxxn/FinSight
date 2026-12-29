namespace FinSight.Application.Authentication.Contracts;

public sealed class AuthenticationResult
{
    private AuthenticationResult()
    {
    }
    public bool Succeeded =>
        Error == AuthenticationError.None;

    public AuthenticationError Error { get; private init; }

    public AuthenticatedUser? User { get; private init; }

    public AccessTokenResult? AccessToken { get; private init; }

    public Guid? SessionId { get; private init; }

    public string? RefreshToken { get; private init; }

    public DateTime? RefreshTokenExpiresAtUtc { get; private init; }

    public IReadOnlyCollection<string> Errors { get; private init; }
        = Array.Empty<string>();

    public static AuthenticationResult Registered(
        AuthenticatedUser user)
    {
        return new AuthenticationResult
        {
            User = user
        };
    }

    public static AuthenticationResult Authenticated(
        AuthenticatedUser user,
        AccessTokenResult accessToken,
        Guid sessionId,
        string refreshToken,
        DateTime refreshTokenExpiresAtUtc)
    {
        return new AuthenticationResult
        {
            User = user,
            AccessToken = accessToken,
            SessionId = sessionId,
            RefreshToken = refreshToken,
            RefreshTokenExpiresAtUtc = refreshTokenExpiresAtUtc
        };
    }

    public static AuthenticationResult Failure(
        AuthenticationError error,
        params string[] errors)
    {
        if (error == AuthenticationError.None)
        {
            throw new ArgumentException(
                "A failure requires an error.",
                nameof(error));
        }

        return new AuthenticationResult
        {
            Error = error,
            Errors = errors
        };
    }



    public override string ToString()
    {
        return $"AuthenticationResult {{ Succeeded = {Succeeded}, Error = {Error} }}";
    }
}
