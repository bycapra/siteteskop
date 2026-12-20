using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Maintenance.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Files;
using Siteteskop.Shared.Finance;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.SiteStructure;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Maintenance.Application;

/// <summary>
/// Arıza / talepler. Yönetim kadrosu (yönetici, muhasebeci, görevli) bütün talepleri görür ve yürütür; atama, iptal ve
/// gider bağlama yönetici/muhasebecidedir. Sakinler kendi açtıkları talepleri ve sitenin bütün ortak alan taleplerini
/// görür; yalnızca kendi taleplerine yazar, onaylar ya da itiraz eder.
/// </summary>
public sealed class MaintenanceService(
    AppDbContext db,
    ITenantContext tenant,
    ICurrentUser currentUser,
    IUnitDirectory units,
    ISiteResidency residency,
    ISiteMembershipResolver memberships,
    ICashEntryDirectory cashEntries,
    IFileStorage files,
    TimeProvider clock)
{
    public const int MaxAttachments = 10;

    private static readonly SiteRole[] StaffRoles = [SiteRole.SiteManager, SiteRole.Accountant, SiteRole.Staff];
    private static readonly SiteRole[] ManagementRoles = [SiteRole.SiteManager, SiteRole.Accountant];

    private bool IsStaff => tenant.IsSuperAdmin || (tenant.Role is { } r && StaffRoles.Contains(r));
    private bool IsManagement => tenant.IsSuperAdmin || (tenant.Role is { } r && ManagementRoles.Contains(r));
    private Guid SiteId => tenant.SiteId ?? throw new ForbiddenException("Önce bir site seçin.");
    private Guid UserId => currentUser.UserId ?? throw new UnauthorizedException();
    private DateTimeOffset Now => clock.GetUtcNow();
    private DateTimeOffset AutoCloseCutoff => Now.AddDays(-MaintenanceRequest.AutoCloseDays);

    // ------------------------------------------------------------------ okuma

    public async Task<PagedResult<MaintenanceListItem>> ListAsync(MaintenanceListQuery query, CancellationToken ct)
    {
        var page = new PageQuery(query.Page, query.PageSize);
        var uid = UserId;
        var staff = IsStaff;
        var q = Visible();

        if (query.Status is { } status) q = WhereStatus(q, status);
        if (query.ActiveOnly) q = WhereActive(q);
        if (query.CategoryId is { } categoryId) q = q.Where(r => r.CategoryId == categoryId);
        if (query.Priority is { } priority) q = q.Where(r => r.Priority == priority);
        if (query.Scope == MaintenanceScope.Common) q = q.Where(r => r.UnitId == null);
        if (query.Scope == MaintenanceScope.Unit) q = q.Where(r => r.UnitId != null);
        if (query.UnitId is { } unitId) q = q.Where(r => r.UnitId == unitId);
        if (staff && query.AssigneeUserId is { } assignee) q = q.Where(r => r.AssigneeUserId == assignee);
        if (query.AssignedToMe) q = q.Where(r => r.AssigneeUserId == uid);
        if (query.Mine) q = q.Where(r => r.ReporterUserId == uid);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var text = query.Search.Trim().TrimStart('#');
            var pattern = $"%{text}%";
            var number = int.TryParse(text, out var n) ? n : -1;
            q = q.Where(r => r.Number == number || EF.Functions.ILike(r.Title, pattern) || EF.Functions.ILike(r.Description, pattern)
                             || (r.Location != null && EF.Functions.ILike(r.Location, pattern))
                             || (r.Contractor != null && EF.Functions.ILike(r.Contractor, pattern)));
        }

        var total = await q.CountAsync(ct);
        var rows = await q
            .OrderByDescending(r => r.CreatedAt)
            .Skip(page.Skip).Take(page.SafePageSize)
            .Select(r => new
            {
                r,
                CategoryName = db.Set<MaintenanceCategory>().Where(c => c.Id == r.CategoryId).Select(c => c.Name).FirstOrDefault(),
                ReporterName = db.Set<AppUser>().Where(u => u.Id == r.ReporterUserId).Select(u => u.FullName).FirstOrDefault(),
                AssigneeName = db.Set<AppUser>().Where(u => u.Id == r.AssigneeUserId).Select(u => u.FullName).FirstOrDefault(),
                CommentCount = db.Set<MaintenanceEvent>().Count(e => e.RequestId == r.Id
                    && (e.Kind == MaintenanceEventKind.Comment || (staff && e.Kind == MaintenanceEventKind.InternalNote))),
                AttachmentCount = db.Set<MaintenanceAttachment>().Count(a => a.RequestId == r.Id
                    && (staff || a.EventId == null
                        || db.Set<MaintenanceEvent>().Any(e => e.Id == a.EventId && e.Kind != MaintenanceEventKind.InternalNote))),
            })
            .ToListAsync(ct);

        var unitRefs = await UnitRefsAsync(rows.Select(x => x.r.UnitId), ct);
        var now = Now;
        var items = rows.Select(x =>
        {
            var status = EffectiveStatus(x.r, now);
            return new MaintenanceListItem(
                x.r.Id, x.r.Number, x.r.Title, x.r.CategoryId, x.CategoryName ?? "—", x.r.Priority, status,
                x.r.UnitId is { } u ? unitRefs.GetValueOrDefault(u) : null, x.r.Location, x.r.ReporterUserId == uid,
                staff ? x.ReporterName : null, x.r.AssigneeUserId, x.AssigneeName, x.r.Contractor,
                x.CommentCount, x.AttachmentCount, x.r.CreatedAt, x.r.UpdatedAt, x.r.ResolvedAt,
                AutoCloseAt(x.r), ClosedAt(x.r, now));
        }).ToList();

        return new PagedResult<MaintenanceListItem>(items, total, page.SafePage, page.SafePageSize);
    }

    public async Task<MaintenanceDetail> GetAsync(Guid id, CancellationToken ct)
    {
        var r = await FindVisibleAsync(id, tracked: false, ct);
        var uid = UserId;
        var staff = IsStaff;
        var management = IsManagement;
        var now = Now;
        var status = EffectiveStatus(r, now);

        var events = await db.Set<MaintenanceEvent>().AsNoTracking()
            .Where(e => e.RequestId == id)
            .OrderBy(e => e.CreatedAt)
            .ToListAsync(ct);
        events = events.Where(e => CanSee(e, staff, management)).ToList();
        var visibleEventIds = events.Select(e => e.Id).ToHashSet();

        var attachments = (await db.Set<MaintenanceAttachment>().AsNoTracking()
                .Where(a => a.RequestId == id)
                .OrderBy(a => a.CreatedAt)
                .ToListAsync(ct))
            .Where(a => a.EventId is null || visibleEventIds.Contains(a.EventId.Value))
            .Select(a => new MaintenanceAttachmentDto(a.Id, a.FileName, a.ContentType, a.Size, a.EventId, a.CreatedBy == uid))
            .ToList();
        var byEvent = attachments.Where(a => a.EventId is not null).ToLookup(a => a.EventId!.Value);

        var userIds = events.Select(e => e.CreatedBy).Concat(events.Select(e => e.AssigneeUserId))
            .Append(r.ReporterUserId).Append(r.AssigneeUserId)
            .OfType<Guid>().Distinct().ToList();
        var names = await db.Set<AppUser>().AsNoTracking().Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        string? NameOf(Guid? userId) => userId is { } x && names.TryGetValue(x, out var n) ? n : null;

        var timeline = events.Select(e =>
        {
            var mine = e.CreatedBy == uid;
            return new MaintenanceEventDto(
                e.Id, e.Kind, e.Body, e.FromStatus, e.ToStatus, NameOf(e.AssigneeUserId),
                staff || e.ByStaff || mine ? NameOf(e.CreatedBy) : null, e.ByStaff, mine, IsAuto: false, e.CreatedAt,
                byEvent[e.Id].ToList());
        }).ToList();
        if (IsAutoClosed(r, now))
            timeline.Add(new MaintenanceEventDto(r.Id, MaintenanceEventKind.StatusChange, null, MaintenanceStatus.Resolved,
                MaintenanceStatus.Closed, null, null, ByStaff: false, IsMine: false, IsAuto: true, AutoCloseAt(r)!.Value, []));

        IReadOnlyList<MaintenanceExpenseDto>? expenses = null;
        decimal? totalCost = null;
        if (management)
        {
            var links = await db.Set<MaintenanceExpense>().AsNoTracking()
                .Where(x => x.RequestId == id).OrderBy(x => x.CreatedAt).Select(x => x.CashEntryId).ToListAsync(ct);
            var info = await cashEntries.ListAsync(links, ct);
            expenses = links.Where(info.ContainsKey).Select(l => info[l])
                .Select(e => new MaintenanceExpenseDto(e.Id, e.Date, e.Amount, e.Description, e.CategoryName, e.AccountName,
                    e.Counterparty, e.IsReversed))
                .ToList();
            totalCost = expenses.Where(e => !e.IsReversed).Sum(e => e.Amount);
        }

        var categoryName = await db.Set<MaintenanceCategory>().Where(c => c.Id == r.CategoryId).Select(c => c.Name).FirstOrDefaultAsync(ct);
        var unitRefs = await UnitRefsAsync([r.UnitId], ct);
        var isReporter = r.ReporterUserId == uid;

        return new MaintenanceDetail(
            r.Id, r.Number, r.Title, r.Description, r.CategoryId, categoryName ?? "—", r.Priority, status,
            r.UnitId is { } u ? unitRefs.GetValueOrDefault(u) : null, r.Location, isReporter,
            staff ? r.ReporterUserId : null, staff || isReporter ? NameOf(r.ReporterUserId) : null,
            r.AssigneeUserId, NameOf(r.AssigneeUserId), r.Contractor,
            r.CreatedAt, r.UpdatedAt, r.ResolvedAt, AutoCloseAt(r), ClosedAt(r, now), r.CancelledAt,
            attachments.Where(a => a.EventId is null).ToList(), timeline, expenses, totalCost,
            ActionsFor(r, status, attachments.Count));
    }

    /// <summary>Kullanıcının görebildiği talepler üzerinden sayılar (menü rozeti ve genel bakış).</summary>
    public async Task<MaintenanceSummary> SummaryAsync(CancellationToken ct)
    {
        var uid = UserId;
        var cutoff = AutoCloseCutoff;
        var rows = await Visible()
            .Select(r => new { r.Status, r.ResolvedAt, r.Priority, r.AssigneeUserId, Mine = r.ReporterUserId == uid })
            .ToListAsync(ct);

        var effective = rows.Select(r => new
        {
            Status = r.Status == MaintenanceStatus.Resolved && r.ResolvedAt <= cutoff ? MaintenanceStatus.Closed : r.Status,
            r.Priority, r.AssigneeUserId, r.Mine,
        }).ToList();
        var active = effective.Where(r => r.Status is MaintenanceStatus.Open or MaintenanceStatus.InProgress or MaintenanceStatus.Resolved).ToList();

        int Count(MaintenanceStatus s) => effective.Count(r => r.Status == s);
        return new MaintenanceSummary(
            Count(MaintenanceStatus.Open), Count(MaintenanceStatus.InProgress), Count(MaintenanceStatus.Resolved),
            Count(MaintenanceStatus.Closed), Count(MaintenanceStatus.Cancelled),
            active.Count(r => r.Priority == MaintenancePriority.Urgent),
            active.Count(r => r.AssigneeUserId == uid),
            IsStaff ? active.Count(r => r.AssigneeUserId is null) : 0,
            effective.Count(r => r.Mine && r.Status == MaintenanceStatus.Resolved));
    }

    /// <summary>Talep atanabilecek personel: sitenin aktif yönetici, muhasebeci ve görevlileri.</summary>
    public async Task<IReadOnlyList<MaintenanceAssignee>> AssigneesAsync(CancellationToken ct) =>
        (await memberships.ListMembersAsync(SiteId, ct))
            .Where(m => m.IsActive && StaffRoles.Contains(m.Role))
            .OrderBy(m => m.FullName, StringComparer.CurrentCultureIgnoreCase)
            .Select(m => new MaintenanceAssignee(m.UserId, m.FullName, m.Role))
            .ToList();

    /// <summary>Talep açılabilecek bölümler: yönetim kadrosuna sitenin bütün bölümleri, sakine oturduğu bölümler.</summary>
    public async Task<IReadOnlyList<MaintenanceUnitOption>> UnitOptionsAsync(CancellationToken ct)
    {
        var mine = (await residency.ListCurrentAsync(UserId, ct)).Select(r => r.UnitId).ToHashSet();
        if (!IsStaff && mine.Count == 0) return [];
        var list = await units.ListAsync(IsStaff ? null : mine, ct);
        return list.Select(u => new MaintenanceUnitOption(u.Id, u.BlockName, u.Number, mine.Contains(u.Id))).ToList();
    }

    /// <summary>Adına talep açılabilecek sakinler (aktif kat maliki ve kiracı üyeler) ve güncel bölümleri.</summary>
    public async Task<IReadOnlyList<MaintenanceReporter>> ReportersAsync(CancellationToken ct)
    {
        var residents = (await residency.ListCurrentAsync(null, ct)).ToLookup(r => r.UserId, r => r.UnitId);
        return (await memberships.ListMembersAsync(SiteId, ct))
            .Where(m => m.IsActive && m.Role is SiteRole.Owner or SiteRole.Tenant)
            .OrderBy(m => m.FullName, StringComparer.CurrentCultureIgnoreCase)
            .Select(m => new MaintenanceReporter(m.UserId, m.FullName, m.Role, residents[m.UserId].Distinct().ToList()))
            .ToList();
    }

    public async Task<(Stream Content, string ContentType, string FileName)> OpenAttachmentAsync(Guid id, Guid attachmentId, CancellationToken ct)
    {
        await FindVisibleAsync(id, tracked: false, ct);
        var att = await db.Set<MaintenanceAttachment>().AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == attachmentId && x.RequestId == id, ct)
            ?? throw new NotFoundException("Dosya bulunamadı.");
        if (att.EventId is { } eventId && !IsStaff
            && await db.Set<MaintenanceEvent>().AnyAsync(e => e.Id == eventId && e.Kind == MaintenanceEventKind.InternalNote, ct))
            throw new NotFoundException("Dosya bulunamadı.");
        var stream = await files.OpenReadAsync(att.StorageKey, ct) ?? throw new NotFoundException("Dosya bulunamadı.");
        return (stream, att.ContentType, att.FileName);
    }

    // ------------------------------------------------------------------ yazma

    public async Task<MaintenanceDetail> CreateAsync(MaintenanceRequestInput req, CancellationToken ct)
    {
        var siteId = SiteId;
        var uid = UserId;
        var reporter = req.ReporterUserId ?? uid;
        if (reporter != uid)
        {
            if (!IsStaff)
                throw new ForbiddenException("Başkası adına talep açma yetkiniz yok.");
            if (!(await memberships.ListMembersAsync(siteId, ct)).Any(m => m.UserId == reporter && m.IsActive))
                throw new AppValidationException("reporterUserId", "Talep sahibi bu sitenin aktif bir üyesi olmalıdır.");
        }

        await EnsureCategoryAsync(req.CategoryId, currentId: null, ct);
        await EnsureUnitAsync(req.UnitId, reporter, ct);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockSiteAsync(siteId, ct);
        var number = (await db.Set<MaintenanceRequest>().MaxAsync(r => (int?)r.Number, ct) ?? 0) + 1;
        var r = new MaintenanceRequest
        {
            SiteId = siteId,
            Number = number,
            Title = req.Title.Trim(),
            Description = req.Description.Trim(),
            CategoryId = req.CategoryId,
            Priority = req.Priority,
            UnitId = req.UnitId,
            Location = Clean(req.Location),
            ReporterUserId = reporter,
        };
        db.Add(r);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(r.Id, ct);
    }

    public async Task<MaintenanceDetail> UpdateAsync(Guid id, MaintenanceRequestInput req, CancellationToken ct)
    {
        var r = await FindVisibleAsync(id, tracked: true, ct);
        var status = EffectiveStatus(r, Now);
        if (!ActionsFor(r, status, 0).CanEdit)
        {
            if (IsStaff || r.ReporterUserId == UserId)
                throw new ConflictException(IsFinal(status)
                    ? "Kapanmış veya iptal edilmiş talep düzenlenemez."
                    : "İşleme alınmış talebi yalnızca yönetim düzenleyebilir.");
            throw new ForbiddenException();
        }

        await EnsureCategoryAsync(req.CategoryId, r.CategoryId, ct);
        if (req.UnitId != r.UnitId) await EnsureUnitAsync(req.UnitId, r.ReporterUserId, ct);

        r.Title = req.Title.Trim();
        r.Description = req.Description.Trim();
        r.CategoryId = req.CategoryId;
        r.Priority = req.Priority;
        r.UnitId = req.UnitId;
        r.Location = Clean(req.Location);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<MaintenanceDetail> ChangeStatusAsync(Guid id, ChangeStatusRequest req, CancellationToken ct)
    {
        var r = await FindVisibleAsync(id, tracked: true, ct);
        var now = Now;
        var from = EffectiveStatus(r, now);
        var to = req.Status;
        var isReporter = r.ReporterUserId == UserId;

        if (!Transitions(from, IsStaff, IsManagement, isReporter).Contains(to))
        {
            if (Transitions(from, staff: true, management: true, reporter: true).Contains(to))
                throw new ForbiddenException("Bu talebin durumunu bu şekilde değiştirme yetkiniz yok.");
            throw new ConflictException($"Talep \"{StatusLabel(from)}\" durumundayken \"{StatusLabel(to)}\" durumuna alınamaz.");
        }

        var note = Clean(req.Note);
        if (note is null && to == MaintenanceStatus.Cancelled)
            throw new AppValidationException("note", "İptal gerekçesi zorunludur.");
        if (note is null && from == MaintenanceStatus.Resolved && to == MaintenanceStatus.Open)
            throw new AppValidationException("note", "Sorunun neden devam ettiğini yazın.");

        r.Status = to;
        r.ResolvedAt = to == MaintenanceStatus.Resolved ? now : to == MaintenanceStatus.Closed ? r.ResolvedAt : null;
        if (to == MaintenanceStatus.Closed) r.ClosedAt = now;
        if (to == MaintenanceStatus.Cancelled) r.CancelledAt = now;

        db.Add(new MaintenanceEvent
        {
            RequestId = r.Id, Kind = MaintenanceEventKind.StatusChange, ByStaff = IsStaff, Body = note, FromStatus = from, ToStatus = to,
        });
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<MaintenanceDetail> AssignAsync(Guid id, AssignRequest req, CancellationToken ct)
    {
        var r = await FindVisibleAsync(id, tracked: true, ct);
        if (IsFinal(EffectiveStatus(r, Now)))
            throw new ConflictException("Kapanmış veya iptal edilmiş talebe atama yapılamaz.");

        if (req.AssigneeUserId is { } assignee && assignee != r.AssigneeUserId
            && !(await AssigneesAsync(ct)).Any(a => a.UserId == assignee))
            throw new AppValidationException("assigneeUserId", "Sorumlu, sitenin aktif yönetici, muhasebeci veya görevlisi olmalıdır.");

        var contractor = Clean(req.Contractor);
        if (r.AssigneeUserId == req.AssigneeUserId && r.Contractor == contractor)
            return await GetAsync(id, ct);

        r.AssigneeUserId = req.AssigneeUserId;
        r.Contractor = contractor;
        db.Add(new MaintenanceEvent
        {
            RequestId = r.Id, Kind = MaintenanceEventKind.Assignment, ByStaff = true, AssigneeUserId = req.AssigneeUserId, Body = contractor,
        });
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<MaintenanceEventDto> AddCommentAsync(Guid id, CommentRequest req, CancellationToken ct)
    {
        var r = await FindVisibleAsync(id, tracked: false, ct);
        var actions = ActionsFor(r, EffectiveStatus(r, Now), 0);
        if (req.IsInternal ? !actions.CanAddInternalNote : !actions.CanComment)
        {
            if (!IsStaff && r.ReporterUserId != UserId || req.IsInternal && !IsStaff)
                throw new ForbiddenException(req.IsInternal ? "İç notları yalnızca yönetim yazabilir." : "Bu talebe yalnızca talep sahibi ve yönetim yazabilir.");
            throw new ConflictException("İptal edilmiş talebe yazılamaz.");
        }

        var e = new MaintenanceEvent
        {
            RequestId = r.Id,
            Kind = req.IsInternal ? MaintenanceEventKind.InternalNote : MaintenanceEventKind.Comment,
            ByStaff = IsStaff,
            Body = req.Body.Trim(),
        };
        db.Add(e);
        await db.SaveChangesAsync(ct);
        var name = await db.Set<AppUser>().Where(u => u.Id == e.CreatedBy).Select(u => u.FullName).FirstOrDefaultAsync(ct);
        return new MaintenanceEventDto(e.Id, e.Kind, e.Body, null, null, null, name, e.ByStaff, IsMine: true, IsAuto: false, e.CreatedAt, []);
    }

    /// <summary>
    /// Ek yükler. <paramref name="eventId"/> verilirse ek, kullanıcının bu talebe yazdığı yoruma/iç nota bağlanır.
    /// </summary>
    public async Task<IReadOnlyList<MaintenanceAttachmentDto>> AddAttachmentsAsync(Guid id, IFormFileCollection upload, Guid? eventId, CancellationToken ct)
    {
        var r = await FindVisibleAsync(id, tracked: false, ct);
        var uid = UserId;
        if (!ActionsFor(r, EffectiveStatus(r, Now), 0).CanComment)
        {
            if (!IsStaff && r.ReporterUserId != uid)
                throw new ForbiddenException("Bu talebe yalnızca talep sahibi ve yönetim dosya ekleyebilir.");
            throw new ConflictException("İptal edilmiş talebe dosya eklenemez.");
        }
        if (eventId is { } ev && !await db.Set<MaintenanceEvent>().AnyAsync(e => e.Id == ev && e.RequestId == r.Id && e.CreatedBy == uid
                && (e.Kind == MaintenanceEventKind.Comment || e.Kind == MaintenanceEventKind.InternalNote), ct))
            throw new AppValidationException("eventId", "Dosya yalnızca kendi yazdığınız bir mesaja eklenebilir.");

        var prepared = UploadRules.Prepare(upload);
        var existing = await db.Set<MaintenanceAttachment>().CountAsync(x => x.RequestId == r.Id, ct);
        if (existing + prepared.Count > MaxAttachments)
            throw new AppValidationException("files", $"Bir talebe en fazla {MaxAttachments} dosya eklenebilir.");

        var saved = new List<MaintenanceAttachment>();
        try
        {
            foreach (var (file, name, type) in prepared)
            {
                await using var stream = file.OpenReadStream();
                var key = await files.SaveAsync(r.SiteId, stream, ct);
                var att = new MaintenanceAttachment
                {
                    RequestId = r.Id, EventId = eventId, FileName = name, ContentType = type, Size = file.Length, StorageKey = key,
                };
                saved.Add(att);
                db.Add(att);
            }
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            foreach (var att in saved) await files.DeleteAsync(att.StorageKey, CancellationToken.None);
            throw;
        }

        return saved.Select(x => new MaintenanceAttachmentDto(x.Id, x.FileName, x.ContentType, x.Size, x.EventId, IsMine: true)).ToList();
    }

    /// <summary>Eki yükleyen kişi ya da yönetici/muhasebeci kaldırabilir (talep kapanmadan).</summary>
    public async Task DeleteAttachmentAsync(Guid id, Guid attachmentId, CancellationToken ct)
    {
        var r = await FindVisibleAsync(id, tracked: false, ct);
        var att = await db.Set<MaintenanceAttachment>()
            .FirstOrDefaultAsync(x => x.Id == attachmentId && x.RequestId == id, ct)
            ?? throw new NotFoundException("Dosya bulunamadı.");
        if (att.CreatedBy != UserId && !IsManagement)
            throw new ForbiddenException("Yalnızca kendi eklediğiniz dosyayı kaldırabilirsiniz.");
        if (IsFinal(EffectiveStatus(r, Now)))
            throw new ConflictException("Kapanmış veya iptal edilmiş talebin dosyaları kaldırılamaz.");
        db.Remove(att);
        await db.SaveChangesAsync(ct);
    }

    public async Task<MaintenanceDetail> LinkExpenseAsync(Guid id, LinkExpenseRequest req, CancellationToken ct)
    {
        var r = await FindVisibleAsync(id, tracked: false, ct);
        if (EffectiveStatus(r, Now) == MaintenanceStatus.Cancelled)
            throw new ConflictException("İptal edilmiş talebe gider bağlanamaz.");

        var info = (await cashEntries.ListAsync([req.CashEntryId], ct)).GetValueOrDefault(req.CashEntryId)
            ?? throw new AppValidationException("cashEntryId", "Gider kaydı bulunamadı.");
        if (!info.IsExpense)
            throw new AppValidationException("cashEntryId", "Yalnızca gider kaydı bağlanabilir.");
        if (info.IsReversal)
            throw new AppValidationException("cashEntryId", "İptal kaydı bağlanamaz.");
        if (await db.Set<MaintenanceExpense>().AnyAsync(x => x.CashEntryId == req.CashEntryId, ct))
            throw new ConflictException("Bu gider zaten bir talebe bağlı.");

        db.Add(new MaintenanceExpense { RequestId = r.Id, CashEntryId = info.Id });
        db.Add(new MaintenanceEvent
        {
            RequestId = r.Id, Kind = MaintenanceEventKind.ExpenseLinked, ByStaff = true, CashEntryId = info.Id,
            Body = ExpenseText(info),
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException("Bu gider zaten bir talebe bağlı.");
        }
        return await GetAsync(id, ct);
    }

    public async Task<MaintenanceDetail> UnlinkExpenseAsync(Guid id, Guid cashEntryId, CancellationToken ct)
    {
        var r = await FindVisibleAsync(id, tracked: false, ct);
        var link = await db.Set<MaintenanceExpense>().FirstOrDefaultAsync(x => x.RequestId == r.Id && x.CashEntryId == cashEntryId, ct)
            ?? throw new NotFoundException("Bu gider talebe bağlı değil.");
        var info = (await cashEntries.ListAsync([cashEntryId], ct)).GetValueOrDefault(cashEntryId);
        db.Remove(link);
        db.Add(new MaintenanceEvent
        {
            RequestId = r.Id, Kind = MaintenanceEventKind.ExpenseUnlinked, ByStaff = true, CashEntryId = cashEntryId,
            Body = info is null ? null : ExpenseText(info),
        });
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    // ------------------------------------------------------------------ kurallar

    /// <summary>
    /// İzin verilen durum geçişleri. Yönetim kadrosu talebi yürütür (Açık ⇄ İşlemde → Çözüldü → Kapandı; Çözüldü'den
    /// İşlemde'ye geri alabilir); iptal yönetici/muhasebecinindir. Talep sahibi açık talebini geri çeker, çözülen talebi
    /// onaylar (Kapandı) ya da itiraz eder (Açık).
    /// </summary>
    internal static IReadOnlySet<MaintenanceStatus> Transitions(MaintenanceStatus from, bool staff, bool management, bool reporter)
    {
        var set = new HashSet<MaintenanceStatus>();
        if (staff)
        {
            switch (from)
            {
                case MaintenanceStatus.Open: set.UnionWith([MaintenanceStatus.InProgress, MaintenanceStatus.Resolved]); break;
                case MaintenanceStatus.InProgress: set.UnionWith([MaintenanceStatus.Open, MaintenanceStatus.Resolved]); break;
                case MaintenanceStatus.Resolved: set.UnionWith([MaintenanceStatus.InProgress, MaintenanceStatus.Closed]); break;
            }
        }
        if (management && from is MaintenanceStatus.Open or MaintenanceStatus.InProgress)
            set.Add(MaintenanceStatus.Cancelled);
        if (reporter)
        {
            if (from == MaintenanceStatus.Open) set.Add(MaintenanceStatus.Cancelled);
            if (from == MaintenanceStatus.Resolved) set.UnionWith([MaintenanceStatus.Closed, MaintenanceStatus.Open]);
        }
        return set;
    }

    private MaintenanceActions ActionsFor(MaintenanceRequest r, MaintenanceStatus status, int attachmentCount)
    {
        var reporter = r.ReporterUserId == UserId;
        var final = IsFinal(status);
        var canComment = (IsStaff || reporter) && status != MaintenanceStatus.Cancelled;
        var order = new[]
        {
            MaintenanceStatus.Open, MaintenanceStatus.InProgress, MaintenanceStatus.Resolved, MaintenanceStatus.Closed, MaintenanceStatus.Cancelled,
        };
        var transitions = Transitions(status, IsStaff, IsManagement, reporter);
        return new MaintenanceActions(
            order.Where(transitions.Contains).ToList(),
            CanEdit: !final && (IsStaff || (reporter && status == MaintenanceStatus.Open)),
            CanComment: canComment,
            CanAddInternalNote: IsStaff && status != MaintenanceStatus.Cancelled,
            CanAttach: canComment && attachmentCount < MaxAttachments,
            CanAssign: IsManagement && !final,
            CanLinkExpense: IsManagement && status != MaintenanceStatus.Cancelled);
    }

    private static bool CanSee(MaintenanceEvent e, bool staff, bool management) => e.Kind switch
    {
        MaintenanceEventKind.InternalNote => staff,
        MaintenanceEventKind.ExpenseLinked or MaintenanceEventKind.ExpenseUnlinked => management,
        _ => true,
    };

    private static bool IsFinal(MaintenanceStatus s) => s is MaintenanceStatus.Closed or MaintenanceStatus.Cancelled;

    private static bool IsAutoClosed(MaintenanceRequest r, DateTimeOffset now) =>
        r.Status == MaintenanceStatus.Resolved && r.ResolvedAt is { } at && at.AddDays(MaintenanceRequest.AutoCloseDays) <= now;

    /// <summary>Kayıtlı durum; "Çözüldü" süresi dolmuşsa "Kapandı".</summary>
    private static MaintenanceStatus EffectiveStatus(MaintenanceRequest r, DateTimeOffset now) =>
        IsAutoClosed(r, now) ? MaintenanceStatus.Closed : r.Status;

    private static DateTimeOffset? AutoCloseAt(MaintenanceRequest r) =>
        r.Status == MaintenanceStatus.Resolved ? r.ResolvedAt?.AddDays(MaintenanceRequest.AutoCloseDays) : null;

    private static DateTimeOffset? ClosedAt(MaintenanceRequest r, DateTimeOffset now) =>
        r.ClosedAt ?? (IsAutoClosed(r, now) ? AutoCloseAt(r) : null);

    private static string StatusLabel(MaintenanceStatus s) => s switch
    {
        MaintenanceStatus.Open => "Açık",
        MaintenanceStatus.InProgress => "İşlemde",
        MaintenanceStatus.Resolved => "Çözüldü",
        MaintenanceStatus.Closed => "Kapandı",
        _ => "İptal",
    };

    // ------------------------------------------------------------------ yardımcılar

    /// <summary>Kullanıcının görebildiği talepler: yönetim kadrosu hepsini, sakin kendi açtıklarını ve ortak alan taleplerini.</summary>
    private IQueryable<MaintenanceRequest> Visible()
    {
        var q = db.Set<MaintenanceRequest>().AsNoTracking();
        if (IsStaff) return q;
        var uid = UserId;
        return q.Where(r => r.ReporterUserId == uid || r.UnitId == null);
    }

    private async Task<MaintenanceRequest> FindVisibleAsync(Guid id, bool tracked, CancellationToken ct)
    {
        var q = tracked ? Visible().AsTracking() : Visible();
        return await q.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new NotFoundException("Talep bulunamadı.");
    }

    private IQueryable<MaintenanceRequest> WhereStatus(IQueryable<MaintenanceRequest> q, MaintenanceStatus status)
    {
        var cutoff = AutoCloseCutoff;
        return status switch
        {
            MaintenanceStatus.Resolved => q.Where(r => r.Status == MaintenanceStatus.Resolved && r.ResolvedAt > cutoff),
            MaintenanceStatus.Closed => q.Where(r => r.Status == MaintenanceStatus.Closed
                                                     || (r.Status == MaintenanceStatus.Resolved && r.ResolvedAt <= cutoff)),
            _ => q.Where(r => r.Status == status),
        };
    }

    private IQueryable<MaintenanceRequest> WhereActive(IQueryable<MaintenanceRequest> q)
    {
        var cutoff = AutoCloseCutoff;
        return q.Where(r => r.Status == MaintenanceStatus.Open || r.Status == MaintenanceStatus.InProgress
                            || (r.Status == MaintenanceStatus.Resolved && r.ResolvedAt > cutoff));
    }

    private async Task EnsureCategoryAsync(Guid categoryId, Guid? currentId, CancellationToken ct)
    {
        var category = await db.Set<MaintenanceCategory>().AsNoTracking().FirstOrDefaultAsync(c => c.Id == categoryId, ct)
            ?? throw new AppValidationException("categoryId", "Kategori bulunamadı.");
        if (!category.IsActive && category.Id != currentId)
            throw new AppValidationException("categoryId", "Pasif kategori seçilemez.");
    }

    /// <summary>
    /// Bölüm sitede olmalı. Yönetim kadrosu her bölüm için talep açar; sakin yalnızca güncel olarak oturduğu bölüm için
    /// (talep sahibinin, yani kendisinin, sakinlik kaydı aranır).
    /// </summary>
    private async Task EnsureUnitAsync(Guid? unitId, Guid reporter, CancellationToken ct)
    {
        if (unitId is not { } id) return;
        if (IsStaff)
        {
            if ((await units.ListAsync([id], ct)).Count == 0)
                throw new AppValidationException("unitId", "Bağımsız bölüm bulunamadı.");
            return;
        }
        if (!(await residency.ListCurrentAsync(reporter, ct)).Any(x => x.UnitId == id))
            throw new AppValidationException("unitId", "Yalnızca oturduğunuz bağımsız bölüm için talep açabilirsiniz.");
    }

    private async Task<Dictionary<Guid, UnitRef>> UnitRefsAsync(IEnumerable<Guid?> ids, CancellationToken ct)
    {
        var list = ids.OfType<Guid>().Distinct().ToList();
        if (list.Count == 0) return [];
        return (await units.ListAsync(list, ct)).ToDictionary(u => u.Id, u => new UnitRef(u.Id, u.BlockName, u.Number));
    }

    /// <summary>Talep numarası için sitenin talep kayıtlarını işlem sonuna kadar kilitler (cari kilidinden ayrı anahtar alanı).</summary>
    private async Task LockSiteAsync(Guid siteId, CancellationToken ct)
    {
        var key = BitConverter.ToInt32(siteId.ToByteArray(), 0);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({LockClass}, {key})", ct);
    }

    private const int LockClass = 0x4D4E54; // "MNT"

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];

    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static string ExpenseText(CashEntryInfo e) => Truncate($"{e.Description} ({e.Amount.ToString("N2", Tr)} ₺)", 4000);
}

/// <summary>Arıza/talep kaydı bulunan bağımsız bölümün silinmesini engeller (geçmiş korunur).</summary>
internal sealed class MaintenanceUnitDeletionGuard(AppDbContext db) : IUnitDeletionGuard
{
    public async Task EnsureCanDeleteAsync(IReadOnlyCollection<Guid> unitIds, CancellationToken ct = default)
    {
        if (await db.Set<MaintenanceRequest>().AnyAsync(r => r.UnitId != null && unitIds.Contains(r.UnitId.Value), ct))
            throw new ConflictException("Arıza/talep kaydı bulunan bağımsız bölüm silinemez.");
    }
}
