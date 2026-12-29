using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Administration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinSight.Infrastructure.Persistence.Configurations;

public sealed class AdministrativeAuditEntryConfiguration
    : IEntityTypeConfiguration<AdministrativeAuditEntry>
{
    public void Configure(
        EntityTypeBuilder<AdministrativeAuditEntry> builder)
    {
        builder.ToTable("administrative_audit", table =>
        {
            table.HasCheckConstraint(
                "ck_administrative_audit_action",
                "action BETWEEN 1 AND 5");

            table.HasCheckConstraint(
                "ck_administrative_audit_source",
                "source IN (1, 2)");

            table.HasCheckConstraint(
                "ck_administrative_audit_actor_source",
                """
                (
                    source = 1
                    AND actor_user_id IS NULL
                )
                OR
                (
                    source = 2
                    AND actor_user_id IS NOT NULL
                )
                """);

            table.HasCheckConstraint(
                "ck_administrative_audit_promotion_source",
                "action <> 1 OR source = 1");

            table.HasCheckConstraint(
                "ck_administrative_audit_finite_date",
                "isfinite(occurred_at_utc)");

            table.HasCheckConstraint(
                "ck_administrative_audit_reason",
                "length(btrim(reason)) > 0");

            table.HasCheckConstraint(
                "ck_administrative_audit_valid_ids",
                """
                id <> '00000000-0000-0000-0000-000000000000'
                AND
                target_user_id <> '00000000-0000-0000-0000-000000000000'
                AND
                (
                    actor_user_id IS NULL
                    OR actor_user_id <> '00000000-0000-0000-0000-000000000000'
                )
                """);
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(x => x.ActorUserId)
            .HasColumnName("actor_user_id");

        builder.Property(x => x.TargetUserId)
            .HasColumnName("target_user_id")
            .IsRequired();

        builder.Property(x => x.Action)
            .HasColumnName("action")
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.Source)
            .HasColumnName("source")
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.OccurredAtUtc)
            .HasColumnName("occurred_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(x => x.Reason)
            .HasColumnName("reason")
            .HasMaxLength(
                AdministrativeAuditEntry.MaximumReasonLength)
            .IsRequired();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.ActorUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.TargetUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new
            {
                x.TargetUserId,
                x.OccurredAtUtc
            })
            .HasDatabaseName(
                "ix_administrative_audit_target_date");

        builder.HasIndex(x => new
            {
                x.ActorUserId,
                x.OccurredAtUtc
            })
            .HasDatabaseName(
                "ix_administrative_audit_actor_date");

        builder.HasIndex(x => x.OccurredAtUtc)
            .HasDatabaseName(
                "ix_administrative_audit_date");
    }
}
