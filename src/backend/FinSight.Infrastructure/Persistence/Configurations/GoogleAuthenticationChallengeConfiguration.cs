using FinSight.Infrastructure.Identity.Google;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinSight.Infrastructure.Persistence.Configurations;

public sealed class GoogleAuthenticationChallengeConfiguration
    : IEntityTypeConfiguration<GoogleAuthenticationChallenge>
{
    public void Configure(
        EntityTypeBuilder<GoogleAuthenticationChallenge> builder)
    {
        builder.ToTable("google_auth_challenges", table =>
        {
            table.HasCheckConstraint(
                "ck_google_challenges_nonce_hash",
                "nonce_hash ~ '^[0-9a-f]{64}$'");

            table.HasCheckConstraint(
                "ck_google_challenges_binding_hash",
                "browser_binding_hash ~ '^[0-9a-f]{64}$'");

            table.HasCheckConstraint(
                "ck_google_challenges_expiration",
                """
                isfinite(created_at_utc)
                AND isfinite(expires_at_utc)
                AND expires_at_utc =
                    created_at_utc + interval '5 minutes'
                """);
        });

        builder.HasKey(challenge => challenge.Id);

        builder.Property(challenge => challenge.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(challenge => challenge.NonceHash)
            .HasColumnName("nonce_hash")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(challenge => challenge.BrowserBindingHash)
            .HasColumnName("browser_binding_hash")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(challenge => challenge.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(challenge => challenge.ExpiresAtUtc)
            .HasColumnName("expires_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.HasIndex(challenge => challenge.NonceHash)
            .IsUnique()
            .HasDatabaseName("ux_google_challenges_nonce_hash");

        builder.HasIndex(challenge => challenge.ExpiresAtUtc)
            .HasDatabaseName("ix_google_challenges_expiration");
    }
}
