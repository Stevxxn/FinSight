
using FinSight.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinSight.Infrastructure.Persistence.Configurations;

public sealed class BudgetConfiguration
    : IEntityTypeConfiguration<Budget>
{
    public void Configure(
        EntityTypeBuilder<Budget> builder)
    {
        builder.ToTable("budgets", table =>
        {
            table.HasCheckConstraint(
                "ck_budgets_amount",
                "amount > 0");

            table.HasCheckConstraint(
                "ck_budgets_month",
                "month BETWEEN 1 AND 12");

            table.HasCheckConstraint(
                "ck_budgets_year",
                "year BETWEEN 1 AND 9999");

            table.HasCheckConstraint(
                "ck_budgets_finite_amounts",
                "amount <> 'NaN'::numeric");
        });

        builder.HasKey(budget => budget.Id);

        builder.Property(budget => budget.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(budget => budget.CategoryId)
            .HasColumnName("category_id")
            .IsRequired();

        builder.Property(budget => budget.Amount)
            .HasColumnName("amount")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(budget => budget.Month)
            .HasColumnName("month")
            .IsRequired();

        builder.Property(budget => budget.Year)
            .HasColumnName("year")
            .IsRequired();

        builder.Property(budget => budget.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(budget => budget.UpdatedAtUtc)
            .HasColumnName("updated_at_utc")
            .HasColumnType("timestamp with time zone");

        builder.HasOne<Category>()
            .WithMany()
            .HasForeignKey(budget => budget.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(budget => new
        {
            budget.CategoryId,
            budget.Year,
            budget.Month
        })
        .IsUnique()
        .HasDatabaseName(
            "ux_budgets_category_id_year_month");
    }
}
