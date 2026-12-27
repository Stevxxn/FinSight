
using FinSight.Domain.Entities;
using FinSight.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinSight.Infrastructure.Persistence.Configurations;

public sealed class AccountConfiguration
    : IEntityTypeConfiguration<Account>
{
    public void Configure(
        EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("accounts", table =>
        {
            table.HasCheckConstraint(
                "ck_accounts_type",
                "type IN (1, 2, 3)");

            table.HasCheckConstraint(
                "ck_accounts_currency",
                "currency = 'USD'");

            table.HasCheckConstraint(
                "ck_accounts_name",
                "length(btrim(name)) > 0");

            table.HasCheckConstraint(
                "ck_accounts_finite_amounts",
                "opening_balance <> 'NaN'::numeric");
        });

        builder.HasKey(account => account.Id);

        builder.Property(account => account.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(account => account.UserId)
            .HasColumnName("user_id")
            .IsRequired();

        builder.Property(account => account.Name)
            .HasColumnName("name")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(account => account.Type)
            .HasColumnName("type")
            .HasConversion<int>()
            .IsRequired();

        builder.Property(account => account.OpeningBalance)
            .HasColumnName("opening_balance")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(account => account.Currency)
            .HasColumnName("currency")
            .HasMaxLength(3)
            .IsRequired();

        builder.Property(account => account.IsActive)
            .HasColumnName("is_active")
            .IsRequired();

        builder.Property(account => account.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(account => account.UpdatedAtUtc)
            .HasColumnName("updated_at_utc")
            .HasColumnType("timestamp with time zone");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(account => account.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(account => new
        {
            account.UserId,
            account.IsActive
        })
        .HasDatabaseName("ix_accounts_user_id_is_active");
    }
}
