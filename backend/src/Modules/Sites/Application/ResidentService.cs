using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Sites.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Sites.Application;

/// <summary>
/// Sakin ↔ bağımsız bölüm bağı (malik/kiracı). Site filtresi otomatik uygulanır;
/// kullanıcının siteye üye olup olmadığı <see cref="ISiteMembershipResolver"/> ile doğrulanır.
/// </summary>
public sealed class ResidentService(AppDbContext db, ISiteMembershipResolver memberships)
{
    public async Task<IReadOnlyList<ResidentDto>> ListAsync(ResidentListQuery query, CancellationToken ct)
    {
        var q = db.Set<UnitResident>().AsNoTracking().AsQueryable();
        if (query.UnitId is { } unitId) q = q.Where(r => r.UnitId == unitId);
        if (query.UserId is { } userId) q = q.Where(r => r.UserId == userId);
        if (!query.IncludePast) q = q.Where(r => r.MoveOutDate == null);

        return await Project(q).ToListAsync(ct);
    }

    public async Task<ResidentDto> CreateAsync(CreateResidentRequest request, CancellationToken ct)
    {
        var unit = await db.Set<Unit>().AsNoTracking().FirstOrDefaultAsync(u => u.Id == request.UnitId, ct)
            ?? throw new AppValidationException("unitId", "Bağımsız bölüm bulunamadı.");

        if (await memberships.GetRoleAsync(request.UserId, unit.SiteId, ct) is null)
            throw new AppValidationException("userId", "Kullanıcı sitenin aktif bir üyesi değil. Önce üye olarak ekleyin.");

        if (request.MoveOutDate is null)
            await EnsureNoActiveDuplicateAsync(request.UnitId, request.UserId, null, ct);

        var resident = new UnitResident
        {
            SiteId = unit.SiteId,
            UnitId = unit.Id,
            UserId = request.UserId,
            Type = request.Type,
            MoveInDate = request.MoveInDate,
            MoveOutDate = request.MoveOutDate,
        };
        db.Add(resident);
        await db.SaveChangesAsync(ct);
        return await GetAsync(resident.Id, ct);
    }

    public async Task<ResidentDto> UpdateAsync(Guid id, UpdateResidentRequest request, CancellationToken ct)
    {
        var resident = await db.Set<UnitResident>().FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException("Sakin kaydı bulunamadı.");

        if (request.MoveOutDate is null)
        {
            // Kapalı bir kaydı yeniden güncel yapmak, kullanıcının hâlâ üye olmasını gerektirir.
            if (resident.MoveOutDate is not null &&
                await memberships.GetRoleAsync(resident.UserId, resident.SiteId, ct) is null)
                throw new AppValidationException("moveOutDate", "Kullanıcı artık sitenin üyesi değil; kayıt yeniden güncel yapılamaz.");

            await EnsureNoActiveDuplicateAsync(resident.UnitId, resident.UserId, id, ct);
        }

        resident.Type = request.Type;
        resident.MoveInDate = request.MoveInDate;
        resident.MoveOutDate = request.MoveOutDate;
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var resident = await db.Set<UnitResident>().FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException("Sakin kaydı bulunamadı.");
        db.Remove(resident);
        await db.SaveChangesAsync(ct);
    }

    public async Task<BulkDeleteResult> BulkDeleteAsync(BulkDeleteRequest request, CancellationToken ct)
    {
        var ids = request.DistinctIds();
        var rows = await db.Set<UnitResident>().Where(r => ids.Contains(r.Id)).ToListAsync(ct);
        if (rows.Count != ids.Count)
            throw new NotFoundException("Seçilen sakin kayıtlarından bazıları bulunamadı.");

        db.RemoveRange(rows);
        await db.SaveChangesAsync(ct);
        return new BulkDeleteResult(rows.Count);
    }

    private async Task<ResidentDto> GetAsync(Guid id, CancellationToken ct) =>
        await Project(db.Set<UnitResident>().AsNoTracking().Where(r => r.Id == id)).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("Sakin kaydı bulunamadı.");

    private async Task EnsureNoActiveDuplicateAsync(Guid unitId, Guid userId, Guid? exceptId, CancellationToken ct)
    {
        if (await db.Set<UnitResident>().AnyAsync(r =>
                r.UnitId == unitId && r.UserId == userId && r.MoveOutDate == null && r.Id != exceptId, ct))
            throw new ConflictException("Bu kullanıcı bu bağımsız bölümde zaten güncel sakin olarak kayıtlı.");
    }

    private IQueryable<ResidentDto> Project(IQueryable<UnitResident> q) =>
        from r in q
        join u in db.Set<AppUser>().AsNoTracking() on r.UserId equals u.Id
        orderby r.Unit.Block.Name, r.Unit.Floor, r.Unit.Number, r.Type, u.FullName
        select new ResidentDto(
            r.Id, r.UnitId, r.Unit.BlockId, r.Unit.Block.Name, r.Unit.Number, r.Unit.Floor,
            u.Id, u.FullName, u.Email!, u.PhoneNumber, r.Type, r.MoveInDate, r.MoveOutDate);
}

/// <summary>
/// <see cref="ISiteResidency"/> uygulaması. Üyesi siteden çıkarılan kullanıcının güncel sakinlikleri
/// silinmez, çıkış tarihi verilerek kapatılır: ileride tahakkuk/cari geçmişi bu kayıtlara dayanacak.
/// </summary>
internal sealed class SiteResidency(AppDbContext db) : ISiteResidency
{
    /// <summary>Türkiye sabit UTC+3 kullanır; "bugün" sunucunun saat diliminden bağımsızdır.</summary>
    internal static DateOnly TodayInTurkey() => DayInTurkey(DateTimeOffset.UtcNow);

    private static DateOnly DayInTurkey(DateTimeOffset instant) =>
        DateOnly.FromDateTime(instant.ToOffset(TimeSpan.FromHours(3)).DateTime);

    public async Task<int> EndResidenciesAsync(Guid siteId, IReadOnlyCollection<Guid> userIds, CancellationToken ct = default)
    {
        if (userIds.Count == 0) return 0;

        var rows = await db.Set<UnitResident>()
            .Where(r => r.SiteId == siteId && userIds.Contains(r.UserId) && r.MoveOutDate == null)
            .ToListAsync(ct);

        var today = TodayInTurkey();
        foreach (var r in rows)
            r.MoveOutDate = r.MoveInDate is { } moveIn && moveIn > today ? moveIn : today;
        return rows.Count;
    }

    public async Task<IReadOnlyList<CurrentResidentInfo>> ListCurrentAsync(Guid? userId = null, CancellationToken ct = default)
    {
        var today = TodayInTurkey();
        var q = db.Set<UnitResident>().AsNoTracking().Where(r => r.MoveOutDate == null || r.MoveOutDate > today);
        if (userId is { } uid) q = q.Where(r => r.UserId == uid);
        return await q
            .Select(r => new CurrentResidentInfo(r.UserId, r.UnitId, r.Unit.BlockId, r.Unit.Block.Name, r.Unit.Number, r.Type == ResidencyType.Owner, r.MoveInDate,
                r.UpdatedAt ?? r.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyDictionary<DateTimeOffset, IReadOnlyList<CurrentResidentInfo>>> ListAtAsync(
        IReadOnlyCollection<DateTimeOffset> instants, CancellationToken ct = default)
    {
        if (instants.Count == 0) return new Dictionary<DateTimeOffset, IReadOnlyList<CurrentResidentInfo>>();

        var last = instants.Max().ToUniversalTime();
        var firstDay = DayInTurkey(instants.Min());
        var rows = await db.Set<UnitResident>().AsNoTracking()
            .Where(r => r.CreatedAt <= last && (r.MoveOutDate == null || r.MoveOutDate > firstDay))
            .Select(r => new
            {
                r.CreatedAt,
                r.MoveOutDate,
                Info = new CurrentResidentInfo(r.UserId, r.UnitId, r.Unit.BlockId, r.Unit.Block.Name, r.Unit.Number,
                    r.Type == ResidencyType.Owner, r.MoveInDate, r.UpdatedAt ?? r.CreatedAt),
            })
            .ToListAsync(ct);

        return instants.Distinct().ToDictionary(at => at, at =>
        {
            var day = DayInTurkey(at);
            return (IReadOnlyList<CurrentResidentInfo>)
                [.. rows.Where(r => r.CreatedAt <= at && (r.MoveOutDate is null || r.MoveOutDate > day)).Select(r => r.Info)];
        });
    }
}
