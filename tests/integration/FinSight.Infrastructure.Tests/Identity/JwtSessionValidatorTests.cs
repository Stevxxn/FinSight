
using System.Security.Claims;
using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Identity.Tokens;
using FinSight.Infrastructure.Tests.Fixtures;
using FinSight.Infrastructure.Tests.Helpers;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class JwtSessionValidatorTests
    : IntegrationTestBase
{
    private static readonly DateTime Now =
        new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    public JwtSessionValidatorTests(PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return new DateTimeOffset(Now);
        }
    }

    private async Task<(Guid UserId, Guid SessionId)> SeedAsync(
        DateTime? createdAt = null,
        string roleName = ApplicationRoles.User)
    {
        await using var context = CreateDbContext();

        var user = TestDataFactory.CreateUser();

        user.LockoutEnabled = true;

        var role = await context.Roles.SingleOrDefaultAsync(
            item => item.Name == roleName);

        if (role is null)
        {
            role = new IdentityRole<Guid>
            {
                Id = Guid.NewGuid(),
                Name = roleName,
                NormalizedName = roleName.ToUpperInvariant()
            };

            context.Roles.Add(role);
        }

        var session = new AuthenticationSession(
            user.Id,
            createdAt ?? Now.AddHours(-1));

        context.Users.Add(user);

        context.Set<IdentityUserRole<Guid>>().Add(
            new IdentityUserRole<Guid>
            {
                UserId = user.Id,
                RoleId = role.Id
            });

        context.AuthenticationSessions.Add(session);

        await context.SaveChangesAsync();

        return (user.Id, session.Id);
    }

    private static ClaimsPrincipal CreatePrincipal(
        Guid userId,
        Guid sessionId,
        params string[] roles)
    {
        var claims = new List<Claim>
        {
            new("sub", userId.ToString()),
            new("sid", sessionId.ToString()),
            new("jti", Guid.NewGuid().ToString())
        };

        claims.AddRange(
            roles.Select(role => new Claim("role", role)));

        return new ClaimsPrincipal(
            new ClaimsIdentity(
                claims,
                "Bearer",
                "sub",
                "role"));
    }

    private async Task<bool> ValidateAsync(
        ClaimsPrincipal principal)
    {
        await using var context = CreateDbContext();

        var validator = new JwtSessionValidator(
            context,
            new FixedTimeProvider());

        return await validator.ValidateAsync(principal);
    }

    [Fact]
    public async Task Validate_AcceptsActiveSession()
    {
        var (userId, sessionId) = await SeedAsync();

        Assert.True(await ValidateAsync(
            CreatePrincipal(
                userId,
                sessionId,
                ApplicationRoles.User)));
    }

    [Fact]
    public async Task Validate_RejectsUnknownSession()
    {
        var (userId, _) = await SeedAsync();

        Assert.False(await ValidateAsync(
            CreatePrincipal(
                userId,
                Guid.NewGuid(),
                ApplicationRoles.User)));
    }

    [Fact]
    public async Task Validate_RejectsWrongSessionOwner()
    {
        var first = await SeedAsync();
        var second = await SeedAsync();

        Assert.False(await ValidateAsync(
            CreatePrincipal(
                first.UserId,
                second.SessionId,
                ApplicationRoles.User)));
    }

    [Fact]
    public async Task Validate_RejectsExpiredSession()
    {
        var (userId, sessionId) =
            await SeedAsync(Now.AddDays(-30));

        Assert.False(await ValidateAsync(
            CreatePrincipal(
                userId,
                sessionId,
                ApplicationRoles.User)));
    }

    [Fact]
    public async Task Validate_RejectsFutureSession()
    {
        var (userId, sessionId) =
            await SeedAsync(Now.AddHours(1));

        Assert.False(await ValidateAsync(
            CreatePrincipal(
                userId,
                sessionId,
                ApplicationRoles.User)));
    }

    [Fact]
    public async Task Validate_RejectsRevokedSession()
    {
        var (userId, sessionId) = await SeedAsync();

        await using (var context = CreateDbContext())
        {
            var session = await context.AuthenticationSessions
                .SingleAsync(item => item.Id == sessionId);

            session.Revoke(
                SessionRevocationReason.UserLogout,
                Now);

            await context.SaveChangesAsync();
        }

        Assert.False(await ValidateAsync(
            CreatePrincipal(
                userId,
                sessionId,
                ApplicationRoles.User)));
    }

    [Fact]
    public async Task Validate_RejectsLockedUser()
    {
        var (userId, sessionId) = await SeedAsync();

        await using (var context = CreateDbContext())
        {
            var user = await context.Users
                .SingleAsync(item => item.Id == userId);

            user.LockoutEnd =
                new DateTimeOffset(Now.AddMinutes(15));

            await context.SaveChangesAsync();
        }

        Assert.False(await ValidateAsync(
            CreatePrincipal(
                userId,
                sessionId,
                ApplicationRoles.User)));
    }

    [Fact]
    public async Task Validate_AcceptsUserAfterLockoutExpires()
    {
        var (userId, sessionId) = await SeedAsync();

        await using (var context = CreateDbContext())
        {
            var user = await context.Users
                .SingleAsync(item => item.Id == userId);

            user.LockoutEnd =
                new DateTimeOffset(Now.AddMinutes(-1));

            await context.SaveChangesAsync();
        }

        Assert.True(await ValidateAsync(
            CreatePrincipal(
                userId,
                sessionId,
                ApplicationRoles.User)));
    }

    [Fact]
    public async Task Validate_RejectsUnauthorizedAdminRole()
    {
        var (userId, sessionId) = await SeedAsync();

        Assert.False(await ValidateAsync(
            CreatePrincipal(
                userId,
                sessionId,
                ApplicationRoles.Admin)));
    }

    [Fact]
    public async Task Validate_AcceptsAssignedAdminRole()
    {
        var (userId, sessionId) = await SeedAsync(
            roleName: ApplicationRoles.Admin);

        Assert.True(await ValidateAsync(
            CreatePrincipal(
                userId,
                sessionId,
                ApplicationRoles.Admin)));
    }

    [Fact]
    public async Task Validate_RejectsTokenAfterRoleRemoval()
    {
        var (userId, sessionId) = await SeedAsync();

        var principal = CreatePrincipal(
            userId,
            sessionId,
            ApplicationRoles.User);

        Assert.True(await ValidateAsync(principal));

        await using (var context = CreateDbContext())
        {
            var assignment = await context
                .Set<IdentityUserRole<Guid>>()
                .SingleAsync(item => item.UserId == userId);

            context.Remove(assignment);

            await context.SaveChangesAsync();
        }

        Assert.False(await ValidateAsync(principal));
    }

    [Fact]
    public async Task Validate_RejectsTokenAfterRoleAddition()
    {
        var (userId, sessionId) = await SeedAsync();

        var principal = CreatePrincipal(
            userId,
            sessionId,
            ApplicationRoles.User);

        await using (var context = CreateDbContext())
        {
            var admin = new IdentityRole<Guid>
            {
                Id = Guid.NewGuid(),
                Name = ApplicationRoles.Admin,
                NormalizedName = "ADMIN"
            };

            context.Roles.Add(admin);

            context.Set<IdentityUserRole<Guid>>().Add(
                new IdentityUserRole<Guid>
                {
                    UserId = userId,
                    RoleId = admin.Id
                });

            await context.SaveChangesAsync();
        }

        Assert.False(await ValidateAsync(principal));
    }

    [Fact]
    public async Task Validate_RejectsMissingRoles()
    {
        var (userId, sessionId) = await SeedAsync();

        Assert.False(await ValidateAsync(
            CreatePrincipal(userId, sessionId)));
    }

    [Theory]
    [InlineData("sub")]
    [InlineData("sid")]
    [InlineData("jti")]
    public async Task Validate_RejectsMissingIdentifier(
        string claimType)
    {
        var (userId, sessionId) = await SeedAsync();

        var principal = CreatePrincipal(
            userId,
            sessionId,
            ApplicationRoles.User);

        var identity = (ClaimsIdentity)principal.Identity!;

        identity.RemoveClaim(identity.FindFirst(claimType)!);

        Assert.False(await ValidateAsync(principal));
    }

    [Theory]
    [InlineData("sub")]
    [InlineData("sid")]
    [InlineData("jti")]
    public async Task Validate_RejectsDuplicateIdentifier(
        string claimType)
    {
        var (userId, sessionId) = await SeedAsync();

        var principal = CreatePrincipal(
            userId,
            sessionId,
            ApplicationRoles.User);

        var identity = (ClaimsIdentity)principal.Identity!;

        identity.AddClaim(
            new Claim(claimType, Guid.NewGuid().ToString()));

        Assert.False(await ValidateAsync(principal));
    }

    [Fact]
    public async Task Validate_RejectsMalformedIdentifier()
    {
        var (userId, sessionId) = await SeedAsync();

        var principal = CreatePrincipal(
            userId,
            sessionId,
            ApplicationRoles.User);

        var identity = (ClaimsIdentity)principal.Identity!;

        identity.RemoveClaim(identity.FindFirst("sid")!);
        identity.AddClaim(new Claim("sid", "invalid-guid"));

        Assert.False(await ValidateAsync(principal));
    }
}
