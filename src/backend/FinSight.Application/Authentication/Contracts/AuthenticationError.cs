namespace FinSight.Application.Authentication.Contracts;

public enum AuthenticationError
{
    None = 0,
    InvalidRegistration = 1,
    DuplicateEmail = 2,
    InvalidCredentials = 3,
    AccountLocked = 4,
    UserNotFound = 5
}
