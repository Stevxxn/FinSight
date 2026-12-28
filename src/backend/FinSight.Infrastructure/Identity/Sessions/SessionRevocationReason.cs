
namespace FinSight.Infrastructure.Identity.Sessions;

public enum SessionRevocationReason
{
    UserLogout = 1,

    UserLogoutAll = 2,

    UserSessionRevocation = 3,

    RefreshTokenReuse = 4,

    PasswordChanged = 5,

    AdministratorRevocation = 6,

    AccountLocked = 7,

    SecurityIncident = 8
}
