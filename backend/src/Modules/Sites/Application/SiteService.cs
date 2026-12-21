using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Sites.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.SiteStructure;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.Validation;

namespace Siteteskop.Modules.Sites.Application;

/// <summary>
/// Site kayıtları. Site'nin kendisi tenant olduğundan erişim, X-Site-Id yerine
/// kullanıcının üyelikleri üzerinden kontrol edilir.
/// </summary>
public sealed class SiteService(
    AppDbContext db,
    ICurrentUser currentUser,
    ISiteMembershipResolver memberships)
{
    public async Task<IReadOnlyList<SiteDto>> ListAsync(string? search, CancellationToken ct)
    {
        var q = db.Set<Site>().AsNoTracking();

        if (!currentUser.IsSuperAdmin)
        {
            var ids = await memberships.GetSiteIdsAsync(RequireUserId(), ct);
            q = q.Where(s => ids.Contains(s.Id));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = $"%{search.Trim()}%";
            q = q.Where(x => EF.Functions.ILike(x.Name, s) ||
                             (x.City != null && EF.Functions.ILike(x.City, s)) ||
                             (x.District != null && EF.Functions.ILike(x.District, s)));
        }

        return await ProjectAsync(q.OrderBy(s => s.Name), ct);
    }

    public async Task<SiteDto> GetAsync(Guid id, CancellationToken ct)
    {
        await EnsureCanReadAsync(id, ct);
        return (await ProjectAsync(db.Set<Site>().AsNoTracking().Where(s => s.Id == id), ct)).FirstOrDefault()
            ?? throw new NotFoundException("Site bulunamadı.");
    }

    public async Task<SiteDto> CreateAsync(SiteRequest request, CancellationToken ct)
    {
        var site = new Site();
        Apply(site, request);
        db.Add(site);
        await db.SaveChangesAsync(ct);
        return await GetAsync(site.Id, ct);
    }

    public async Task<SiteDto> UpdateAsync(Guid id, SiteRequest request, CancellationToken ct)
    {
        await EnsureCanManageAsync(id, ct);
        var site = await db.Set<Site>().FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new NotFoundException("Site bulunamadı.");

        // Siteyi pasifleştirme yalnızca SuperAdmin'e açık.
        var isActive = currentUser.IsSuperAdmin ? request.IsActive : site.IsActive;
        Apply(site, request with { IsActive = isActive });
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var site = await db.Set<Site>().FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new NotFoundException("Site bulunamadı.");

        var hasBlocks = await db.Set<Block>().IgnoreQueryFilters()
            .AnyAsync(b => b.SiteId == id && !b.IsDeleted, ct);
        if (hasBlocks)
            throw new ConflictException("Bloğu olan site silinemez. Önce blokları silin.");

        db.Remove(site);
        await db.SaveChangesAsync(ct);
    }

    private async Task EnsureCanReadAsync(Guid siteId, CancellationToken ct)
    {
        if (currentUser.IsSuperAdmin) return;
        if (await memberships.GetRoleAsync(RequireUserId(), siteId, ct) is null)
            throw new NotFoundException("Site bulunamadı.");
    }

    private async Task EnsureCanManageAsync(Guid siteId, CancellationToken ct)
    {
        if (currentUser.IsSuperAdmin) return;
        var role = await memberships.GetRoleAsync(RequireUserId(), siteId, ct);
        if (role is null)
            throw new NotFoundException("Site bulunamadı.");
        if (role != SiteRole.SiteManager)
            throw new ForbiddenException("Site bilgilerini yalnızca site yöneticisi düzenleyebilir.");
    }

    private Guid RequireUserId() => currentUser.UserId ?? throw new UnauthorizedException();

    private static void Apply(Site site, SiteRequest r)
    {
        site.Name = r.Name.Trim();
        site.ManagementType = r.ManagementType;
        site.Address = r.Address?.Trim();
        site.City = r.City?.Trim();
        site.District = r.District?.Trim();
        site.TaxOffice = r.TaxOffice?.Trim();
        site.TaxNumber = r.TaxNumber?.Trim();
        site.Iban = IbanRules.Normalize(r.Iban);
        site.Phone = PhoneRules.Normalize(r.Phone);
        site.Email = r.Email?.Trim();
        site.IsActive = r.IsActive;
    }

    /// <summary>
    /// Siteleri blok/birim sayılarıyla döndürür. Sayımlar aktif site filtresinden bağımsız olmalı,
    /// bu yüzden ayrı sorguda <c>IgnoreQueryFilters</c> ile yapılır (aynı sorguda kullanmak
    /// sitelerin soft-delete filtresini de kapatırdı). Erişim kontrolü çağıran tarafta yapılmıştır.
    /// </summary>
    private async Task<List<SiteDto>> ProjectAsync(IQueryable<Site> q, CancellationToken ct)
    {
        var sites = await q.ToListAsync(ct);
        var ids = sites.Select(s => s.Id).ToList();

        var blockCounts = await db.Set<Block>().IgnoreQueryFilters()
            .Where(b => ids.Contains(b.SiteId) && !b.IsDeleted)
            .GroupBy(b => b.SiteId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var unitCounts = await db.Set<Unit>().IgnoreQueryFilters()
            .Where(u => ids.Contains(u.SiteId) && !u.IsDeleted)
            .GroupBy(u => u.SiteId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return sites.Select(s => new SiteDto(
            s.Id, s.Name, s.ManagementType, s.Address, s.City, s.District,
            s.TaxOffice, s.TaxNumber, s.Iban, s.Phone, s.Email, s.IsActive,
            blockCounts.GetValueOrDefault(s.Id), unitCounts.GetValueOrDefault(s.Id),
            s.CreatedAt)).ToList();
    }
}

/// <summary><see cref="ISiteDirectory"/> uygulaması: diğer modüllerin site bilgisine erişimi.</summary>
internal sealed class SiteDirectory(AppDbContext db) : ISiteDirectory
{
    public Task<bool> ExistsAsync(Guid siteId, CancellationToken ct = default) =>
        db.Set<Site>().AnyAsync(s => s.Id == siteId, ct);

    public async Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(IEnumerable<Guid> siteIds, CancellationToken ct = default)
    {
        var ids = siteIds.Distinct().ToList();
        if (ids.Count == 0) return new Dictionary<Guid, string>();
        return await db.Set<Site>().AsNoTracking()
            .Where(s => ids.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Name, ct);
    }

    public Task<SiteHeaderInfo?> GetHeaderAsync(Guid siteId, CancellationToken ct = default) =>
        db.Set<Site>().AsNoTracking()
            .Where(s => s.Id == siteId)
            .Select(s => new SiteHeaderInfo(s.Name, s.Address, s.District, s.City))
            .FirstOrDefaultAsync(ct);
}

/// <summary><see cref="IUnitDirectory"/> uygulaması: diğer modüllerin bağımsız bölüm bilgisine erişimi (site filtreli).</summary>
internal sealed class UnitDirectory(AppDbContext db) : IUnitDirectory
{
    public IReadOnlyList<string> UnitTypes { get; } = Enum.GetNames<UnitType>();

    public async Task<IReadOnlyList<UnitInfo>> ListAsync(IReadOnlyCollection<Guid>? ids = null, CancellationToken ct = default)
    {
        var q = db.Set<Unit>().AsNoTracking();
        if (ids is not null) q = q.Where(u => ids.Contains(u.Id));

        var rows = await q
            .Select(u => new
            {
                u.Id, u.BlockId, BlockName = u.Block.Name, u.Number, u.Floor, u.Type,
                u.GrossArea, u.NetArea, u.LandShareNumerator, u.LandShareDenominator,
            })
            .ToListAsync(ct);

        // Numara doğal sırayla (2 < 10) sıralanır; SQL'de metin sıralaması bunu yapamaz.
        return rows
            .OrderBy(u => u.BlockName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(u => u.Floor)
            .ThenBy(u => int.TryParse(u.Number, out var n) ? n : int.MaxValue)
            .ThenBy(u => u.Number, StringComparer.OrdinalIgnoreCase)
            .Select(u => new UnitInfo(u.Id, u.BlockId, u.BlockName, u.Number, u.Floor, u.Type.ToString(),
                u.GrossArea, u.NetArea, u.LandShareNumerator, u.LandShareDenominator))
            .ToList();
    }

    public async Task<IReadOnlyList<BlockInfo>> ListBlocksAsync(CancellationToken ct = default)
    {
        var rows = await db.Set<Block>().AsNoTracking().Select(b => new BlockInfo(b.Id, b.Name)).ToListAsync(ct);
        return rows.OrderBy(b => b.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
}
