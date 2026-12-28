
using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Identity.Sessions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinSight.Infrastructure.Persistence.Configurations;

public sealed class RefreshTokenConfiguration
    : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(
        EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_tokens", table =>
        {
            table.HasCheckConstraint(
                "ck_refresh_tokens_hash",
                "token_hash ~ '^[0-9a-f]{64}$'");

            table.HasCheckConstraint(
                "ck_refresh_tokens_expiration",
                """
                expires_at_utc > created_at_utc
                AND expires_at_utc <=
                    created_at_utc + interval '168 hours'
                """);

            table.HasCheckConstraint(
                "ck_refresh_tokens_consumption",
                """
                (
                    consumed_at_utc IS NULL
                    AND replaced_by_token_id IS NULL
                )
                OR
                (
                    consumed_at_utc IS NOT NULL
                    AND replaced_by_token_id IS NOT NULL
                    AND consumed_at_utc >= created_at_utc
                    AND consumed_at_utc < expires_at_utc
                    AND replaced_by_token_id <> id
                )
                """);

            table.HasCheckConstraint(
                "ck_refresh_tokens_revocation",
                """
                revoked_at_utc IS NULL
                OR
                (
                    revoked_at_utc >= created_at_utc
                    AND (
                        consumed_at_utc IS NULL
                        OR revoked_at_utc >= consumed_at_utc
                    )
                )
                """);

            table.HasCheckConstraint(
                "ck_refresh_tokens_finite_dates",
                """
                isfinite(created_at_utc)
                AND isfinite(expires_at_utc)
                AND (
                    consumed_at_utc IS NULL
                    OR isfinite(consumed_at_utc)
                )
                AND (
                    revoked_at_utc IS NULL
                    OR isfinite(revoked_at_utc)
                )
                """);
        });

        builder.HasKey(token => token.Id);

        builder.Property(token => token.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(token => token.SessionId)
            .HasColumnName("session_id")
            .IsRequired();

        builder.Property(token => token.TokenHash)
            .HasColumnName("token_hash")
            .HasMaxLength(
                AuthenticationDefaults.TokenHashLength)
            .IsRequired();

        builder.Property(token => token.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(token => token.ExpiresAtUtc)
            .HasColumnName("expires_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(token => token.ConsumedAtUtc)
            .HasColumnName("consumed_at_utc")
            .HasColumnType("timestamp with time zone");

        builder.Property(token => token.RevokedAtUtc)
            .HasColumnName("revoked_at_utc")
            .HasColumnType("timestamp with time zone");

        builder.Property(token => token.ReplacedByTokenId)
            .HasColumnName("replaced_by_token_id");

        builder.Property<uint>("Version")
            .IsRowVersion();

        builder.HasOne<AuthenticationSession>()
            .WithMany()
            .HasForeignKey(token => token.SessionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasAlternateKey(token => new
            {
                token.SessionId,
                token.Id
            })
            .HasName("ak_refresh_tokens_session_id_id");

        builder.HasOne<RefreshToken>()
            .WithMany()
            .HasForeignKey(token => new
            {
                token.SessionId,
                token.ReplacedByTokenId
            })
            .HasPrincipalKey(token => new
            {
                token.SessionId,
                token.Id
            })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(token => token.TokenHash)
            .IsUnique()
            .HasDatabaseName(
                "ux_refresh_tokens_hash");

        builder.HasIndex(token => token.ReplacedByTokenId)
            .IsUnique()
            .HasFilter(
                "replaced_by_token_id IS NOT NULL")
            .HasDatabaseName(
                "ux_refresh_tokens_replacement");

        builder.HasIndex(token => new
            {
                token.SessionId,
                token.ExpiresAtUtc
            })
            .HasDatabaseName(
                "ix_refresh_tokens_session_expiration");

        builder.HasIndex(token => token.ExpiresAtUtc)
            .HasDatabaseName(
                "ix_refresh_tokens_expiration");
    }
}
