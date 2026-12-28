using System.ComponentModel.DataAnnotations;

namespace FinSight.Application.Authentication.Contracts;

public sealed class GoogleLoginRequest
{
    [Required]
    [StringLength(8192)]
    public string IdToken { get; init; } = string.Empty;
}
