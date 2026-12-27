
using Microsoft.AspNetCore.Identity;

namespace FinSight.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public DateTime CreatedAtUtc { get; private set; }
        = DateTime.UtcNow;
}
