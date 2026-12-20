using Siteteskop.Shared.Errors;

namespace Siteteskop.Shared.Domain;

/// <summary>Site işlemlerinde "bugün": Türkiye sabit UTC+3.</summary>
public static class SiteClock
{
    public static DateOnly Today() => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(3)).DateTime);

    /// <summary>En fazla kaç aylık özet istenebilir (genel bakış grafikleri).</summary>
    public const int MaxMonths = 24;

    /// <summary>
    /// Bu ay dahil son <paramref name="months"/> ayın ilk günleri (eskiden yeniye). Geçersiz sayıda 400 (<c>months</c>).
    /// </summary>
    public static IReadOnlyList<DateOnly> LastMonths(int months)
    {
        if (months is < 1 or > MaxMonths)
            throw new AppValidationException("months", $"Ay sayısı 1 ile {MaxMonths} arasında olmalıdır.");
        var today = Today();
        var current = new DateOnly(today.Year, today.Month, 1);
        return Enumerable.Range(0, months).Select(i => current.AddMonths(i - months + 1)).ToList();
    }
}
