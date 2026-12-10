namespace Taza.Domain.Common;

public static class TimeProviderExtensions
{
    private const string AddisAbabaIanaId = "Africa/Addis_Ababa";
    private const string AddisAbabaWindowsId = "E. Africa Standard Time";

    public static DateOnly GetAddisAbabaToday(this TimeProvider timeProvider)
    {
        var timeZone = TimeZoneInfo.TryFindSystemTimeZoneById(AddisAbabaIanaId, out var iana)
            ? iana
            : TimeZoneInfo.FindSystemTimeZoneById(AddisAbabaWindowsId);

        return DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), timeZone).DateTime);
    }
}
