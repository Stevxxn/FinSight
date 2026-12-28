using FinSight.Application.Authentication.Contracts;

namespace FinSight.Application.Authentication.Interfaces;

public interface IAuthenticationService
{
    Task<AuthenticationResult> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default);

    Task<AuthenticationResult> LoginAsync(
        LoginRequest request,
        string? ipAddress = null,
        string? userAgent = null,
        CancellationToken cancellationToken = default);

    Task<AuthenticatedUser?> GetCurrentUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
