
using FinSight.Application.Authentication.Contracts;

namespace FinSight.Application.Authentication.Interfaces;

public interface ISessionManagementService
{
    Task<IReadOnlyList<SessionInfo>> GetSessionsAsync(
        Guid userId,
        Guid currentSessionId,
        CancellationToken cancellationToken = default);

    Task<bool> LogoutAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<int> LogoutAllAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> RevokeSessionAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default);
}
