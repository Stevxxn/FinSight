using Microsoft.AspNetCore.Authorization;

namespace FinSight.Infrastructure.Identity.Authorization;

public sealed class VerifiedAdministratorRequirement
    : IAuthorizationRequirement
{
}
