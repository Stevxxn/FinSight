using FinSight.Application.Administration.Contracts;

namespace FinSight.Application.Administration.Interfaces;

public interface IAdministrativeUserService
{
    Task<AdministrativeUserPage> GetUsersAsync(
        int page,
        int pageSize,
        string? search,
        CancellationToken cancellationToken = default);

    Task<AdministrativeUserInfo?> GetUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<AdministrativeOperationResult> LockAsync(
        Guid actorUserId,
        Guid actorSessionId,
        Guid targetUserId,
        LockUserRequest request,
        CancellationToken cancellationToken = default);

    Task<AdministrativeOperationResult> UnlockAsync(
        Guid actorUserId,
        Guid actorSessionId,
        Guid targetUserId,
        AdministrativeReasonRequest request,
        CancellationToken cancellationToken = default);

    Task<AdministrativeOperationResult> RevokeSessionsAsync(
        Guid actorUserId,
        Guid actorSessionId,
        Guid targetUserId,
        AdministrativeReasonRequest request,
        CancellationToken cancellationToken = default);
}
