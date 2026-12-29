namespace FinSight.Infrastructure.Identity.Administration;

public enum AdministrativeAction
{
    AdministratorPromoted = 1,

    AccountTemporarilyLocked = 2,

    AccountIndefinitelyLocked = 3,

    AccountUnlocked = 4,

    SessionsRevoked = 5
}
