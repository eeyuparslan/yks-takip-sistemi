namespace BusinessLayer.Services;

// Sunucu saat dilimi ne olursa olsun "bugün"ü Türkiye saatine göre hesaplar.
public static class Clock
{
    private static readonly TimeZoneInfo Tz = Resolve();

    private static TimeZoneInfo Resolve()
    {
        foreach (var id in new[] { "Europe/Istanbul", "Turkey Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch { }
        }
        return TimeZoneInfo.Local;
    }

    public static DateTime Now => TimeZoneInfo.ConvertTime(DateTime.UtcNow, Tz);
    public static DateOnly Today => DateOnly.FromDateTime(Now);

    // Veritabanında UTC saklanan zamanı Türkiye saatine çevirir (ekranda göstermek için).
    public static DateTime FromUtc(DateTime utc) =>
        TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Tz);
}
