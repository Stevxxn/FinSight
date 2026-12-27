
using FinSight.Infrastructure.Identity.Constants;
using Microsoft.AspNetCore.Identity;

namespace FinSight.Infrastructure.Identity.Validators;

public sealed class FinSightPasswordValidator
    : IPasswordValidator<ApplicationUser>
{
    public const int MaximumPasswordLength = 128;

    public Task<IdentityResult> ValidateAsync(
        UserManager<ApplicationUser> manager,
        ApplicationUser user,
        string? password)
    {
        ArgumentNullException.ThrowIfNull(manager);
        ArgumentNullException.ThrowIfNull(user);

        var errors = new List<IdentityError>();

        if (string.IsNullOrWhiteSpace(password))
        {
            errors.Add(new IdentityError
            {
                Code = "PasswordRequired",
                Description = "A password is required."
            });

            return Task.FromResult(
                IdentityResult.Failed(errors.ToArray()));
        }

        if (password.Length > MaximumPasswordLength)
        {
            errors.Add(new IdentityError
            {
                Code = "PasswordTooLong",
                Description =
                    $"Passwords must not exceed " +
                    $"{MaximumPasswordLength} characters."
            });

            return Task.FromResult(
                IdentityResult.Failed(errors.ToArray()));
        }

        if (BlockedPasswords.Contains(password))
        {
            errors.Add(new IdentityError
            {
                Code = "PasswordBlocked",
                Description =
                    "This password is too common. " +
                    "Choose a different password."
            });
        }

        if (string.Equals(
                password,
                user.Email,
                StringComparison.OrdinalIgnoreCase) ||
            string.Equals(
                password,
                user.UserName,
                StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(new IdentityError
            {
                Code = "PasswordMatchesUserIdentity",
                Description =
                    "The password must not match " +
                    "the email address or username."
            });
        }

        if (password.All(character => character == password[0]))
        {
            errors.Add(new IdentityError
            {
                Code = "PasswordRepeatedCharacters",
                Description =
                    "The password must not consist " +
                    "of a single repeated character."
            });
        }

        var result = errors.Count == 0
            ? IdentityResult.Success
            : IdentityResult.Failed(errors.ToArray());

        return Task.FromResult(result);
    }
}
