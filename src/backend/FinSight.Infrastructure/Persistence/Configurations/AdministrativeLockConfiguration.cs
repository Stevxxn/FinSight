using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Administration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinSight.Infrastructure.Persistence.Configurations;

public sealed class AdministrativeLockConfiguration
    : IEntityTypeConfiguration<AdministrativeLock>
{
    public void Configure(
        EntityTypeBuilder<AdministrativeLock> builder)
    {
        builder.ToTable("administrative_locks", table =>
        {
            table.HasCheckConstraint(
                "ck_administrative_locks_distinct_users",
                "user_id <> locked_by_user_id");

            table.HasCheckConstraint(
                "ck_administrative_locks_expiration",
                """
                (
                    is_indefinite = TRUE
                    AND locked_until_utc IS NULL
                )
                OR
                (
                    is_indefinite = FALSE
                    AND locked_until_utc IS NOT NULL
                    AND locked_until_utc > locked_at_utc
                )
                """);

            table.HasCheckConstraint(
                "ck_administrative_locks_finite_dates",
                """
                isfinite(locked_at_utc)
                AND
                (
                    locked_until_utc IS NULL
                    OR isfinite(locked_until_utc)
                )
                """);

            table.HasCheckConstraint(
                "ck_administrative_locks_reason",
                "length(btrim(reason)) > 0");

            table.HasCheckConstraint(
                "ck_administrative_locks_valid_ids",
                """
                user_id <> '00000000-0000-0000-0000-000000000000'
                AND
                locked_by_user_id <> '00000000-0000-0000-0000-000000000000'
                """);
        });

        builder.HasKey(x => x.UserId);

        builder.Property(x => x.UserId)
            .HasColumnName("user_id")
            .ValueGeneratedNever();

        builder.Property(x => x.LockedByUserId)
            .HasColumnName("locked_by_user_id")
            .IsRequired();

        builder.Property(x => x.LockedAtUtc)
            .HasColumnName("locked_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(x => x.LockedUntilUtc)
            .HasColumnName("locked_until_utc")
            .HasColumnType("timestamp with time zone");

        builder.Property(x => x.IsIndefinite)
            .HasColumnName("is_indefinite")
            .IsRequired();

        builder.Property(x => x.Reason)
            .HasColumnName("reason")
            .HasMaxLength(
                AdministrativeAuditEntry.MaximumReasonLength)
            .IsRequired();

        builder.Property<uint>("Version")
            .IsRowVersion();

        builder.HasOne<ApplicationUser>()
            .WithOne()
            .HasForeignKey<AdministrativeLock>(
                x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.LockedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.LockedUntilUtc)
            .HasDatabaseName(
                "ix_administrative_locks_expiration")
            .HasFilter("locked_until_utc IS NOT NULL");

        builder.HasIndex(x => x.LockedByUserId)
            .HasDatabaseName(
                "ix_administrative_locks_locked_by");
    }
}
