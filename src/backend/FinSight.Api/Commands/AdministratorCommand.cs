using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Administration;
using Microsoft.AspNetCore.Identity;

namespace FinSight.Api.Commands;

public static class AdministratorCommand
{
    public static async Task<int> ExecuteAsync(
        IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        if (Console.IsInputRedirected)
        {
            Console.Error.WriteLine(
                "An interactive terminal is required.");

            return 1;
        }

        await using var scope = services.CreateAsyncScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var provisioningService = scope.ServiceProvider
            .GetRequiredService<AdministratorProvisioningService>();

        Console.WriteLine();
        Console.WriteLine("========================================");
        Console.WriteLine(" FinSight - Administrator Provisioning");
        Console.WriteLine("========================================");
        Console.WriteLine();

        Console.Write("Account email: ");

        var email = Console.ReadLine()?.Trim();

        if (string.IsNullOrWhiteSpace(email)
            || email.Length > 254)
        {
            Console.Error.WriteLine("Invalid email address.");
            return 1;
        }

        var user = await userManager.FindByEmailAsync(email);

        if (user is null)
        {
            Console.Error.WriteLine("Account not found.");
            return 1;
        }

        if (!await userManager.IsEmailConfirmedAsync(user))
        {
            Console.Error.WriteLine(
                "The account email must be verified before promotion.");

            return 1;
        }

        Console.WriteLine();
        Console.WriteLine($"User ID: {user.Id}");
        Console.WriteLine($"Email: {user.Email}");
        Console.WriteLine(
            "All existing sessions will be revoked.");

        Console.WriteLine();

        Console.WriteLine(
            "Do not include passwords, tokens or sensitive information.");

        Console.Write("Reason for promotion: ");

        var reason = Console.ReadLine()?.Trim();

        if (string.IsNullOrWhiteSpace(reason)
            || reason.Length >
                AdministrativeAuditEntry.MaximumReasonLength
            || reason.Any(char.IsControl))
        {
            Console.Error.WriteLine(
                "A valid administrative reason is required.");

            return 1;
        }

        Console.WriteLine();
        Console.Write("Type PROMOTE to confirm: ");

        var confirmation = Console.ReadLine();

        if (!string.Equals(
            confirmation,
            "PROMOTE",
            StringComparison.Ordinal))
        {
            Console.WriteLine("Operation cancelled.");
            return 0;
        }

        var result = await provisioningService.PromoteAsync(
            user.Id,
            reason,
            cancellationToken);

        switch (result)
        {
            case AdministratorPromotionResult.Promoted:

                Console.WriteLine(
                    "Administrator role granted successfully.");

                Console.WriteLine(
                    "Previous sessions have been revoked.");

                Console.WriteLine(
                    "The operation has been audited.");

                return 0;

            case AdministratorPromotionResult.AlreadyAdministrator:

                Console.WriteLine(
                    "The account is already an administrator.");

                return 0;

            case AdministratorPromotionResult.EmailNotConfirmed:

                Console.Error.WriteLine(
                    "The account email is not verified.");

                return 1;

            case AdministratorPromotionResult.AccountLocked:

                Console.Error.WriteLine(
                    "Locked accounts cannot be promoted.");

                return 1;

            case AdministratorPromotionResult.UserNotFound:

                Console.Error.WriteLine(
                    "Account no longer exists.");

                return 1;

            case AdministratorPromotionResult.InvalidAccount:

                Console.Error.WriteLine(
                    "The account is not eligible for promotion.");

                return 1;

            case AdministratorPromotionResult.InvalidReason:

                Console.Error.WriteLine(
                    "The administrative reason is invalid.");

                return 1;

            default:

                Console.Error.WriteLine(
                    "Administrator provisioning failed.");

                return 1;
        }
    }
}
