
using FinSight.Application.Authentication.Contracts;

namespace FinSight.Application.Authentication.Interfaces;

public interface IRefreshTokenService
{
    Task<AuthenticationResult> RefreshAsync(
        string? rawRefreshToken,
        CancellationToken cancellationToken = default);
}
