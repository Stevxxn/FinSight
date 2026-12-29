
using FinSight.Domain.Entities;
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Sessions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using FinSight.Infrastructure.Identity.Google;
using FinSight.Infrastructure.Identity.Administration;
namespace FinSight.Infrastructure.Persistence;

public sealed class FinSightDbContext
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public FinSightDbContext(
        DbContextOptions<FinSightDbContext> options)
        : base(options)
    {
    }

    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Transaction> Transactions => Set<Transaction>();

    public DbSet<Transfer> Transfers => Set<Transfer>();

    public DbSet<Budget> Budgets => Set<Budget>();

    public DbSet<Invoice> Invoices => Set<Invoice>();

    public DbSet<InvoiceItem> InvoiceItems => Set<InvoiceItem>();

    public DbSet<AuthenticationSession> AuthenticationSessions
        => Set<AuthenticationSession>();

    public DbSet<RefreshToken> RefreshTokens
        => Set<RefreshToken>();

    public DbSet<GoogleAuthenticationChallenge>
        GoogleAuthenticationChallenges
            => Set<GoogleAuthenticationChallenge>();

    public DbSet<AdministrativeLock> AdministrativeLocks =>
        Set<AdministrativeLock>();

    public DbSet<AdministrativeAuditEntry> AdministrativeAuditEntries =>
        Set<AdministrativeAuditEntry>();

    public DbSet<AdministrativeSecurityEvent>
        AdministrativeSecurityEvents =>
            Set<AdministrativeSecurityEvent>();
    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<IdentityRole<Guid>>()
            .ToTable("roles");

        modelBuilder.Entity<IdentityUserRole<Guid>>()
            .ToTable("user_roles");

        modelBuilder.Entity<IdentityUserClaim<Guid>>()
            .ToTable("user_claims");

        modelBuilder.Entity<IdentityUserLogin<Guid>>()
            .ToTable("user_logins");

        modelBuilder.Entity<IdentityRoleClaim<Guid>>()
            .ToTable("role_claims");

        modelBuilder.Entity<IdentityUserToken<Guid>>()
            .ToTable("user_tokens");

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(FinSightDbContext).Assembly);
    }
}
