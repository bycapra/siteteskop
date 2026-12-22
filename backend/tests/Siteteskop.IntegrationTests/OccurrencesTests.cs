using Siteteskop.Modules.WorkTasks.Application;
using Siteteskop.Modules.WorkTasks.Domain;

namespace Siteteskop.IntegrationTests;

/// <summary>Görev işlerinin kuraldan hesaplanması (veritabanı yok).</summary>
public class OccurrencesTests
{
    private static readonly DateOnly Today = new(2027, 3, 10); // Çarşamba
    private static DateOnly D(int month, int day) => new(2027, month, day);

    private static ScheduleRule Weekly(DateOnly from, DateOnly? to, params int[] days) =>
        new(from, to, null, ScheduleFrequency.Weekly, days, null, null, null);

    private static ScheduleRule Interval(DateOnly from, DateOnly? to, int n, Guid? assignee = null) =>
        new(from, to, assignee, null, [], null, n, null);

    private static RecordInfo Rec(DateOnly occ, WorkTaskRecordKind kind, DateOnly doneOn) =>
        new(Guid.NewGuid(), occ, kind, doneOn, Guid.NewGuid());

    [Fact]
    public void Weekly_mon_thu_statuses()
    {
        var v = Weekly(D(3, 1), null, 1, 4);
        var records = new[]
        {
            Rec(D(3, 1), WorkTaskRecordKind.Done, D(3, 1)),
            Rec(D(3, 4), WorkTaskRecordKind.Done, D(3, 5)),
            Rec(D(3, 8), WorkTaskRecordKind.Skipped, D(3, 8)),
        };
        var list = Occurrences.Calendar([v], records, D(3, 1), Today, Today);
        Assert.Equal([D(3, 1), D(3, 4), D(3, 8)], list.Select(o => o.Date));
        Assert.Equal([OccurrenceStatus.Done, OccurrenceStatus.Late, OccurrenceStatus.Skipped], list.Select(o => o.Status));

        var missed = Occurrences.Calendar([v], records[..2], D(3, 1), Today, Today);
        Assert.Equal(OccurrenceStatus.Missed, missed[2].Status);
    }

    [Fact]
    public void Daily_today_is_pending()
    {
        var v = new ScheduleRule(D(3, 1), null, null, ScheduleFrequency.Daily, [], null, null, null);
        var list = Occurrences.Calendar([v], [], D(3, 9), Today, Today);
        Assert.Equal([OccurrenceStatus.Missed, OccurrenceStatus.Pending], list.Select(o => o.Status));
    }

    [Fact]
    public void Monthly_31_falls_on_last_day()
    {
        var v = new ScheduleRule(new DateOnly(2027, 1, 1), null, null, ScheduleFrequency.Monthly, [], 31, null, null);
        var list = Occurrences.Calendar([v], [], new DateOnly(2027, 1, 1), new DateOnly(2027, 4, 30), new DateOnly(2027, 5, 1));
        Assert.Equal([D(1, 31), D(2, 28), D(3, 31), D(4, 30)], list.Select(o => o.Date));
    }

    [Fact]
    public void Version_change_keeps_past()
    {
        var v1 = Weekly(D(3, 1), D(3, 8), 1);
        var v2 = Weekly(D(3, 8), null, 3);
        var list = Occurrences.Calendar([v1, v2], [], D(3, 1), Today, Today);
        Assert.Equal([D(3, 1), D(3, 10)], list.Select(o => o.Date));
        Assert.Equal([OccurrenceStatus.Missed, OccurrenceStatus.Pending], list.Select(o => o.Status));
    }

    [Fact]
    public void Assignee_comes_from_version()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var v1 = new ScheduleRule(D(3, 1), D(3, 5), a, ScheduleFrequency.Daily, [], null, null, null);
        var v2 = new ScheduleRule(D(3, 5), null, b, ScheduleFrequency.Daily, [], null, null, null);
        var list = Occurrences.Calendar([v1, v2], [], D(3, 3), D(3, 6), Today);
        Assert.Equal([a, a, b, b], list.Select(o => o.AssigneeUserId));
    }

    [Fact]
    public void Interval_next_due()
    {
        var v = Interval(D(3, 1), null, 7);
        var none = Occurrences.NextInterval([v], [], Today)!;
        Assert.Equal(D(3, 1), none.Date);
        Assert.Equal(OccurrenceStatus.Overdue, none.Status);
        Assert.Equal(9, none.DaysOverdue);

        var done = Occurrences.NextInterval([v], [Rec(D(3, 1), WorkTaskRecordKind.Done, D(3, 5))], Today)!;
        Assert.Equal(D(3, 12), done.Date);
        Assert.Equal(OccurrenceStatus.Pending, done.Status);
        Assert.Equal(0, done.DaysOverdue);

        var skipped = Occurrences.NextInterval([v], [Rec(D(3, 1), WorkTaskRecordKind.Skipped, D(3, 6))], Today)!;
        Assert.Equal(D(3, 13), skipped.Date);

        Assert.Null(Occurrences.NextInterval([Interval(D(3, 1), D(3, 9), 7)], [], Today));
    }

    [Fact]
    public void Interval_change_uses_last_record()
    {
        var v1 = Interval(D(3, 1), D(3, 8), 7);
        var v2 = Interval(D(3, 8), null, 3);
        var next = Occurrences.NextInterval([v1, v2], [Rec(D(3, 1), WorkTaskRecordKind.Done, D(3, 2))], Today)!;
        Assert.Equal(D(3, 5), next.Date);
        Assert.Equal(OccurrenceStatus.Overdue, next.Status);
        Assert.Equal(5, next.DaysOverdue);
    }

    [Fact]
    public void OneOff_statuses()
    {
        ScheduleRule Due(DateOnly d) => new(D(3, 1), null, null, null, [], null, null, d);
        Assert.Equal(OccurrenceStatus.Pending, Occurrences.OneOff(Due(D(3, 12)), null, Today).Status);
        var overdue = Occurrences.OneOff(Due(D(3, 8)), null, Today);
        Assert.Equal(OccurrenceStatus.Overdue, overdue.Status);
        Assert.Equal(2, overdue.DaysOverdue);
        Assert.Equal(OccurrenceStatus.Done,
            Occurrences.OneOff(Due(D(3, 12)), Rec(D(3, 12), WorkTaskRecordKind.Done, D(3, 9)), Today).Status);
        Assert.Equal(OccurrenceStatus.Late,
            Occurrences.OneOff(Due(D(3, 8)), Rec(D(3, 8), WorkTaskRecordKind.Done, D(3, 9)), Today).Status);
        Assert.Equal(OccurrenceStatus.Cancelled,
            Occurrences.OneOff(Due(D(3, 8)), Rec(D(3, 8), WorkTaskRecordKind.Skipped, D(3, 9)), Today).Status);
    }

    [Fact]
    public void Calendar_keeps_records_outside_rule()
    {
        // Bugün işaretlendi, sonra görev aynı gün pasife alındı (sürüm bugün kapandı): kayıt kaybolmamalı.
        var v = Weekly(D(3, 1), Today, 3);
        var list = Occurrences.Calendar([v], [Rec(Today, WorkTaskRecordKind.Done, Today)], D(3, 1), Today, Today);
        Assert.Equal([D(3, 3), Today], list.Select(o => o.Date));
        Assert.Equal([OccurrenceStatus.Missed, OccurrenceStatus.Done], list.Select(o => o.Status));
    }

    [Fact]
    public void Interval_reactivation_restarts()
    {
        // 7 günlük görev 01-05'te yapıldı, 01-10'da pasife alındı, 03-08'de yeniden aktif edildi: gecikme aradan sayılmaz.
        var v1 = Interval(D(1, 1), D(1, 10), 7);
        var v2 = Interval(D(3, 8), null, 7);
        var next = Occurrences.NextInterval([v1, v2], [Rec(D(1, 1), WorkTaskRecordKind.Done, D(1, 5))], Today)!;
        Assert.Equal(D(3, 8), next.Date);
        Assert.Equal(2, next.DaysOverdue);
    }
}
