
using FinSight.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinSight.Infrastructure.Persistence.Configurations;

public sealed class TransactionConfiguration
    : IEntityTypeConfiguration<Transaction>
{
    public void Configure(
        EntityTypeBuilder<Transaction> builder)
    {
        builder.ToTable("transactions", table =>
        {
            table.HasCheckConstraint(
                "ck_transactions_type",
                "type IN (1, 2, 3, 4)");

            table.HasCheckConstraint(
                "ck_transactions_amount",
                "amount > 0");

            table.HasCheckConstraint(
                "ck_transactions_description",
                "length(btrim(description)) > 0");

            table.HasCheckConstraint(
                "ck_transactions_relationships",
                """
                (
                    type IN (1, 2)
                    AND category_id IS NOT NULL
                    AND transfer_id IS NULL
                )
                OR
                (
                    type IN (3, 4)
                    AND category_id IS NULL
                    AND transfer_id IS NOT NULL
                )
                """);

                table.HasCheckConstraint(
                    "ck_transactions_finite_amounts",
                    "amount <> 'NaN'::numeric");
        });

        builder.HasKey(transaction => transaction.Id);

        builder.Property(transaction => transaction.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(transaction => transaction.AccountId)
            .HasColumnName("account_id")
            .IsRequired();

        builder.Property(transaction => transaction.CategoryId)
            .HasColumnName("category_id");

        builder.Property(transaction => transaction.TransferId)
            .HasColumnName("transfer_id");

        builder.Property(transaction => transaction.Type)
            .HasColumnName("type")
            .HasConversion<int>()
            .IsRequired();

        builder.Property(transaction => transaction.Amount)
            .HasColumnName("amount")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(transaction => transaction.Description)
            .HasColumnName("description")
            .HasMaxLength(250)
            .IsRequired();

        builder.Property(transaction => transaction.TransactionDate)
            .HasColumnName("transaction_date")
            .HasColumnType("date")
            .IsRequired();

        builder.Property(transaction => transaction.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(transaction => transaction.UpdatedAtUtc)
            .HasColumnName("updated_at_utc")
            .HasColumnType("timestamp with time zone");

        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(transaction => transaction.AccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Category>()
            .WithMany()
            .HasForeignKey(transaction => transaction.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(transaction => new
        {
            transaction.AccountId,
            transaction.TransactionDate
        })
        .HasDatabaseName(
            "ix_transactions_account_id_transaction_date");

        builder.HasIndex(transaction => new
        {
            transaction.CategoryId,
            transaction.TransactionDate
        })
        .HasDatabaseName(
            "ix_transactions_category_id_transaction_date");

        builder.HasIndex(transaction => new
        {
            transaction.TransferId,
            transaction.Type
        })
        .IsUnique()
        .HasFilter("transfer_id IS NOT NULL")
        .HasDatabaseName(
            "ux_transactions_transfer_id_type");
    }
}
