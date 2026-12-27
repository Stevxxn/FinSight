
using FinSight.Domain.Entities;
using FinSight.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinSight.Infrastructure.Persistence.Configurations;

public sealed class InvoiceConfiguration
    : IEntityTypeConfiguration<Invoice>
{
    public void Configure(
        EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("invoices", table =>
        {
            table.HasCheckConstraint(
                "ck_invoices_status",
                "status IN (1, 2, 3, 4, 5, 6)");

            table.HasCheckConstraint(
                "ck_invoices_currency",
                "currency = 'USD'");

            table.HasCheckConstraint(
                "ck_invoices_file_hash",
                "file_hash ~ '^[0-9a-f]{64}$'");

            table.HasCheckConstraint(
                "ck_invoices_access_key",
                """
                access_key IS NULL
                OR access_key ~ '^[0-9]{49}$'
                """);

            table.HasCheckConstraint(
                "ck_invoices_amounts",
                """
                subtotal >= 0
                AND discount_total >= 0
                AND tax_total >= 0
                AND total >= 0
                """);

            table.HasCheckConstraint(
                "ck_invoices_total",
                "total = subtotal + tax_total");

            table.HasCheckConstraint(
                "ck_invoices_confirmation",
                """
                (
                    status = 4
                    AND transaction_id IS NOT NULL
                    AND supplier_name IS NOT NULL
                    AND length(btrim(supplier_name)) > 0
                    AND invoice_number IS NOT NULL
                    AND length(btrim(invoice_number)) > 0
                    AND issue_date IS NOT NULL
                    AND total > 0
                )
                OR
                (
                    status <> 4
                    AND transaction_id IS NULL
                )
                """);

            table.HasCheckConstraint(
                "ck_invoices_finite_amounts",
                """
                subtotal <> 'NaN'::numeric
                AND discount_total <> 'NaN'::numeric
                AND tax_total <> 'NaN'::numeric
                AND total <> 'NaN'::numeric
                """);
        });

        builder.HasKey(invoice => invoice.Id);

        builder.Property(invoice => invoice.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(invoice => invoice.UserId)
            .HasColumnName("user_id")
            .IsRequired();

        builder.Property(invoice => invoice.TransactionId)
            .HasColumnName("transaction_id");

        builder.Property(invoice => invoice.OriginalFileName)
            .HasColumnName("original_file_name")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(invoice => invoice.StorageKey)
            .HasColumnName("storage_key")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(invoice => invoice.FileHash)
            .HasColumnName("file_hash")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(invoice => invoice.SupplierName)
            .HasColumnName("supplier_name")
            .HasMaxLength(200);

        builder.Property(invoice => invoice.SupplierTaxId)
            .HasColumnName("supplier_tax_id")
            .HasMaxLength(30);

        builder.Property(invoice => invoice.InvoiceNumber)
            .HasColumnName("invoice_number")
            .HasMaxLength(50);

        builder.Property(invoice => invoice.AccessKey)
            .HasColumnName("access_key")
            .HasMaxLength(49);

        builder.Property(invoice => invoice.IssueDate)
            .HasColumnName("issue_date")
            .HasColumnType("date");

        builder.Property(invoice => invoice.Currency)
            .HasColumnName("currency")
            .HasMaxLength(3)
            .IsRequired();

        builder.Property(invoice => invoice.Subtotal)
            .HasColumnName("subtotal")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(invoice => invoice.DiscountTotal)
            .HasColumnName("discount_total")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(invoice => invoice.TaxTotal)
            .HasColumnName("tax_total")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(invoice => invoice.Total)
            .HasColumnName("total")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(invoice => invoice.Status)
            .HasColumnName("status")
            .HasConversion<int>()
            .IsRequired();

        builder.Property(invoice => invoice.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(invoice => invoice.UpdatedAtUtc)
            .HasColumnName("updated_at_utc")
            .HasColumnType("timestamp with time zone");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(invoice => invoice.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Transaction>()
            .WithOne()
            .HasForeignKey<Invoice>(
                invoice => invoice.TransactionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(invoice => invoice.Items)
            .WithOne()
            .HasForeignKey(item => item.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(invoice => invoice.Items)
            .HasField("_items")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(invoice => new
        {
            invoice.UserId,
            invoice.FileHash
        })
        .IsUnique()
        .HasDatabaseName("ux_invoices_user_id_file_hash");

        builder.HasIndex(invoice => new
        {
            invoice.UserId,
            invoice.AccessKey
        })
        .IsUnique()
        .HasFilter("access_key IS NOT NULL")
        .HasDatabaseName("ux_invoices_user_id_access_key");

        builder.HasIndex(invoice => invoice.TransactionId)
            .IsUnique()
            .HasFilter("transaction_id IS NOT NULL")
            .HasDatabaseName("ux_invoices_transaction_id");

        builder.HasIndex(invoice => new
        {
            invoice.UserId,
            invoice.Status
        })
        .HasDatabaseName("ix_invoices_user_id_status");

        builder.HasIndex(invoice => new
        {
            invoice.UserId,
            invoice.IssueDate
        })
        .HasDatabaseName("ix_invoices_user_id_issue_date");
    }
}
