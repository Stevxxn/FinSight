using FinSight.Application.Authentication.Contracts;

namespace FinSight.Application.Authentication.Interfaces;

public interface IPasswordChangeService
{
    Task<PasswordChangeResult> ChangePasswordAsync(
        Guid userId,
        Guid sessionId,
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default);
}
