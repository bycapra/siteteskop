using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Announcements.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Files;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.SiteStructure;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Announcements.Application;

/// <summary>
/// Duyurular. Yönetim kadrosu (yönetici, muhasebe, görevli) tüm duyuruları görür ve yönetir. Sakinler (kat maliki,
/// kiracı) yalnızca yayında olan ve kendilerine giden duyuruları görür: tüm siteye ya da güncel olarak oturdukları
/// bölümün bloğuna gönderilmiş olanlar.
/// </summary>
public sealed class AnnouncementService(
    AppDbContext db,
    ITenantContext tenant,
    ICurrentUser currentUser,
    IUnitDirectory units,
    ISiteResidency residency,
    ISiteMembershipResolver memberships,
    IFileStorage files,
    TimeProvider clock)
{
    public const int MaxAttachments = 5;
    public const long MaxAttachmentBytes = 10 * 1024 * 1024;

    /// <summary>İzin verilen ek uzantıları ve sunucunun döneceği içerik türleri (istemcinin bildirdiğine güvenilmez).</summary>
    private static readonly Dictionary<string, string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp",
        [".gif"] = "image/gif",
        [".txt"] = "text/plain",
        [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xls"] = "application/vnd.ms-excel",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".ppt"] = "application/vnd.ms-powerpoint",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
    };

    private static readonly SiteRole[] StaffRoles = [SiteRole.SiteManager, SiteRole.Accountant, SiteRole.Staff];

    private bool IsStaff => tenant.IsSuperAdmin || (tenant.Role is { } r && StaffRoles.Contains(r));
    private Guid SiteId => tenant.SiteId ?? throw new ForbiddenException("Önce bir site seçin.");
    private Guid UserId => currentUser.UserId ?? throw new UnauthorizedException();
    private DateTimeOffset Now => clock.GetUtcNow();

    // ------------------------------------------------------------------ okuma

    public async Task<PagedResult<AnnouncementListItem>> ListAsync(AnnouncementListQuery query, CancellationToken ct)
    {
        var page = new PageQuery(query.Page, query.PageSize);
        var now = Now;
        var uid = UserId;
        var q = await VisibleAsync(ct);

        if (IsStaff && query.Status is { } status)
            q = status switch
            {
                AnnouncementStatus.Scheduled => q.Where(a => a.PublishAt > now),
                AnnouncementStatus.Expired => q.Where(a => a.PublishAt <= now && a.ExpiresAt != null && a.ExpiresAt <= now),
                _ => q.Where(a => a.PublishAt <= now && (a.ExpiresAt == null || a.ExpiresAt > now)),
            };
        if (query.Importance is { } importance)
            q = q.Where(a => a.Importance == importance);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{query.Search.Trim()}%";
            q = q.Where(a => EF.Functions.ILike(a.Title, pattern) || EF.Functions.ILike(a.Body, pattern));
        }
        if (query.UnreadOnly)
            q = q.Where(a => !db.Set<AnnouncementRead>().Any(r => r.AnnouncementId == a.Id && r.UserId == uid));

        var total = await q.CountAsync(ct);
        // Sabitlenmiş duyuru, yalnızca yayındayken en üstte durur.
        var rows = await q
            .OrderByDescending(a => a.IsPinned && a.PublishAt <= now && (a.ExpiresAt == null || a.ExpiresAt > now))
            .ThenByDescending(a => a.PublishAt)
            .ThenByDescending(a => a.CreatedAt)
            .Skip(page.Skip).Take(page.SafePageSize)
            .Select(a => new
            {
                a,
                AttachmentCount = db.Set<AnnouncementAttachment>().Count(x => x.AnnouncementId == a.Id),
                IsRead = db.Set<AnnouncementRead>().Any(r => r.AnnouncementId == a.Id && r.UserId == uid),
                AuthorName = db.Set<AppUser>().Where(u => u.Id == a.CreatedBy).Select(u => u.FullName).FirstOrDefault(),
            })
            .ToListAsync(ct);

        var blocks = await BlockNamesAsync(ct);
        var stats = IsStaff ? await ReadStatsAsync(rows.Select(r => r.a).ToList(), ct) : null;

        var items = rows.Select(r =>
        {
            var s = stats?[r.a.Id];
            return new AnnouncementListItem(
                r.a.Id, r.a.Title, Excerpt(r.a.Body), r.a.Importance, r.a.IsPinned, r.a.PublishAt, r.a.ExpiresAt,
                StatusOf(r.a, now), BlockRefs(r.a, blocks), r.AttachmentCount, r.IsRead, s?.Read, s?.Audience,
                r.AuthorName, r.a.CreatedAt);
        }).ToList();

        return new PagedResult<AnnouncementListItem>(items, total, page.SafePage, page.SafePageSize);
    }

    public async Task<AnnouncementDetail> GetAsync(Guid id, CancellationToken ct)
    {
        var a = await FindVisibleAsync(id, ct);
        var uid = UserId;
        var attachments = await db.Set<AnnouncementAttachment>().AsNoTracking()
            .Where(x => x.AnnouncementId == id)
            .OrderBy(x => x.CreatedAt)
            .Select(x => new AttachmentDto(x.Id, x.FileName, x.ContentType, x.Size))
            .ToListAsync(ct);
        var isRead = await db.Set<AnnouncementRead>().AnyAsync(r => r.AnnouncementId == id && r.UserId == uid, ct);
        var author = await db.Set<AppUser>().Where(u => u.Id == a.CreatedBy).Select(u => u.FullName).FirstOrDefaultAsync(ct);
        var stats = IsStaff ? (await ReadStatsAsync([a], ct))[a.Id] : null;

        return new AnnouncementDetail(
            a.Id, a.Title, a.Body, a.Importance, a.IsPinned, a.PublishAt, a.ExpiresAt, StatusOf(a, Now),
            BlockRefs(a, await BlockNamesAsync(ct)), attachments, isRead, stats?.Read, stats?.Audience, author,
            a.CreatedAt, a.UpdatedAt);
    }

    /// <summary>Kullanıcının yayında olup henüz açmadığı duyuru sayısı (menü rozeti).</summary>
    public async Task<UnreadCount> UnreadCountAsync(CancellationToken ct)
    {
        var now = Now;
        var uid = UserId;
        var q = await VisibleAsync(ct);
        var count = await q
            .Where(a => a.PublishAt <= now && (a.ExpiresAt == null || a.ExpiresAt > now))
            .CountAsync(a => !db.Set<AnnouncementRead>().Any(r => r.AnnouncementId == a.Id && r.UserId == uid), ct);
        return new UnreadCount(count);
    }

    /// <summary>Duyuruyu okundu olarak işaretler (ilk açılış zamanı saklanır; tekrar çağrı bir şey değiştirmez).</summary>
    public async Task MarkReadAsync(Guid id, CancellationToken ct)
    {
        var a = await FindVisibleAsync(id, ct);
        var uid = UserId;
        if (await db.Set<AnnouncementRead>().AnyAsync(r => r.AnnouncementId == a.Id && r.UserId == uid, ct))
            return;

        db.Add(new AnnouncementRead { AnnouncementId = a.Id, UserId = uid, ReadAt = Now });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Aynı anda gelen ikinci istek: kayıt zaten var (tekil index).
        }
    }

    /// <summary>Hedef kitledeki sakinler ve okuma zamanları (önce okumayanlar).</summary>
    public async Task<IReadOnlyList<AnnouncementReader>> ReadersAsync(Guid id, CancellationToken ct)
    {
        var a = await FindAsync(id, ct);
        var audience = await AudienceAsync(ct);
        var reads = await db.Set<AnnouncementRead>().AsNoTracking()
            .Where(r => r.AnnouncementId == id)
            .ToDictionaryAsync(r => r.UserId, r => r.ReadAt, ct);

        return audience.Members
            .Where(m => audience.Reaches(a, m.UserId))
            .Select(m => new AnnouncementReader(
                m.UserId, m.FullName, m.Email, m.Role,
                audience.UnitsOf(m.UserId),
                reads.TryGetValue(m.UserId, out var at) ? at : null))
            .OrderBy(r => r.ReadAt is not null)
            .ThenBy(r => r.FullName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    // ------------------------------------------------------------------ yazma

    public async Task<AnnouncementDetail> CreateAsync(AnnouncementRequest req, CancellationToken ct)
    {
        var a = new Announcement { SiteId = SiteId };
        await ApplyAsync(a, req, ct);
        db.Add(a);
        await db.SaveChangesAsync(ct);
        return await GetAsync(a.Id, ct);
    }

    public async Task<AnnouncementDetail> UpdateAsync(Guid id, AnnouncementRequest req, CancellationToken ct)
    {
        var a = await db.Set<Announcement>().FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Duyuru bulunamadı.");
        await ApplyAsync(a, req, ct, existingPublishAt: a.PublishAt);
        await db.SaveChangesAsync(ct);
        return await GetAsync(a.Id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var a = await db.Set<Announcement>().FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Duyuru bulunamadı.");
        var attachments = await db.Set<AnnouncementAttachment>().Where(x => x.AnnouncementId == id).ToListAsync(ct);
        db.RemoveRange(attachments);
        db.Remove(a);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<AttachmentDto>> AddAttachmentsAsync(Guid id, IFormFileCollection upload, CancellationToken ct)
    {
        var a = await FindAsync(id, ct);
        if (upload.Count == 0)
            throw new AppValidationException("files", "Dosya seçilmedi.");

        var existing = await db.Set<AnnouncementAttachment>().CountAsync(x => x.AnnouncementId == a.Id, ct);
        if (existing + upload.Count > MaxAttachments)
            throw new AppValidationException("files", $"Bir duyuruya en fazla {MaxAttachments} dosya eklenebilir.");

        var prepared = new List<(IFormFile File, string Name, string Type)>();
        foreach (var f in upload)
        {
            var name = CleanFileName(f.FileName);
            if (!AllowedTypes.TryGetValue(Path.GetExtension(name), out var type))
                throw new AppValidationException("files",
                    $"\"{name}\" desteklenmeyen bir dosya türü. İzin verilenler: PDF, görsel (JPG, PNG, WEBP, GIF), Word, Excel, PowerPoint, TXT.");
            if (f.Length == 0)
                throw new AppValidationException("files", $"\"{name}\" boş bir dosya.");
            if (f.Length > MaxAttachmentBytes)
                throw new AppValidationException("files", $"\"{name}\" 10 MB sınırını aşıyor.");
            prepared.Add((f, name, type));
        }

        var saved = new List<AnnouncementAttachment>();
        try
        {
            foreach (var (file, name, type) in prepared)
            {
                await using var stream = file.OpenReadStream();
                var key = await files.SaveAsync(a.SiteId, stream, ct);
                var att = new AnnouncementAttachment
                {
                    AnnouncementId = a.Id, FileName = name, ContentType = type, Size = file.Length, StorageKey = key,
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

        return saved.Select(x => new AttachmentDto(x.Id, x.FileName, x.ContentType, x.Size)).ToList();
    }

    public async Task DeleteAttachmentAsync(Guid id, Guid attachmentId, CancellationToken ct)
    {
        var att = await db.Set<AnnouncementAttachment>()
            .FirstOrDefaultAsync(x => x.Id == attachmentId && x.AnnouncementId == id, ct)
            ?? throw new NotFoundException("Dosya bulunamadı.");
        db.Remove(att);
        await db.SaveChangesAsync(ct);
    }

    public async Task<(Stream Content, string ContentType, string FileName)> OpenAttachmentAsync(Guid id, Guid attachmentId, CancellationToken ct)
    {
        await FindVisibleAsync(id, ct);
        var att = await db.Set<AnnouncementAttachment>().AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == attachmentId && x.AnnouncementId == id, ct)
            ?? throw new NotFoundException("Dosya bulunamadı.");
        var stream = await files.OpenReadAsync(att.StorageKey, ct) ?? throw new NotFoundException("Dosya bulunamadı.");
        return (stream, att.ContentType, att.FileName);
    }

    // ------------------------------------------------------------------ yardımcılar

    /// <summary>Kullanıcının görebileceği duyurular. Yönetim kadrosu hepsini görür.</summary>
    private async Task<IQueryable<Announcement>> VisibleAsync(CancellationToken ct)
    {
        var q = db.Set<Announcement>().AsNoTracking();
        if (IsStaff) return q;

        var now = Now;
        var myBlocks = (await residency.ListCurrentAsync(UserId, ct)).Select(r => r.BlockId).Distinct().ToList();
        return q.Where(a => a.PublishAt <= now && (a.ExpiresAt == null || a.ExpiresAt > now)
            && (a.BlockIds.Count == 0 || a.BlockIds.Any(b => myBlocks.Contains(b))));
    }

    private async Task<Announcement> FindVisibleAsync(Guid id, CancellationToken ct) =>
        await (await VisibleAsync(ct)).FirstOrDefaultAsync(a => a.Id == id, ct)
        ?? throw new NotFoundException("Duyuru bulunamadı.");

    private async Task<Announcement> FindAsync(Guid id, CancellationToken ct) =>
        await db.Set<Announcement>().AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct)
        ?? throw new NotFoundException("Duyuru bulunamadı.");

    private async Task ApplyAsync(Announcement a, AnnouncementRequest req, CancellationToken ct, DateTimeOffset? existingPublishAt = null)
    {
        var blockIds = (req.BlockIds ?? []).Distinct().ToList();
        if (blockIds.Count > 0)
        {
            var known = (await units.ListBlocksAsync(ct)).Select(b => b.Id).ToHashSet();
            if (blockIds.Any(b => !known.Contains(b)))
                throw new AppValidationException("blockIds", "Seçilen bloklardan bazıları bulunamadı.");
        }

        var publishAt = req.PublishAt ?? existingPublishAt ?? Now;
        if (req.ExpiresAt is { } exp && exp <= publishAt)
            throw new AppValidationException("expiresAt", "Bitiş tarihi yayın tarihinden sonra olmalıdır.");

        a.Title = req.Title.Trim();
        a.Body = req.Body.Trim();
        a.Importance = req.Importance;
        a.IsPinned = req.IsPinned;
        a.PublishAt = publishAt;
        a.ExpiresAt = req.ExpiresAt;
        a.BlockIds = blockIds;
    }

    private sealed record Stats(int Read, int Audience);

    private async Task<Dictionary<Guid, Stats>> ReadStatsAsync(IReadOnlyList<Announcement> list, CancellationToken ct)
    {
        var ids = list.Select(a => a.Id).ToList();
        var audience = await AudienceAsync(ct);
        var reads = await db.Set<AnnouncementRead>().AsNoTracking()
            .Where(r => ids.Contains(r.AnnouncementId))
            .Select(r => new { r.AnnouncementId, r.UserId })
            .ToListAsync(ct);
        var readers = reads.GroupBy(r => r.AnnouncementId).ToDictionary(g => g.Key, g => g.Select(r => r.UserId).ToHashSet());

        return list.ToDictionary(a => a.Id, a =>
        {
            var reached = audience.Members.Where(m => audience.Reaches(a, m.UserId)).Select(m => m.UserId).ToList();
            var who = readers.GetValueOrDefault(a.Id) ?? [];
            return new Stats(reached.Count(who.Contains), reached.Count);
        });
    }

    /// <summary>Duyuruların hedef kitlesi: sitenin aktif kat maliki ve kiracı üyeleri, güncel oturdukları bloklarla.</summary>
    private sealed class Audience(IReadOnlyList<SiteMemberInfo> members, IReadOnlyList<CurrentResidentInfo> residents)
    {
        private readonly ILookup<Guid, CurrentResidentInfo> _byUser = residents.ToLookup(r => r.UserId);

        public IReadOnlyList<SiteMemberInfo> Members { get; } = members;

        public bool Reaches(Announcement a, Guid userId) =>
            a.BlockIds.Count == 0 || _byUser[userId].Any(r => a.BlockIds.Contains(r.BlockId));

        public IReadOnlyList<string> UnitsOf(Guid userId) =>
            _byUser[userId].Select(r => $"{r.BlockName} / {r.UnitNumber}").Distinct().Order().ToList();
    }

    private async Task<Audience> AudienceAsync(CancellationToken ct)
    {
        var members = (await memberships.ListMembersAsync(SiteId, ct))
            .Where(m => m.IsActive && m.Role is SiteRole.Owner or SiteRole.Tenant)
            .ToList();
        return new Audience(members, await residency.ListCurrentAsync(null, ct));
    }

    private async Task<Dictionary<Guid, string>> BlockNamesAsync(CancellationToken ct) =>
        (await units.ListBlocksAsync(ct)).ToDictionary(b => b.Id, b => b.Name);

    private static IReadOnlyList<BlockRef> BlockRefs(Announcement a, Dictionary<Guid, string> names) =>
        a.BlockIds.Where(names.ContainsKey).Select(id => new BlockRef(id, names[id])).ToList();

    private static AnnouncementStatus StatusOf(Announcement a, DateTimeOffset now) =>
        a.PublishAt > now ? AnnouncementStatus.Scheduled
        : a.ExpiresAt is { } e && e <= now ? AnnouncementStatus.Expired
        : AnnouncementStatus.Published;

    private static string Excerpt(string body)
    {
        var flat = string.Join(' ', body.Split((char[])['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)).Trim();
        return flat.Length <= 200 ? flat : flat[..200].TrimEnd() + "…";
    }

    private static string CleanFileName(string? raw)
    {
        var name = Path.GetFileName((raw ?? "").Replace('\\', '/')).Trim();
        name = new string(name.Where(c => !char.IsControl(c) && !Path.GetInvalidFileNameChars().Contains(c)).ToArray());
        if (name.Length == 0) name = "dosya";
        if (name.Length > 255)
        {
            var ext = Path.GetExtension(name);
            name = name[..(255 - ext.Length)] + ext;
        }
        return name;
    }
}
