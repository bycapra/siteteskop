using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Siteteskop.Modules.WorkTasks.Domain;
using Siteteskop.Shared.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Files;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.WorkTasks.Application;

/// <summary>İşaretleme (yapıldı/atlandı), geri alma, ekler ve Bugün / Geçmiş / Özet okumaları.</summary>
public sealed class WorkTaskRecordService(AppDbContext db, ITenantContext tenant, WorkTaskService tasks, IFileStorage files)
{
    public const int MaxAttachments = 5;
    public const int MaxBackDays = 30;
    public const int MissedWindowDays = 7;
    public const int UpcomingOneOffDays = 7;
    private const int LockClass = 0x575453; // "WTS"

    private async Task<IDbContextTransaction> LockAsync(CancellationToken ct)
    {
        var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({LockClass}, {tasks.SiteId.GetHashCode()})", ct);
            return tx;
        }
        catch
        {
            await tx.DisposeAsync();
            throw;
        }
    }

    // ------------------------------------------------------------------ yazma

    public async Task<RecordDto> MarkAsync(Guid taskId, RecordRequest req, CancellationToken ct)
    {
        if (!tasks.CanMark)
            throw new ForbiddenException(tenant.Role == SiteRole.Accountant ? "Muhasebe rolü görevleri işaretleyemez." : "Bu işlem için yetkiniz yok.");
        if (req.Kind == WorkTaskRecordKind.Skipped)
        {
            if (!tasks.IsManagement) throw new ForbiddenException("Bir işi yalnızca site yöneticisi atlayabilir.");
            if (string.IsNullOrWhiteSpace(req.Note)) throw new AppValidationException("note", "Atlamak için not zorunludur.");
        }

        await using var tx = await LockAsync(ct);
        var d = (await tasks.LoadAsync(taskId, ct)).SingleOrDefault() ?? throw new NotFoundException("Görev bulunamadı.");
        if (!d.Task.IsActive) throw new ConflictException("Pasif görev işaretlenemez.");
        var today = SiteClock.Today();
        var occurrence = d.Task.Kind switch
        {
            WorkTaskKind.Calendar => CalendarOccurrence(d, req.Date ?? today, today),
            WorkTaskKind.Interval => Occurrences.NextInterval(d.Rules, d.RecordInfos, today)
                ?? throw new AppValidationException("date", "Bu tarihte yapılacak bir iş yok."),
            _ => d.Records.Count > 0 ? throw new ConflictException("Bu iş zaten işaretlenmiş.")
                : d.Rules.Count > 0 ? Occurrences.OneOff(d.Rules[^1], null, today)
                : throw new AppValidationException("date", "Bu tarihte yapılacak bir iş yok."),
        };

        // Aralık/tek seferlikte istemci gördüğü işin tarihini gönderir; tarih değiştiyse (başkası az önce işaretledi,
        // çift dokunuş) aynı iş zaten işaretlenmiştir.
        if (d.Task.Kind != WorkTaskKind.Calendar && req.Date is { } seen && seen != occurrence.Date)
            throw new ConflictException("Bu iş zaten işaretlenmiş.");

        var record = new WorkTaskRecord
        {
            TaskId = d.Task.Id, OccurrenceDate = occurrence.Date, Kind = req.Kind, DoneOn = today, ByUserId = tasks.UserId,
            Note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim(),
        };
        db.Add(record);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException("Bu iş zaten işaretlenmiş.");
        }
        await tx.CommitAsync(ct);
        return WorkTaskService.ToRecordDto(record, await tasks.PeopleAsync(ct));
    }

    private static Occurrence CalendarOccurrence(TaskData d, DateOnly date, DateOnly today)
    {
        if (date > today) throw new AppValidationException("date", "İleri bir tarih işaretlenemez.");
        if (date < today.AddDays(-MaxBackDays)) throw new AppValidationException("date", "En çok 30 gün öncesinin işi işaretlenebilir.");
        var o = Occurrences.Calendar(d.Rules, d.RecordInfos, date, date, today).SingleOrDefault()
            ?? throw new AppValidationException("date", "Bu tarihte yapılacak bir iş yok.");
        if (o.Record is not null) throw new ConflictException("Bu iş zaten işaretlenmiş.");
        return o;
    }

    private async Task<WorkTaskRecord> FindRecordAsync(Guid taskId, Guid recordId, bool tracked, CancellationToken ct)
    {
        var q = db.Set<WorkTaskRecord>().Include(r => r.Attachments).Where(r => r.Id == recordId && r.TaskId == taskId);
        if (!tracked) q = q.AsNoTracking();
        return await q.SingleOrDefaultAsync(ct) ?? throw new NotFoundException("Kayıt bulunamadı.");
    }

    /// <summary>Geri alma: işaretleyen kişi aynı gün (Türkiye saati), site yöneticisi her zaman.</summary>
    public async Task UndoAsync(Guid taskId, Guid recordId, CancellationToken ct)
    {
        var record = await FindRecordAsync(taskId, recordId, tracked: true, ct);
        if (!tasks.IsManagement && !(record.ByUserId == tasks.UserId && record.DoneOn == SiteClock.Today()))
            throw new ForbiddenException("Kaydı yalnızca işaretleyen kişi aynı gün geri alabilir.");
        foreach (var a in record.Attachments) db.Remove(a);
        db.Remove(record);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<AttachmentDto>> AddAttachmentsAsync(Guid taskId, Guid recordId, IFormFileCollection upload, CancellationToken ct)
    {
        if (!tasks.CanMark) throw new ForbiddenException("Bu kayda dosya ekleyemezsiniz.");
        var prepared = UploadRules.Prepare(upload);
        await using var tx = await LockAsync(ct); // sınır, paralel yüklemelerde de aşılmasın
        var record = await FindRecordAsync(taskId, recordId, tracked: false, ct);
        if (record.Attachments.Count + prepared.Count > MaxAttachments)
            throw new AppValidationException("files", $"Bir kayda en fazla {MaxAttachments} dosya eklenebilir.");

        var saved = new List<WorkTaskAttachment>();
        try
        {
            foreach (var (file, name, type) in prepared)
            {
                await using var stream = file.OpenReadStream();
                var key = await files.SaveAsync(record.SiteId, stream, ct);
                var att = new WorkTaskAttachment { RecordId = record.Id, FileName = name, ContentType = type, Size = file.Length, StorageKey = key };
                saved.Add(att);
                db.Add(att);
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch
        {
            foreach (var att in saved) await files.DeleteAsync(att.StorageKey, CancellationToken.None);
            throw;
        }
        return saved.Select(a => new AttachmentDto(a.Id, a.FileName, a.ContentType, a.Size)).ToList();
    }

    public async Task<(Stream Content, string ContentType, string FileName)> OpenAttachmentAsync(
        Guid taskId, Guid recordId, Guid attachmentId, CancellationToken ct)
    {
        var record = await FindRecordAsync(taskId, recordId, tracked: false, ct);
        var att = record.Attachments.SingleOrDefault(a => a.Id == attachmentId) ?? throw new NotFoundException("Dosya bulunamadı.");
        var stream = await files.OpenReadAsync(att.StorageKey, ct) ?? throw new NotFoundException("Dosya bulunamadı.");
        return (stream, att.ContentType, att.FileName);
    }

    /// <summary>Eki yükleyen kişi ya da site yöneticisi kaldırabilir.</summary>
    public async Task DeleteAttachmentAsync(Guid taskId, Guid recordId, Guid attachmentId, CancellationToken ct)
    {
        await FindRecordAsync(taskId, recordId, tracked: false, ct);
        var att = await db.Set<WorkTaskAttachment>().SingleOrDefaultAsync(a => a.Id == attachmentId && a.RecordId == recordId, ct)
            ?? throw new NotFoundException("Dosya bulunamadı.");
        if (att.CreatedBy != tasks.UserId && !tasks.IsManagement)
            throw new ForbiddenException("Yalnızca kendi eklediğiniz dosyayı kaldırabilirsiniz.");
        db.Remove(att);
        await db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------------ okuma

    /// <summary>Bugün listesindeki işler: bugünün işleri, son 7 günün kaçırılanları, gecikmişler, yakın tek seferlikler.</summary>
    private static IEnumerable<Occurrence> TodayOccurrences(TaskData d, DateOnly today)
    {
        var doneToday = d.RecordInfos.Where(r => r.DoneOn == today).Select(r => r.OccurrenceDate).ToHashSet();
        switch (d.Task.Kind)
        {
            case WorkTaskKind.Calendar:
                return Occurrences.Calendar(d.Rules, d.RecordInfos, today.AddDays(-MissedWindowDays), today, today)
                    .Where(o => o.Date == today || o.Status == OccurrenceStatus.Missed || doneToday.Contains(o.Date));
            default:
                var horizon = d.Task.Kind == WorkTaskKind.OneOff ? today.AddDays(UpcomingOneOffDays) : today;
                return WorkTaskService.OccurrencesOf(d, today.AddDays(-366), horizon, today)
                    .Where(o => o.Record is null ? o.Date <= horizon : doneToday.Contains(o.Date));
        }
    }

    private static bool IsOpen(OccurrenceStatus s) => s is OccurrenceStatus.Pending or OccurrenceStatus.Overdue or OccurrenceStatus.Missed;

    private static int Rank(OccurrenceStatus s) => s switch
    {
        OccurrenceStatus.Missed or OccurrenceStatus.Overdue => 0,
        OccurrenceStatus.Pending => 1,
        _ => 2,
    };

    /// <summary>Bugün ekranının baktığı en eski tarih (kaçırılanlar son 7 gün; haftanın başı da bu aralıkta).</summary>
    private static DateOnly LookBack(DateOnly today) => today.AddDays(-7);

    private async Task<(List<TaskData> Data, WorkTaskService.People People)> LoadTodayAsync(CancellationToken ct) =>
        (await tasks.LoadAsync(null, ct, LookBack(SiteClock.Today())), await tasks.PeopleAsync(ct));

    private List<(TaskData Data, Occurrence Occ)> TodayRows(List<TaskData> data, WorkTaskService.People people, bool mine)
    {
        var today = SiteClock.Today();
        var me = tasks.UserId;
        return data
            .SelectMany(d => TodayOccurrences(d, today).Select(o => (Data: d, Occ: o)))
            .Where(x => !mine || people.Effective(x.Occ.AssigneeUserId) is not { } a || a == me)
            .OrderBy(x => Rank(x.Occ.Status)).ThenBy(x => x.Occ.Date).ThenBy(x => x.Data.Task.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<TodayDto> TodayAsync(bool mine, CancellationToken ct)
    {
        var today = SiteClock.Today();
        var (data, people) = await LoadTodayAsync(ct);
        var rows = TodayRows(data, people, mine);
        return new TodayDto(today, rows.Select(x => tasks.ToDto(x.Data, x.Occ, people, today)).ToList());
    }

    public async Task<WorkTaskSummaryDto> SummaryAsync(CancellationToken ct)
    {
        var today = SiteClock.Today();
        var (data, people) = await LoadTodayAsync(ct);
        var all = TodayRows(data, people, mine: false);
        var mine = TodayRows(data, people, mine: true);
        // Bugünün işleri: tarihi bugün olanlar. Gecikmiş ve kaçırılanlar ayrı sayılır.
        var todays = all.Where(x => x.Occ.Date == today).ToList();
        var monday = today.AddDays(-(Occurrences.IsoDay(today) - 1));
        var missedWeek = data.Where(d => d.Task.Kind == WorkTaskKind.Calendar)
            .Sum(d => monday < today ? Occurrences.Calendar(d.Rules, d.RecordInfos, monday, today.AddDays(-1), today)
                .Count(o => o.Status == OccurrenceStatus.Missed) : 0);
        return new WorkTaskSummaryDto(
            todays.Count,
            todays.Count(x => !IsOpen(x.Occ.Status)),
            missedWeek,
            all.Count(x => x.Occ.Status == OccurrenceStatus.Overdue),
            mine.Count(x => x.Occ.Status == OccurrenceStatus.Overdue || (x.Occ.Status == OccurrenceStatus.Pending && x.Occ.Date <= today)));
    }

    public async Task<HistoryDto> HistoryAsync(HistoryQuery q, CancellationToken ct)
    {
        var today = SiteClock.Today();
        if (q.From is not { } from) throw new AppValidationException("from", "Başlangıç tarihi zorunludur.");
        if (q.To is not { } to) throw new AppValidationException("to", "Bitiş tarihi zorunludur.");
        if (from > to) throw new AppValidationException("from", "Başlangıç tarihi bitişten sonra olamaz.");
        if (from < to.AddYears(-1)) throw new AppValidationException("from", "Geçmiş en çok 1 yıllık aralık için gösterilir.");
        if (to > today) to = today;

        var people = await tasks.PeopleAsync(ct);
        var rows = (await tasks.LoadAsync(q.TaskId, ct, from))
            .SelectMany(d => WorkTaskService.OccurrencesOf(d, from, to, today).Select(o => (Data: d, Occ: o)))
            .Where(x => x.Occ.Status is not (OccurrenceStatus.Pending or OccurrenceStatus.Overdue))
            .Where(x => q.UserId is not { } u || people.AssigneeOf(x.Occ) == u || x.Occ.Record?.ByUserId == u)
            .ToList();
        var counts = new HistoryCounts(
            rows.Count(x => x.Occ.Status == OccurrenceStatus.Done),
            rows.Count(x => x.Occ.Status == OccurrenceStatus.Late),
            rows.Count(x => x.Occ.Status is OccurrenceStatus.Skipped or OccurrenceStatus.Cancelled),
            rows.Count(x => x.Occ.Status == OccurrenceStatus.Missed));
        var filtered = rows.Where(x => q.Status is null || x.Occ.Status == q.Status)
            .OrderByDescending(x => x.Occ.Date).ThenBy(x => x.Data.Task.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var page = new PageQuery(q.Page, q.PageSize);
        return new HistoryDto(
            filtered.Skip(page.Skip).Take(page.SafePageSize).Select(x => tasks.ToDto(x.Data, x.Occ, people, today)).ToList(),
            filtered.Count, page.SafePage, page.SafePageSize, counts);
    }
}
