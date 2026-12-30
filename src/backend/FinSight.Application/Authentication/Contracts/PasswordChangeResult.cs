namespace FinSight.Application.Authentication.Contracts;

public enum PasswordChangeStatus
{
    Succeeded = 1,
    InvalidRequest = 2,
    InvalidSession = 3,
    InvalidCredentials = 4,
    AccountLocked = 5,
    PasswordUnavailable = 6,
    PasswordRejected = 7
}

public sealed record PasswordChangeResult(
    PasswordChangeStatus Status);
