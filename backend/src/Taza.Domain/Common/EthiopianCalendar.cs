namespace Taza.Domain.Common;

public readonly record struct EthDate(int Year, int Month, int Day);

public static class EthiopianCalendar
{
    private const int JulianDayNumberEpoch = 1723856;

    private static readonly string[] AmharicMonths =
    [
        "መስከረም",
        "ጥቅምት",
        "ኅዳር",
        "ታኅሣሥ",
        "ጥር",
        "የካቲት",
        "መጋቢት",
        "ሚያዝያ",
        "ግንቦት",
        "ሰኔ",
        "ሐምሌ",
        "ነሐሴ",
        "ጳጉሜ",
    ];

    private static readonly string[] EnglishMonths =
    [
        "Meskerem",
        "Tikimt",
        "Hidar",
        "Tahsas",
        "Tir",
        "Yekatit",
        "Megabit",
        "Miazia",
        "Ginbot",
        "Sene",
        "Hamle",
        "Nehase",
        "Pagume",
    ];

    public static bool IsLeapYear(int ethiopianYear) => ethiopianYear % 4 == 3;

    public static EthDate FromGregorian(DateOnly date)
    {
        var era = ToJulianDayNumber(date) - JulianDayNumberEpoch;
        var remainder = era % 1461;
        var dayOfCycle = (remainder % 365) + (365 * (remainder / 1460));
        var year = (4 * (era / 1461)) + (remainder / 365) - (remainder / 1460);
        var month = (dayOfCycle / 30) + 1;
        var day = (dayOfCycle % 30) + 1;
        return new EthDate(year, month, day);
    }

    public static Result<DateOnly> ToGregorian(EthDate date)
    {
        if (date.Year < 1
            || date.Month is < 1 or > 13
            || date.Day < 1
            || date.Day > MaxDay(date.Year, date.Month))
        {
            return Result.Failure<DateOnly>(new DomainError(
                "VALIDATION_FAILED",
                $"Invalid Ethiopian date {date.Year}-{date.Month}-{date.Day}."));
        }

        var julianDayNumber = JulianDayNumberEpoch
            + (365 * date.Year)
            + (date.Year / 4)
            + (30 * (date.Month - 1))
            + (date.Day - 1);

        return Result.Success(FromJulianDayNumber(julianDayNumber));
    }

    public static string Format(EthDate date, string language)
    {
        var months = string.Equals(language, "am", StringComparison.OrdinalIgnoreCase)
            ? AmharicMonths
            : EnglishMonths;
        var month = date.Month is >= 1 and <= 13
            ? months[date.Month - 1]
            : date.Month.ToString(System.Globalization.CultureInfo.InvariantCulture);

        return $"{month} {date.Day}, {date.Year}";
    }

    private static int MaxDay(int year, int month) => month == 13
        ? (IsLeapYear(year) ? 6 : 5)
        : 30;

    private static int ToJulianDayNumber(DateOnly date)
    {
        var a = (14 - date.Month) / 12;
        var y = date.Year + 4800 - a;
        var m = date.Month + (12 * a) - 3;

        return date.Day
            + ((153 * m + 2) / 5)
            + (365 * y)
            + (y / 4)
            - (y / 100)
            + (y / 400)
            - 32045;
    }

    private static DateOnly FromJulianDayNumber(int julianDayNumber)
    {
        var a = julianDayNumber + 32044;
        var b = ((4 * a) + 3) / 146097;
        var c = a - ((146097 * b) / 4);
        var d = ((4 * c) + 3) / 1461;
        var e = c - ((1461 * d) / 4);
        var m = ((5 * e) + 2) / 153;
        var day = e - (((153 * m) + 2) / 5) + 1;
        var month = m + 3 - (12 * (m / 10));
        var year = (100 * b) + d - 4800 + (m / 10);

        return new DateOnly(year, month, day);
    }
}
