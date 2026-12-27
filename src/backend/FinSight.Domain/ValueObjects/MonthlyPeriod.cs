
using FinSight.Domain.Exceptions;

namespace FinSight.Domain.ValueObjects;

public sealed record MonthlyPeriod
{
    public int Month { get; }

    public int Year { get; }

    public MonthlyPeriod(int month, int year)
    {
        if (month is < 1 or > 12)
        {
            throw new DomainException(
                "Month must be between 1 and 12.");
        }

        if (year is < 1 or > 9999)
        {
            throw new DomainException(
                "Invalid year.");
        }

        Month = month;
        Year = year;
    }

    public DateOnly StartDate =>
        new(Year, Month, 1);

    public DateOnly EndDate =>
        new(
            Year,
            Month,
            DateTime.DaysInMonth(Year, Month));

    public bool Contains(DateOnly date)
    {
        return date >= StartDate
            && date <= EndDate;
    }

    public override string ToString()
    {
        return $"{Year:D4}-{Month:D2}";
    }
}
