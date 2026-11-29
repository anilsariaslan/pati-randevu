namespace PatiRandevu.Services;

public sealed class ClinicClock(TimeProvider time)
{
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
    public DateTime Now => TimeZoneInfo.ConvertTime(time.GetUtcNow(), Istanbul).DateTime;
    public DateOnly Today => DateOnly.FromDateTime(Now);
}
