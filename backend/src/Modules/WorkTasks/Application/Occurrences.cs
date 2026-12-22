using Siteteskop.Modules.WorkTasks.Domain;

namespace Siteteskop.Modules.WorkTasks.Application;

/// <summary>Kural sürümü: <see cref="ValidFrom"/> dahil, <see cref="ValidTo"/> hariç. Weekdays 1 = Pazartesi … 7 = Pazar.</summary>
public sealed record ScheduleRule(
    DateOnly ValidFrom, DateOnly? ValidTo, Guid? AssigneeUserId, ScheduleFrequency? Frequency,
    IReadOnlyList<int> Weekdays, int? MonthDay, int? IntervalDays, DateOnly? DueDate)
{
    public bool Covers(DateOnly date) => date >= ValidFrom && (ValidTo is null || date < ValidTo);
}

/// <summary>Saklanan kayıt (yapıldı/atlandı); <see cref="DoneOn"/> kaydın Türkiye saatiyle günü.</summary>
public sealed record RecordInfo(Guid Id, DateOnly OccurrenceDate, WorkTaskRecordKind Kind, DateOnly DoneOn, Guid ByUserId);

/// <summary>Hesaplanmış iş: tarih, o tarihteki atanan, durum ve varsa kaydı.</summary>
public sealed record Occurrence(DateOnly Date, Guid? AssigneeUserId, OccurrenceStatus Status, RecordInfo? Record, int DaysOverdue);

/// <summary>
/// İşleri kural sürümlerinden hesaplar; iş tarihleri saklanmaz, yalnızca kayıtlar saklanır. Tek kaynak: liste, geçmiş,
/// özet ve işaretleme kontrolü hep buradan geçer. Saf fonksiyonlar; "bugün" dışarıdan verilir (Türkiye saati).
/// </summary>
public static class Occurrences
{
    /// <summary>Tarih, takvime bağlı kurala uyuyor mu? Ayda olmayan gün (ör. 31) ayın son gününe düşer.</summary>
    public static bool Matches(ScheduleRule rule, DateOnly date) => rule.Frequency switch
    {
        ScheduleFrequency.Daily => true,
        ScheduleFrequency.Weekly => rule.Weekdays.Contains(IsoDay(date)),
        ScheduleFrequency.Monthly when rule.MonthDay is { } md =>
            date.Day == Math.Min(md, DateTime.DaysInMonth(date.Year, date.Month)),
        _ => false,
    };

    public static int IsoDay(DateOnly d) => d.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)d.DayOfWeek;

    /// <summary>Takvime bağlı görevin [from, to] aralığındaki işleri, tarih sıralı.</summary>
    public static IReadOnlyList<Occurrence> Calendar(
        IReadOnlyList<ScheduleRule> versions, IReadOnlyList<RecordInfo> records, DateOnly from, DateOnly to, DateOnly today)
    {
        var byDate = records.GroupBy(r => r.OccurrenceDate).ToDictionary(g => g.Key, g => g.First());
        var list = new List<Occurrence>();
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            var rule = versions.FirstOrDefault(v => v.Covers(d));
            if (rule is null || !Matches(rule, d)) continue;
            var rec = byDate.GetValueOrDefault(d);
            var status = rec switch
            {
                { Kind: WorkTaskRecordKind.Skipped } => OccurrenceStatus.Skipped,
                { } r => r.DoneOn > d ? OccurrenceStatus.Late : OccurrenceStatus.Done,
                null => d < today ? OccurrenceStatus.Missed : OccurrenceStatus.Pending,
            };
            list.Add(new Occurrence(d, rule.AssigneeUserId, status, rec, 0));
        }
        // Kuralın artık kapsamadığı bir günün kaydı (ör. işaretlendikten sonra aynı gün pasife alındı ya da günler
        // değişti) kaybolmaz: kaydın durumuyla listelenir.
        var listed = list.Select(o => o.Date).ToHashSet();
        foreach (var rec in byDate.Values.Where(r => r.OccurrenceDate >= from && r.OccurrenceDate <= to && !listed.Contains(r.OccurrenceDate)))
            list.Add(new Occurrence(rec.OccurrenceDate, versions.LastOrDefault(v => v.ValidFrom <= rec.OccurrenceDate)?.AssigneeUserId,
                StatusOf(rec), rec, 0));
        return list.OrderBy(o => o.Date).ToList();
    }

    /// <summary>Kaydı olan işin durumu.</summary>
    public static OccurrenceStatus StatusOf(RecordInfo r) =>
        r.Kind == WorkTaskRecordKind.Skipped ? OccurrenceStatus.Skipped
        : r.DoneOn > r.OccurrenceDate ? OccurrenceStatus.Late : OccurrenceStatus.Done;

    /// <summary>
    /// Aralığa bağlı görevin sıradaki işi: son kaydın günü + açık sürümün aralığı; kayıt yoksa açık sürümün başlangıcı.
    /// Açık sürüm yoksa (pasif ya da bitmiş görev) <c>null</c>.
    /// </summary>
    public static Occurrence? NextInterval(IReadOnlyList<ScheduleRule> versions, IReadOnlyList<RecordInfo> records, DateOnly today)
    {
        var open = versions.FirstOrDefault(v => v.ValidTo is null || v.ValidTo > today);
        if (open is null || open.IntervalDays is not { } n) return null;
        var due = records.Count == 0 ? open.ValidFrom : records.Max(r => r.DoneOn).AddDays(n);
        // Pasif dönemden sonra yeniden aktif edilen görevde (açık sürümden önceki gün hiçbir sürümün kapsamında değil)
        // sayım yeniden başlar: aradaki süre gecikme sayılmaz.
        var resumed = versions.Any(v => v != open && v.ValidFrom < open.ValidFrom)
            && !versions.Any(v => v.Covers(open.ValidFrom.AddDays(-1)));
        if (resumed && due < open.ValidFrom) due = open.ValidFrom;
        if (open.ValidTo is { } end && due >= end) return null;
        var overdue = due < today ? today.DayNumber - due.DayNumber : 0;
        return new Occurrence(due, open.AssigneeUserId, overdue > 0 ? OccurrenceStatus.Overdue : OccurrenceStatus.Pending, null, overdue);
    }

    /// <summary>Tek seferlik görevin işi (vade = <see cref="ScheduleRule.DueDate"/>).</summary>
    public static Occurrence OneOff(ScheduleRule rule, RecordInfo? record, DateOnly today)
    {
        var due = rule.DueDate ?? rule.ValidFrom;
        return record switch
        {
            { Kind: WorkTaskRecordKind.Skipped } => new(due, rule.AssigneeUserId, OccurrenceStatus.Cancelled, record, 0),
            { } r => new(due, rule.AssigneeUserId, r.DoneOn > due ? OccurrenceStatus.Late : OccurrenceStatus.Done, record, 0),
            null when due < today => new(due, rule.AssigneeUserId, OccurrenceStatus.Overdue, null, today.DayNumber - due.DayNumber),
            null => new(due, rule.AssigneeUserId, OccurrenceStatus.Pending, null, 0),
        };
    }
}
