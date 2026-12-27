
using FinSight.Infrastructure.Identity.Constants;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace FinSight.Infrastructure.Identity.Initialization;

public sealed class IdentityInitializer
{
    private readonly RoleManager<IdentityRole<Guid>> _roleManager;

    private readonly ILogger<IdentityInitializer> _logger;

    public IdentityInitializer(
        RoleManager<IdentityRole<Guid>> roleManager,
        ILogger<IdentityInitializer> logger)
    {
        _roleManager = roleManager;
        _logger = logger;
    }

    public async Task InitializeAsync()
    {
        string[] requiredRoles =
        [
            ApplicationRoles.User,
            ApplicationRoles.Admin
        ];

        foreach (var roleName in requiredRoles)
        {
            if (await _roleManager.RoleExistsAsync(roleName))
            {
                _logger.LogDebug(
                    "Identity role {RoleName} already exists.",
                    roleName);

                continue;
            }

            var role = new IdentityRole<Guid>
            {
                Id = Guid.NewGuid(),
                Name = roleName
            };

            var result = await _roleManager.CreateAsync(role);

            if (!result.Succeeded)
            {
                var errors = string.Join(
                    "; ",
                    result.Errors.Select(error => error.Code));

                throw new InvalidOperationException(
                    $"Failed to initialize role '{roleName}': {errors}");
            }

            _logger.LogInformation(
                "Identity role {RoleName} initialized successfully.",
                roleName);
        }
    }
}
