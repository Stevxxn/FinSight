using FinSight.Infrastructure.Identity.Administration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinSight.Infrastructure.Persistence.Configurations;

public sealed class AdministrativeSecurityEventConfiguration
    : IEntityTypeConfiguration<AdministrativeSecurityEvent>
{
    public void Configure(
        EntityTypeBuilder<AdministrativeSecurityEvent> builder)
    {
        builder.ToTable(
            "administrative_security_events",
            table =>
            {
                table.HasCheckConstraint(
                    "ck_admin_security_event_operation",
                    """
                    operation IN (
                        'ListUsers',
                        'GetUser',
                        'LockUser',
                        'UnlockUser',
                        'RevokeSessions'
                    )
                    """);

                table.HasCheckConstraint(
                    "ck_admin_security_event_status",
                    "status_code IN (400, 401, 403, 404, 409)");

                table.HasCheckConstraint(
                    "ck_admin_security_event_finite_date",
                    "isfinite(occurred_at_utc)");

                table.HasCheckConstraint(
                    "ck_admin_security_event_valid_ids",
                    """
                    id <> '00000000-0000-0000-0000-000000000000'
                    AND
                    (
                        actor_user_id IS NULL
                        OR actor_user_id <>
                            '00000000-0000-0000-0000-000000000000'
                    )
                    AND
                    (
                        requested_target_user_id IS NULL
                        OR requested_target_user_id <>
                            '00000000-0000-0000-0000-000000000000'
                    )
                    """);
            });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(x => x.ActorUserId)
            .HasColumnName("actor_user_id");

        builder.Property(x => x.RequestedTargetUserId)
            .HasColumnName("requested_target_user_id");

        builder.Property(x => x.Operation)
            .HasColumnName("operation")
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.StatusCode)
            .HasColumnName("status_code")
            .IsRequired();

        builder.Property(x => x.OccurredAtUtc)
            .HasColumnName("occurred_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.HasIndex(x => x.OccurredAtUtc)
            .HasDatabaseName("ix_admin_security_event_date");

        builder.HasIndex(x => new
            {
                x.ActorUserId,
                x.OccurredAtUtc
            })
            .HasDatabaseName("ix_admin_security_event_actor_date");

        builder.HasIndex(x => new
            {
                x.RequestedTargetUserId,
                x.OccurredAtUtc
            })
            .HasDatabaseName("ix_admin_security_event_target_date");
    }
}
