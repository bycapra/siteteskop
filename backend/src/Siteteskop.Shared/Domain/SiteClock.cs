namespace Siteteskop.Shared.Domain;

/// <summary>Site işlemlerinde "bugün": Türkiye sabit UTC+3.</summary>
public static class SiteClock
{
    public static DateOnly Today() => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(3)).DateTime);
}
