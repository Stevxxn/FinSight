
using FinSight.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinSight.Infrastructure.Persistence.Configurations;

public sealed class InvoiceItemConfiguration
    : IEntityTypeConfiguration<InvoiceItem>
{
    public void Configure(
        EntityTypeBuilder<InvoiceItem> builder)
    {
        builder.ToTable("invoice_items", table =>
        {
            table.HasCheckConstraint(
                "ck_invoice_items_description",
                "length(btrim(description)) > 0");

            table.HasCheckConstraint(
                "ck_invoice_items_quantity",
                "quantity > 0");

            table.HasCheckConstraint(
                "ck_invoice_items_unit_price",
                "unit_price >= 0");

            table.HasCheckConstraint(
                "ck_invoice_items_amounts",
                """
                discount >= 0
                AND tax_amount >= 0
                AND subtotal >= 0
                AND total >= 0
                """);

            table.HasCheckConstraint(
                "ck_invoice_items_subtotal",
                """
                subtotal =
                    round(quantity * unit_price, 2) - discount
                """);

            table.HasCheckConstraint(
                "ck_invoice_items_total",
                "total = subtotal + tax_amount");

            table.HasCheckConstraint(
                "ck_invoice_items_finite_amounts",
                """
                quantity <> 'NaN'::numeric
                AND unit_price <> 'NaN'::numeric
                AND discount <> 'NaN'::numeric
                AND tax_amount <> 'NaN'::numeric
                AND subtotal <> 'NaN'::numeric
                AND total <> 'NaN'::numeric
                """);
        });

        builder.HasKey(item => item.Id);

        builder.Property(item => item.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(item => item.InvoiceId)
            .HasColumnName("invoice_id")
            .IsRequired();

        builder.Property(item => item.Description)
            .HasColumnName("description")
            .HasMaxLength(300)
            .IsRequired();

        builder.Property(item => item.Quantity)
            .HasColumnName("quantity")
            .HasPrecision(18, 6)
            .IsRequired();

        builder.Property(item => item.UnitPrice)
            .HasColumnName("unit_price")
            .HasPrecision(18, 6)
            .IsRequired();

        builder.Property(item => item.Discount)
            .HasColumnName("discount")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(item => item.TaxAmount)
            .HasColumnName("tax_amount")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(item => item.Subtotal)
            .HasColumnName("subtotal")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(item => item.Total)
            .HasColumnName("total")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.HasIndex(item => item.InvoiceId)
            .HasDatabaseName("ix_invoice_items_invoice_id");
    }
}
