using System.ComponentModel.DataAnnotations;

namespace FinSight.Application.Authentication.Contracts;

public sealed class ChangePasswordRequest
{
    [Required]
    [StringLength(128)]
    public string CurrentPassword { get; init; } = string.Empty;

    [Required]
    [StringLength(128, MinimumLength = 15)]
    public string NewPassword { get; init; } = string.Empty;
}
