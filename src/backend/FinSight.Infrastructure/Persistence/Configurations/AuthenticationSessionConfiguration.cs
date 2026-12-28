
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Identity.Sessions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinSight.Infrastructure.Persistence.Configurations;

public sealed class AuthenticationSessionConfiguration
    : IEntityTypeConfiguration<AuthenticationSession>
{
    public void Configure(
        EntityTypeBuilder<AuthenticationSession> builder)
    {
        builder.ToTable("auth_sessions", table =>
        {
            table.HasCheckConstraint(
                "ck_auth_sessions_expiration",
                """
                expires_at_utc =
                    created_at_utc + interval '720 hours'
                """);

            table.HasCheckConstraint(
                "ck_auth_sessions_activity",
                """
                last_activity_at_utc >= created_at_utc
                AND last_activity_at_utc < expires_at_utc
                """);

            table.HasCheckConstraint(
                "ck_auth_sessions_revocation",
                """
                (
                    revoked_at_utc IS NULL
                    AND revocation_reason IS NULL
                )
                OR
                (
                    revoked_at_utc IS NOT NULL
                    AND revocation_reason IS NOT NULL
                    AND revoked_at_utc >= last_activity_at_utc
                    AND revocation_reason BETWEEN 1 AND 8
                )
                """);

            table.HasCheckConstraint(
                "ck_auth_sessions_finite_dates",
                """
                isfinite(created_at_utc)
                AND isfinite(expires_at_utc)
                AND isfinite(last_activity_at_utc)
                AND (
                    revoked_at_utc IS NULL
                    OR isfinite(revoked_at_utc)
                )
                """);
        });

        builder.HasKey(session => session.Id);

        builder.Property(session => session.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(session => session.UserId)
            .HasColumnName("user_id")
            .IsRequired();

        builder.Property(session => session.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(session => session.ExpiresAtUtc)
            .HasColumnName("expires_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(session => session.LastActivityAtUtc)
            .HasColumnName("last_activity_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(session => session.RevokedAtUtc)
            .HasColumnName("revoked_at_utc")
            .HasColumnType("timestamp with time zone");

        builder.Property(session => session.RevocationReason)
            .HasColumnName("revocation_reason")
            .HasConversion<int>();

        builder.Property(session => session.IpAddress)
            .HasColumnName("ip_address")
            .HasMaxLength(
                AuthenticationDefaults.MaximumIpAddressLength);

        builder.Property(session => session.UserAgent)
            .HasColumnName("user_agent")
            .HasMaxLength(
                AuthenticationDefaults.MaximumUserAgentLength);

        builder.Property<uint>("Version")
            .IsRowVersion();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(session => session.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(session => new
            {
                session.UserId,
                session.ExpiresAtUtc
            })
            .HasDatabaseName(
                "ix_auth_sessions_user_expiration");

        builder.HasIndex(session => session.ExpiresAtUtc)
            .HasDatabaseName(
                "ix_auth_sessions_expiration");
    }
}
