using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.WorkTasks.Domain;
using Siteteskop.Shared.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.WorkTasks.Application;

/// <summary>Bir görevin yüklenmiş hali: sürümler (sıralı), kurala çevrilmiş sürümler (bitiş tarihi uygulanmış) ve kayıtlar.</summary>
public sealed record TaskData(WorkTask Task, IReadOnlyList<WorkTaskSchedule> Versions, IReadOnlyList<ScheduleRule> Rules,
    IReadOnlyList<WorkTaskRecord> Records)
{
    public IReadOnlyList<RecordInfo> RecordInfos { get; } =
        Records.Select(r => new RecordInfo(r.Id, r.OccurrenceDate, r.Kind, r.DoneOn, r.ByUserId)).ToList();

    public WorkTaskSchedule Current => Versions[^1];
}

/// <summary>Görev tanımları (yönetici yazar; yönetim kadrosu okur) ve işlerin okunması için ortak yükleme/eşleme.</summary>
public sealed class WorkTaskService(AppDbContext db, ITenantContext tenant, ICurrentUser currentUser, ISiteMembershipResolver memberships)
{
    internal static readonly SiteRole[] AssignableRoles = [SiteRole.SiteManager, SiteRole.Staff];

    internal Guid SiteId => tenant.SiteId ?? throw new ForbiddenException();
    internal Guid UserId => currentUser.UserId ?? throw new UnauthorizedException();
    internal bool IsManagement => tenant.IsSuperAdmin || tenant.Role == SiteRole.SiteManager;
    internal bool CanMark => tenant.IsSuperAdmin || tenant.Role is SiteRole.SiteManager or SiteRole.Staff;

    // ------------------------------------------------------------------ yükleme ve eşleme

    /// <summary>
    /// Sitenin görevlerini (ya da tek görevi) sürümleri ve kayıtlarıyla yükler. <paramref name="since"/> verilirse takvim
    /// görevlerinin yalnız o tarihten sonraki kayıtları gelir (aralık/tek seferlik görevler son kayda baktığı için hepsi gelir).
    /// </summary>
    internal async Task<List<TaskData>> LoadAsync(Guid? taskId, CancellationToken ct, DateOnly? since = null)
    {
        var tasks = await db.Set<WorkTask>().AsNoTracking().Include(t => t.Schedules)
            .Where(t => taskId == null || t.Id == taskId).ToListAsync(ct);
        var ids = tasks.Select(t => t.Id).ToList();
        var calendarIds = since is null ? [] : tasks.Where(t => t.Kind == WorkTaskKind.Calendar).Select(t => t.Id).ToList();
        var records = (await db.Set<WorkTaskRecord>().AsNoTracking().Include(r => r.Attachments)
                .Where(r => ids.Contains(r.TaskId) && (since == null || r.OccurrenceDate >= since || !calendarIds.Contains(r.TaskId)))
                .ToListAsync(ct))
            .GroupBy(r => r.TaskId).ToDictionary(g => g.Key, g => g.OrderBy(r => r.OccurrenceDate).ToList());
        return tasks.Select(t =>
        {
            var versions = t.Schedules.OrderBy(s => s.ValidFrom).ThenBy(s => s.CreatedAt).ToList();
            return new TaskData(t, versions, ToRules(t, versions), records.GetValueOrDefault(t.Id) ?? []);
        }).ToList();
    }

    /// <summary>Sürümleri kurala çevirir; görevin bitiş tarihi (dahil) son günü sınırlar. Boş sürümler atlanır.</summary>
    internal static List<ScheduleRule> ToRules(WorkTask task, IEnumerable<WorkTaskSchedule> versions)
    {
        DateOnly? cap = task.EndDate?.AddDays(1);
        return versions.Select(v =>
            {
                var to = v.ValidTo;
                if (cap is { } c && (to is null || to > c)) to = c;
                return new ScheduleRule(v.ValidFrom, to, v.AssigneeUserId, v.Frequency, v.Weekdays, v.MonthDay, v.IntervalDays, v.DueDate);
            })
            .Where(r => r.ValidTo is null || r.ValidTo > r.ValidFrom)
            .ToList();
    }

    /// <summary>Sitenin üyeleri: ad sözlüğü ve atanabilir (aktif yönetici/görevli) kişiler.</summary>
    internal async Task<People> PeopleAsync(CancellationToken ct)
    {
        var members = await memberships.ListMembersAsync(SiteId, ct);
        var names = members.GroupBy(m => m.UserId).ToDictionary(g => g.Key, g => g.First().FullName);
        // İşaretleyen ya da eski atanan site üyesi olmayabilir (sistem yöneticisi ya da çıkarılmış üye): adı kullanıcı kaydından.
        var others = await db.Set<WorkTaskRecord>().Select(r => r.ByUserId)
            .Union(db.Set<WorkTaskSchedule>().Where(v => v.AssigneeUserId != null).Select(v => v.AssigneeUserId!.Value))
            .Join(db.Set<AppUser>(), id => id, u => u.Id, (_, u) => new { u.Id, u.FullName }).ToListAsync(ct);
        foreach (var u in others) names.TryAdd(u.Id, u.FullName);
        return new People(
            names,
            members.Where(m => m.IsActive && AssignableRoles.Contains(m.Role)).Select(m => m.UserId).ToHashSet());
    }

    internal sealed record People(IReadOnlyDictionary<Guid, string> Names, IReadOnlySet<Guid> Assignable)
    {
        public string Name(Guid id) => Names.GetValueOrDefault(id) ?? "Eski üye";

        /// <summary>Atanan kişi hâlâ atanabilir değilse iş atanmamış sayılır.</summary>
        public Guid? Effective(Guid? assignee) => assignee is { } a && Assignable.Contains(a) ? a : null;

        /// <summary>Açık işte etkin atanan; geçmişte kalmış işte o günkü atanan (sonradan ayrılmış olsa da).</summary>
        public Guid? AssigneeOf(Occurrence o) =>
            o.Status is OccurrenceStatus.Pending or OccurrenceStatus.Overdue ? Effective(o.AssigneeUserId) : o.AssigneeUserId;
    }

    internal OccurrenceDto ToDto(TaskData d, Occurrence o, People people, DateOnly today)
    {
        var assignee = people.AssigneeOf(o);
        var rec = o.Record is { } info ? d.Records.First(r => r.Id == info.Id) : null;
        return new OccurrenceDto(d.Task.Id, d.Task.Title, d.Task.Location, d.Task.Kind, o.Date, o.Status, o.DaysOverdue,
            assignee, assignee is { } a ? people.Name(a) : null,
            rec is null ? null : ToRecordDto(rec, people),
            rec is not null && (IsManagement || (rec.ByUserId == currentUser.UserId && rec.DoneOn == today)));
    }

    internal static RecordDto ToRecordDto(WorkTaskRecord r, People people) =>
        new(r.Id, r.OccurrenceDate, r.Kind, r.DoneOn, r.ByUserId, people.Name(r.ByUserId), r.Note,
            r.Attachments.OrderBy(a => a.CreatedAt).Select(a => new AttachmentDto(a.Id, a.FileName, a.ContentType, a.Size)).ToList());

    /// <summary>Görevin [from, to] aralığındaki işleri (aralık/tek seferlikte kayıtlar + açık iş).</summary>
    internal static IReadOnlyList<Occurrence> OccurrencesOf(TaskData d, DateOnly from, DateOnly to, DateOnly today)
    {
        switch (d.Task.Kind)
        {
            case WorkTaskKind.Calendar:
                return Occurrences.Calendar(d.Rules, d.RecordInfos, from, to, today);
            case WorkTaskKind.OneOff:
                var c = d.Current;
                var rule = d.Rules.Count > 0 ? d.Rules[^1]
                    : new ScheduleRule(c.ValidFrom, c.ValidTo, c.AssigneeUserId, null, [], null, null, c.DueDate);
                var one = Occurrences.OneOff(rule, d.RecordInfos.FirstOrDefault(), today);
                if (one.Record is null && !d.Task.IsActive) return [];
                return one.Date >= from && one.Date <= to ? [one] : [];
            default:
                var list = d.RecordInfos.Where(r => r.OccurrenceDate >= from && r.OccurrenceDate <= to)
                    .Select(r => new Occurrence(r.OccurrenceDate, d.Rules.FirstOrDefault(v => v.Covers(r.OccurrenceDate))?.AssigneeUserId,
                        Occurrences.StatusOf(r), r, 0))
                    .ToList();
                if (d.Task.IsActive && Occurrences.NextInterval(d.Rules, d.RecordInfos, today) is { } next
                    && next.Date >= from && next.Date <= to)
                    list.Add(next);
                return list.OrderBy(o => o.Date).ToList();
        }
    }

    /// <summary>Sıradaki bekleyen (ya da gecikmiş) iş; yoksa null.</summary>
    internal static Occurrence? Next(TaskData d, DateOnly today)
    {
        if (!d.Task.IsActive) return null;
        return d.Task.Kind switch
        {
            WorkTaskKind.Calendar => Occurrences.Calendar(d.Rules, d.RecordInfos, today, today.AddDays(62), today)
                .FirstOrDefault(o => o.Status == OccurrenceStatus.Pending),
            WorkTaskKind.Interval => Occurrences.NextInterval(d.Rules, d.RecordInfos, today),
            _ => d.Rules.Count > 0 && d.RecordInfos.Count == 0 ? Occurrences.OneOff(d.Rules[^1], null, today) : null,
        };
    }

    private static ScheduleDto ToScheduleDto(WorkTaskSchedule s) =>
        new(s.ValidFrom, s.ValidTo, s.AssigneeUserId, s.Frequency, s.Weekdays, s.MonthDay, s.IntervalDays, s.DueDate);

    private static WorkTaskDto ToTaskDto(TaskData d, People people, DateOnly today)
    {
        var next = Next(d, today);
        var assignee = people.Effective(d.Current.AssigneeUserId);
        return new WorkTaskDto(d.Task.Id, d.Task.Title, d.Task.Description, d.Task.Location, d.Task.Kind, d.Task.IsActive,
            d.Task.EndDate, ToScheduleDto(d.Current) with { AssigneeUserId = assignee }, assignee is { } a ? people.Name(a) : null, next?.Date, next?.Status,
            d.Records.Count > 0);
    }

    // ------------------------------------------------------------------ okuma

    public async Task<PagedResult<WorkTaskDto>> ListAsync(WorkTaskListQuery q, CancellationToken ct)
    {
        var today = SiteClock.Today();
        var people = await PeopleAsync(ct);
        var search = q.Search?.Trim();
        var all = (await LoadAsync(null, ct))
            .Where(d => q.Active is null || d.Task.IsActive == q.Active)
            .Where(d => q.Kind is null || d.Task.Kind == q.Kind)
            .Where(d => q.AssigneeUserId is null || people.Effective(d.Current.AssigneeUserId) == q.AssigneeUserId)
            .Where(d => string.IsNullOrEmpty(search)
                || d.Task.Title.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                || (d.Task.Location?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false))
            .OrderByDescending(d => d.Task.IsActive).ThenBy(d => d.Task.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var page = new PageQuery(q.Page, q.PageSize);
        return new PagedResult<WorkTaskDto>(
            all.Skip(page.Skip).Take(page.SafePageSize).Select(d => ToTaskDto(d, people, today)).ToList(),
            all.Count, page.SafePage, page.SafePageSize);
    }

    public async Task<WorkTaskDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var today = SiteClock.Today();
        var d = (await LoadAsync(id, ct)).SingleOrDefault() ?? throw new NotFoundException("Görev bulunamadı.");
        var people = await PeopleAsync(ct);
        var recent = OccurrencesOf(d, today.AddDays(-29), today.AddDays(d.Task.Kind == WorkTaskKind.Calendar ? 0 : 366), today)
            .OrderByDescending(o => o.Date).Select(o => ToDto(d, o, people, today)).ToList();
        return new WorkTaskDetailDto(ToTaskDto(d, people, today), d.Versions.Select(ToScheduleDto).ToList(), recent);
    }

    public async Task<IReadOnlyList<AssigneeDto>> AssigneesAsync(CancellationToken ct) =>
        (await memberships.ListMembersAsync(SiteId, ct))
            .Where(m => m.IsActive && AssignableRoles.Contains(m.Role))
            .OrderBy(m => m.FullName, StringComparer.CurrentCultureIgnoreCase)
            .Select(m => new AssigneeDto(m.UserId, m.FullName, m.Role))
            .ToList();

    // ------------------------------------------------------------------ yazma

    private async Task EnsureAssignableAsync(Guid? assignee, CancellationToken ct)
    {
        if (assignee is { } a && !(await PeopleAsync(ct)).Assignable.Contains(a))
            throw new AppValidationException("assigneeUserId", "Seçilen kişi bu sitenin aktif yöneticisi ya da görevlisi değil.");
    }

    private static void ApplyRule(WorkTaskSchedule s, WorkTaskRequest r)
    {
        s.AssigneeUserId = r.AssigneeUserId;
        s.Frequency = r.Kind == WorkTaskKind.Calendar ? r.Frequency : null;
        s.Weekdays = r.Kind == WorkTaskKind.Calendar && r.Frequency == ScheduleFrequency.Weekly
            ? r.Weekdays!.Distinct().Order().ToArray() : [];
        s.MonthDay = r.Kind == WorkTaskKind.Calendar && r.Frequency == ScheduleFrequency.Monthly ? r.MonthDay : null;
        s.IntervalDays = r.Kind == WorkTaskKind.Interval ? r.IntervalDays : null;
        s.DueDate = r.Kind == WorkTaskKind.OneOff ? r.DueDate : null;
    }

    private static bool SameRule(WorkTaskSchedule s, WorkTaskRequest r)
    {
        var probe = new WorkTaskSchedule();
        ApplyRule(probe, r);
        return s.AssigneeUserId == probe.AssigneeUserId && s.Frequency == probe.Frequency
            && s.Weekdays.SequenceEqual(probe.Weekdays) && s.MonthDay == probe.MonthDay
            && s.IntervalDays == probe.IntervalDays && s.DueDate == probe.DueDate;
    }

    private static void ApplyTask(WorkTask t, WorkTaskRequest r)
    {
        t.Title = r.Title.Trim();
        t.Description = string.IsNullOrWhiteSpace(r.Description) ? null : r.Description.Trim();
        t.Location = string.IsNullOrWhiteSpace(r.Location) ? null : r.Location.Trim();
        t.Kind = r.Kind;
        t.EndDate = r.Kind == WorkTaskKind.OneOff ? null : r.EndDate;
    }

    public async Task<WorkTaskDetailDto> CreateAsync(WorkTaskRequest req, CancellationToken ct)
    {
        EnsureManagement();
        await EnsureAssignableAsync(req.AssigneeUserId, ct);
        var today = SiteClock.Today();
        if (req.Kind != WorkTaskKind.OneOff && req.EndDate is { } end && end < today)
            throw new AppValidationException("endDate", "Bitiş tarihi geçmişte olamaz.");
        var task = new WorkTask { Title = req.Title };
        ApplyTask(task, req);
        var schedule = new WorkTaskSchedule { ValidFrom = req.Kind == WorkTaskKind.OneOff ? today : req.StartDate ?? today };
        ApplyRule(schedule, req);
        task.Schedules.Add(schedule);
        db.Add(task);
        await db.SaveChangesAsync(ct);
        return await GetAsync(task.Id, ct);
    }

    private async Task<(WorkTask Task, List<WorkTaskSchedule> Versions, bool HasRecords)> FindAsync(Guid id, CancellationToken ct)
    {
        var task = await db.Set<WorkTask>().Include(t => t.Schedules).SingleOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException("Görev bulunamadı.");
        var hasRecords = await db.Set<WorkTaskRecord>().AnyAsync(r => r.TaskId == id, ct);
        return (task, task.Schedules.OrderBy(s => s.ValidFrom).ThenBy(s => s.CreatedAt).ToList(), hasRecords);
    }

    /// <summary>
    /// Görevi günceller. Kural ya da atanan değiştiyse: açık sürüm bugün ya da sonra başlıyorsa yerinde güncellenir,
    /// değilse bugün kapatılıp bugünden yeni sürüm açılır; geçmiş sürümler değişmez.
    /// </summary>
    public async Task<WorkTaskDetailDto> UpdateAsync(Guid id, WorkTaskRequest req, CancellationToken ct)
    {
        EnsureManagement();
        var (task, versions, hasRecords) = await FindAsync(id, ct);
        if (task.Kind != req.Kind && hasRecords) throw new ConflictException("Kaydı olan görevin türü değiştirilemez.");
        var today = SiteClock.Today();
        // Takvim görevinin geçmiş günleri (kaçırılanlar) türe bağlı hesaplanır; tür değişirse kaybolurlar.
        if (task.Kind == WorkTaskKind.Calendar && req.Kind != task.Kind && versions[0].ValidFrom < today
            && Occurrences.Calendar(ToRules(task, versions), [], versions[0].ValidFrom, today.AddDays(-1), today).Count > 0)
            throw new ConflictException("Geçmiş günleri olan takvim görevinin türü değiştirilemez; görevi pasife alıp yeni görev oluşturun.");
        var current = versions[^1];
        var ruleChanged = task.Kind != req.Kind || !SameRule(current, req);
        if (ruleChanged)
        {
            if (!task.IsActive) throw new ConflictException("Pasif görevin kuralı değiştirilemez; önce aktif edin.");
            if (req.AssigneeUserId != current.AssigneeUserId) await EnsureAssignableAsync(req.AssigneeUserId, ct);
            if (current.ValidFrom >= today)
            {
                ApplyRule(current, req);
                if (req.StartDate is { } start && current.ValidFrom > today) current.ValidFrom = start;
            }
            else
            {
                current.ValidTo = today;
                var next = new WorkTaskSchedule { TaskId = task.Id, ValidFrom = today };
                ApplyRule(next, req);
                db.Add(next);
            }
        }
        ApplyEndDate(task, versions, req, today);
        ApplyTask(task, req);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>
    /// Bitiş tarihi değişikliği geçmişi değiştirmez: yeni bitiş geçmişte olamaz; zaten geçmiş bir bitiş kaldırılır ya da
    /// ileri alınırsa eski bitişe kadar olan dönem sürümlerde kapatılır ve görev bugünden yeniden başlar.
    /// </summary>
    private void ApplyEndDate(WorkTask task, List<WorkTaskSchedule> versions, WorkTaskRequest req, DateOnly today)
    {
        var newEnd = req.Kind == WorkTaskKind.OneOff ? null : req.EndDate;
        if (newEnd == task.EndDate) return;
        if (newEnd is { } e && e < today) throw new AppValidationException("endDate", "Bitiş tarihi geçmişte olamaz.");
        if (task.EndDate is not { } oldEnd || oldEnd >= today) return;

        var cut = oldEnd.AddDays(1);
        WorkTaskSchedule? last = null;
        foreach (var v in versions.Where(v => v.ValidTo is null || v.ValidTo > cut))
        {
            v.ValidTo = v.ValidFrom > cut ? v.ValidFrom : cut;
            last = v;
        }
        if (task.IsActive && last is not null && !db.ChangeTracker.Entries<WorkTaskSchedule>()
                .Any(x => x.State == EntityState.Added && x.Entity.TaskId == task.Id))
            db.Add(new WorkTaskSchedule
            {
                TaskId = task.Id, ValidFrom = today, AssigneeUserId = last.AssigneeUserId, Frequency = last.Frequency,
                Weekdays = last.Weekdays, MonthDay = last.MonthDay, IntervalDays = last.IntervalDays, DueDate = last.DueDate,
            });
    }

    /// <summary>Pasife alır: açık sürüm bugün kapanır (henüz başlamamışsa boş kalır). Geçmiş korunur.</summary>
    public async Task<WorkTaskDetailDto> DeactivateAsync(Guid id, CancellationToken ct)
    {
        EnsureManagement();
        var (task, versions, _) = await FindAsync(id, ct);
        if (task.IsActive)
        {
            var today = SiteClock.Today();
            var current = versions[^1];
            if (current.ValidTo is null || current.ValidTo > today)
                current.ValidTo = current.ValidFrom > today ? current.ValidFrom : today;
            task.IsActive = false;
            await db.SaveChangesAsync(ct);
        }
        return await GetAsync(id, ct);
    }

    /// <summary>Yeniden aktif eder: son sürümün kuralıyla bugünden yeni sürüm açılır.</summary>
    public async Task<WorkTaskDetailDto> ActivateAsync(Guid id, CancellationToken ct)
    {
        EnsureManagement();
        var (task, versions, _) = await FindAsync(id, ct);
        if (!task.IsActive)
        {
            var today = SiteClock.Today();
            var last = versions[^1];
            if (last.ValidFrom >= today) last.ValidTo = null;
            else
                db.Add(new WorkTaskSchedule
                {
                    TaskId = task.Id, ValidFrom = today, AssigneeUserId = (await PeopleAsync(ct)).Effective(last.AssigneeUserId),
                    Frequency = last.Frequency, Weekdays = last.Weekdays, MonthDay = last.MonthDay,
                    IntervalDays = last.IntervalDays, DueDate = last.DueDate,
                });
            task.IsActive = true;
            await db.SaveChangesAsync(ct);
        }
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        EnsureManagement();
        var (task, versions, hasRecords) = await FindAsync(id, ct);
        if (hasRecords) throw new ConflictException("Kaydı olan görev silinemez; pasife alın.");
        foreach (var v in versions) db.Remove(v);
        db.Remove(task);
        await db.SaveChangesAsync(ct);
    }

    private void EnsureManagement()
    {
        if (!IsManagement) throw new ForbiddenException();
    }
}
