using System.ComponentModel.DataAnnotations;

namespace FinSight.Application.Authentication.Contracts;

public sealed class RegisterRequest
{
    [Required]
    [EmailAddress]
    [StringLength(254)]
    public string Email { get; init; } = string.Empty;

    [Required]
    [StringLength(128, MinimumLength = 15)]
    public string Password { get; init; } = string.Empty;
}
