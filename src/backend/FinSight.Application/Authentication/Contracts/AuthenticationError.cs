
namespace FinSight.Application.Authentication.Contracts;

public enum AuthenticationError
{
    None = 0,
    InvalidRegistration = 1,
    DuplicateEmail = 2,
    InvalidCredentials = 3,
    AccountLocked = 4,
    UserNotFound = 5,
    InvalidRefreshToken = 6,
    RefreshTokenExpired = 7,
    RefreshTokenReuse = 8,
    SessionExpired = 9,
    SessionRevoked = 10,
    SessionNotFound = 11
}
