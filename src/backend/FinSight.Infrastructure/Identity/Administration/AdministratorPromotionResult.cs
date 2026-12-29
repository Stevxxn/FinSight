namespace FinSight.Infrastructure.Identity.Administration;

public enum AdministratorPromotionResult
{
    Promoted = 1,
    AlreadyAdministrator = 2,
    UserNotFound = 3,
    EmailNotConfirmed = 4,
    AccountLocked = 5,
    InvalidAccount = 6,
    IdentityOperationFailed = 7,
    InvalidReason = 8
}
