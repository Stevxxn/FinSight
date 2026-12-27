
using FinSight.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinSight.Infrastructure.Persistence.Configurations;

public sealed class TransferConfiguration
    : IEntityTypeConfiguration<Transfer>
{
    public void Configure(
        EntityTypeBuilder<Transfer> builder)
    {
        builder.ToTable("transfers", table =>
        {
            table.HasCheckConstraint(
                "ck_transfers_amount",
                "amount > 0");

            table.HasCheckConstraint(
                "ck_transfers_different_accounts",
                "source_account_id <> target_account_id");

            table.HasCheckConstraint(
                "ck_transfers_description",
                "length(btrim(description)) > 0");

            table.HasCheckConstraint(
                "ck_transfers_finite_amounts",
                "amount <> 'NaN'::numeric");
        });

        builder.HasKey(transfer => transfer.Id);

        builder.Property(transfer => transfer.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(transfer => transfer.SourceAccountId)
            .HasColumnName("source_account_id")
            .IsRequired();

        builder.Property(transfer => transfer.TargetAccountId)
            .HasColumnName("target_account_id")
            .IsRequired();

        builder.Property(transfer => transfer.Amount)
            .HasColumnName("amount")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(transfer => transfer.Description)
            .HasColumnName("description")
            .HasMaxLength(250)
            .IsRequired();

        builder.Property(transfer => transfer.TransferDate)
            .HasColumnName("transfer_date")
            .HasColumnType("date")
            .IsRequired();

        builder.Property(transfer => transfer.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(transfer => transfer.UpdatedAtUtc)
            .HasColumnName("updated_at_utc")
            .HasColumnType("timestamp with time zone");

        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(transfer => transfer.SourceAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(transfer => transfer.TargetAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(transfer => transfer.Transactions)
            .WithOne()
            .HasForeignKey(transaction => transaction.TransferId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(transfer => transfer.Transactions)
            .HasField("_transactions")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(transfer => new
        {
            transfer.SourceAccountId,
            transfer.TransferDate
        })
        .HasDatabaseName(
            "ix_transfers_source_account_id_transfer_date");

        builder.HasIndex(transfer => new
        {
            transfer.TargetAccountId,
            transfer.TransferDate
        })
        .HasDatabaseName(
            "ix_transfers_target_account_id_transfer_date");
    }
}
