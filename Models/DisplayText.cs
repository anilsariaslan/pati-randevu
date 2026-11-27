using System.Globalization;

namespace PatiRandevu.Models;

public static class DisplayText
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static string Day(DayOfWeek day) => Turkish.DateTimeFormat.GetDayName(day);
    public static string Money(int kurus) => (kurus / 100m).ToString("N2", Turkish) + " ₺";

    public static string Status(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Pending => "Bekliyor",
        AppointmentStatus.Approved => "Onaylandı",
        AppointmentStatus.Rejected => "Reddedildi",
        AppointmentStatus.Completed => "Tamamlandı",
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };
}
