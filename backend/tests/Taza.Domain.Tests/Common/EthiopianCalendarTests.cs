using Shouldly;
using Taza.Domain.Common;

namespace Taza.Domain.Tests.Common;

[Trait("Phase", "P01")]
public sealed class EthiopianCalendarTests
{
    [Fact]
    public void FromGregorian_2025_09_11_IsMeskerem1_2018()
    {
        // UT-01-07
        EthiopianCalendar.FromGregorian(new DateOnly(2025, 9, 11)).ShouldBe(new EthDate(2018, 1, 1));
    }

    [Fact]
    public void FromGregorian_2023_09_12_IsMeskerem1_2016()
    {
        // UT-01-08
        EthiopianCalendar.FromGregorian(new DateOnly(2023, 9, 12)).ShouldBe(new EthDate(2016, 1, 1));
    }

    [Fact]
    public void FromGregorian_2023_09_11_IsPagume6_2015()
    {
        // UT-01-09
        EthiopianCalendar.FromGregorian(new DateOnly(2023, 9, 11)).ShouldBe(new EthDate(2015, 13, 6));
    }

    [Fact]
    public void FromGregorian_2025_09_10_IsPagume5_2017()
    {
        // UT-01-10
        EthiopianCalendar.FromGregorian(new DateOnly(2025, 9, 10)).ShouldBe(new EthDate(2017, 13, 5));
    }

    [Fact]
    public void FromGregorian_2026_11_28_IsHidar19_2019()
    {
        // UT-01-11
        EthiopianCalendar.FromGregorian(new DateOnly(2026, 11, 28)).ShouldBe(new EthDate(2019, 3, 19));
    }

    [Fact]
    public void RoundTrip_EveryDayFrom2020To2030_ReturnsSameDate()
    {
        // UT-01-12
        var date = new DateOnly(2020, 1, 1);
        var end = new DateOnly(2030, 12, 31);

        while (date <= end)
        {
            var result = EthiopianCalendar.ToGregorian(EthiopianCalendar.FromGregorian(date));

            result.IsSuccess.ShouldBeTrue($"Round trip failed for {date:yyyy-MM-dd}");
            result.Value.ShouldBe(date);
            date = date.AddDays(1);
        }
    }

    [Fact]
    public void ToGregorian_Pagume6InNonLeapYear_Fails()
    {
        // UT-01-13
        var result = EthiopianCalendar.ToGregorian(new EthDate(2017, 13, 6));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error!.Code.ShouldBe("VALIDATION_FAILED");
    }

    [Fact]
    public void Format_Hidar19_2019_Amharic_UsesExactMonthSpelling()
    {
        // Extra coverage: exact month spelling shared with VT-01-02
        EthiopianCalendar.Format(new EthDate(2019, 3, 19), "am").ShouldBe("ኅዳር 19, 2019");
        EthiopianCalendar.Format(new EthDate(2019, 3, 19), "en").ShouldBe("Hidar 19, 2019");
    }
}
