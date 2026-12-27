
using FinSight.Domain.Exceptions;
using FinSight.Domain.ValueObjects;
using Xunit;

namespace FinSight.Domain.Tests.ValueObjects;

public sealed class MonthlyPeriodTests
{
    [Fact]
    public void Constructor_ValidPeriod_CreatesPeriod()
    {
        var period = new MonthlyPeriod(1, 2027);

        Assert.Equal(1, period.Month);
        Assert.Equal(2027, period.Year);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    [InlineData(-1)]
    public void Constructor_InvalidMonth_ThrowsException(int month)
    {
        Assert.Throws<DomainException>(
            () => new MonthlyPeriod(month, 2027));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10000)]
    public void Constructor_InvalidYear_ThrowsException(int year)
    {
        Assert.Throws<DomainException>(
            () => new MonthlyPeriod(1, year));
    }

    [Fact]
    public void StartDate_ReturnsFirstDayOfMonth()
    {
        var period = new MonthlyPeriod(1, 2027);

        Assert.Equal(
            new DateOnly(2027, 1, 1),
            period.StartDate);
    }

    [Theory]
    [InlineData(2027, 28)]
    [InlineData(2028, 29)]
    [InlineData(2100, 28)]
    [InlineData(2000, 29)]
    public void EndDate_February_ReturnsCorrectDay(
        int year,
        int expectedDay)
    {
        var period = new MonthlyPeriod(2, year);

        Assert.Equal(expectedDay, period.EndDate.Day);
    }

    [Fact]
    public void Contains_DateInsidePeriod_ReturnsTrue()
    {
        var period = new MonthlyPeriod(1, 2027);

        Assert.True(
            period.Contains(new DateOnly(2027, 1, 15)));
    }

    [Fact]
    public void Contains_DateOutsidePeriod_ReturnsFalse()
    {
        var period = new MonthlyPeriod(1, 2027);

        Assert.False(
            period.Contains(new DateOnly(2027, 2, 1)));
    }

    [Fact]
    public void Contains_BoundaryDates_ReturnsTrue()
    {
        var period = new MonthlyPeriod(1, 2027);

        Assert.True(period.Contains(period.StartDate));
        Assert.True(period.Contains(period.EndDate));
    }

    [Fact]
    public void ToString_ReturnsFormattedPeriod()
    {
        var period = new MonthlyPeriod(1, 2027);

        Assert.Equal("2027-01", period.ToString());
    }

    [Fact]
    public void Equality_SamePeriod_ReturnsTrue()
    {
        var first = new MonthlyPeriod(1, 2027);
        var second = new MonthlyPeriod(1, 2027);

        Assert.Equal(first, second);
    }
}
