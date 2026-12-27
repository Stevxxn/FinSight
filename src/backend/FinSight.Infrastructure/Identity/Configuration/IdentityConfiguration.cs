using Microsoft.AspNetCore.Identity;

namespace FinSight.Infrastructure.Identity.Configuration;

public static class IdentityConfiguration
{
    public static void Configure(IdentityOptions options)
    {
        // Password policy
        options.Password.RequiredLength = 15;
        options.Password.RequiredUniqueChars = 1;

        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;

        // User policy
        options.User.RequireUniqueEmail = true;

        // Account lockout policy
        options.Lockout.AllowedForNewUsers = true;

        options.Lockout.MaxFailedAccessAttempts = 5;

        options.Lockout.DefaultLockoutTimeSpan =
            TimeSpan.FromMinutes(15);

        // Email verification will be required
        // before production deployment.
        options.SignIn.RequireConfirmedEmail = false;
        options.SignIn.RequireConfirmedAccount = false;
        options.SignIn.RequireConfirmedPhoneNumber = false;
    }
}
