using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Sites.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.SiteStructure;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Sites.Application;

/// <summary>Aktif sitenin bağımsız bölümleri (site filtresi otomatik uygulanır).</summary>
public sealed class UnitService(AppDbContext db, IEnumerable<IUnitDeletionGuard> deletionGuards)
{
    public async Task<PagedResult<UnitDto>> ListAsync(UnitListQuery query, CancellationToken ct)
    {
        var page = new PageQuery(query.Page, query.PageSize);
        var q = db.Set<Unit>().AsNoTracking();

        if (query.BlockId is { } blockId) q = q.Where(u => u.BlockId == blockId);
        if (query.Type is { } type) q = q.Where(u => u.Type == type);
        if (query.Floor is { } floor) q = q.Where(u => u.Floor == floor);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = $"%{query.Search.Trim()}%";
            q = q.Where(u => EF.Functions.ILike(u.Number, s) || EF.Functions.ILike(u.Block.Name, s));
        }

        var total = await q.CountAsync(ct);
        var items = await q
            .OrderBy(u => u.Block.Name).ThenBy(u => u.Floor).ThenBy(u => u.Number.Length).ThenBy(u => u.Number)
            .Skip(page.Skip).Take(page.SafePageSize)
            .Select(ToDtoExpr)
            .ToListAsync(ct);

        return new PagedResult<UnitDto>(items, total, page.SafePage, page.SafePageSize);
    }

    public async Task<UnitDto> GetAsync(Guid id, CancellationToken ct) =>
        await db.Set<Unit>().AsNoTracking().Where(u => u.Id == id).Select(ToDtoExpr).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("Bağımsız bölüm bulunamadı.");

    public async Task<UnitDto> CreateAsync(UnitRequest request, CancellationToken ct)
    {
        var block = await FindBlockAsync(request.BlockId, ct);
        await EnsureUniqueNumberAsync(block.Id, request.Number, null, ct);

        var unit = new Unit { BlockId = block.Id, SiteId = block.SiteId };
        Apply(unit, request);
        db.Add(unit);
        await db.SaveChangesAsync(ct);
        return await GetAsync(unit.Id, ct);
    }

    public async Task<UnitDto> UpdateAsync(Guid id, UnitRequest request, CancellationToken ct)
    {
        var unit = await db.Set<Unit>().FirstOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new NotFoundException("Bağımsız bölüm bulunamadı.");
        var block = await FindBlockAsync(request.BlockId, ct);
        await EnsureUniqueNumberAsync(block.Id, request.Number, id, ct);

        unit.BlockId = block.Id;
        Apply(unit, request);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var unit = await db.Set<Unit>().FirstOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new NotFoundException("Bağımsız bölüm bulunamadı.");
        await EnsureCanDeleteAsync([id], ct);
        db.RemoveRange(await db.Set<UnitResident>().Where(r => r.UnitId == id).ToListAsync(ct));
        db.Remove(unit);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Seçili bağımsız bölümleri (ve sakin kayıtlarını) tek işlemde siler.</summary>
    public async Task<BulkDeleteResult> BulkDeleteAsync(BulkDeleteRequest request, CancellationToken ct)
    {
        var ids = request.DistinctIds();
        var units = await db.Set<Unit>().Where(u => ids.Contains(u.Id)).ToListAsync(ct);
        if (units.Count != ids.Count)
            throw new NotFoundException("Seçilen bağımsız bölümlerden bazıları bulunamadı.");
        await EnsureCanDeleteAsync(ids, ct);

        db.RemoveRange(await db.Set<UnitResident>().Where(r => ids.Contains(r.UnitId)).ToListAsync(ct));
        db.RemoveRange(units);
        await db.SaveChangesAsync(ct);
        return new BulkDeleteResult(units.Count);
    }

    /// <summary>Bölüme bağlı kayıt tutan modüllere (ör. tahakkuk) silmeden önce sorar.</summary>
    private async Task EnsureCanDeleteAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        foreach (var guard in deletionGuards)
            await guard.EnsureCanDeleteAsync(ids, ct);
    }

    /// <summary>Bir blokta kat aralığı × kat başına birim kadar bağımsız bölüm oluşturur.</summary>
    public async Task<BulkCreateUnitsResponse> BulkCreateAsync(Guid blockId, BulkCreateUnitsRequest request, CancellationToken ct)
    {
        var block = await FindBlockAsync(blockId, ct);
        var existing = (await db.Set<Unit>().Where(u => u.BlockId == blockId).Select(u => u.Number).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var next = request.StartNumber ?? (existing
            .Select(n => int.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : 0)
            .DefaultIfEmpty(0).Max() + 1);

        var units = new List<Unit>();
        for (var floor = request.FromFloor; floor <= request.ToFloor; floor++)
        {
            for (var i = 1; i <= request.UnitsPerFloor; i++)
            {
                var number = request.Numbering == UnitNumbering.Sequential
                    ? (next++).ToString(CultureInfo.InvariantCulture)
                    : FloorBasedNumber(floor, i);

                units.Add(new Unit
                {
                    SiteId = block.SiteId,
                    BlockId = block.Id,
                    Number = number,
                    Floor = floor,
                    Type = request.Type,
                    GrossArea = request.GrossArea,
                    NetArea = request.NetArea,
                    RoomCount = request.RoomCount?.Trim(),
                });
            }
        }

        var conflicts = units.Select(u => u.Number).Where(existing.Contains).ToList();
        if (conflicts.Count > 0)
            throw new ConflictException(
                $"Blokta zaten var olan numaralar: {string.Join(", ", conflicts.Take(20))}" +
                (conflicts.Count > 20 ? $" ve {conflicts.Count - 20} tane daha" : ""));

        db.AddRange(units);
        await db.SaveChangesAsync(ct);

        var dtos = units.Select(u => new UnitDto(u.Id, block.Id, block.Name, u.Number, u.Floor, u.Type,
            u.GrossArea, u.NetArea, null, null, u.RoomCount, null)).ToList();
        return new BulkCreateUnitsResponse(dtos.Count, dtos);
    }

    /// <summary>Birim sayıları, alanlar ve arsa payı tutarlılığı.</summary>
    public async Task<UnitSummaryDto> GetSummaryAsync(CancellationToken ct)
    {
        var units = await db.Set<Unit>().AsNoTracking()
            .Select(u => new { u.Type, u.GrossArea, u.NetArea, u.LandShareNumerator, u.LandShareDenominator })
            .ToListAsync(ct);

        var withShare = units.Where(u => u.LandShareNumerator is not null && u.LandShareDenominator is not null).ToList();
        var denominators = withShare.Select(u => u.LandShareDenominator!.Value).Distinct().Order().ToList();
        var total = withShare.Sum(u => (decimal)u.LandShareNumerator!.Value / u.LandShareDenominator!.Value);
        total = Math.Round(total, 6);

        var without = units.Count - withShare.Count;
        string? warning = null;
        if (units.Count == 0) warning = null;
        else if (without > 0) warning = $"{without} bağımsız bölümde arsa payı girilmemiş.";
        else if (total != 1m) warning = $"Arsa payları toplamı 1 değil ({total:0.######}).";

        var isConsistent = units.Count > 0 && without == 0 && total == 1m;

        return new UnitSummaryDto(
            units.Count,
            units.GroupBy(u => u.Type).ToDictionary(g => g.Key, g => g.Count()),
            units.Sum(u => u.GrossArea ?? 0),
            units.Sum(u => u.NetArea ?? 0),
            new LandShareSummary(withShare.Count, without, denominators, total, isConsistent, warning));
    }

    internal static string FloorBasedNumber(int floor, int index) => floor switch
    {
        > 0 => (floor * 100 + index).ToString(CultureInfo.InvariantCulture),
        0 => $"Z{index}",
        _ => $"B{-floor}-{index}",
    };

    private async Task<Block> FindBlockAsync(Guid blockId, CancellationToken ct) =>
        await db.Set<Block>().AsNoTracking().FirstOrDefaultAsync(b => b.Id == blockId, ct)
        ?? throw new AppValidationException("blockId", "Blok bulunamadı.");

    private async Task EnsureUniqueNumberAsync(Guid blockId, string number, Guid? exceptId, CancellationToken ct)
    {
        var normalized = number.Trim().ToLower();
        if (await db.Set<Unit>().AnyAsync(u => u.BlockId == blockId && u.Number.ToLower() == normalized && u.Id != exceptId, ct))
            throw new ConflictException($"Bu blokta '{number.Trim()}' numaralı bağımsız bölüm zaten var.");
    }

    private static void Apply(Unit unit, UnitRequest r)
    {
        unit.Number = r.Number.Trim();
        unit.Floor = r.Floor;
        unit.Type = r.Type;
        unit.GrossArea = r.GrossArea;
        unit.NetArea = r.NetArea;
        unit.LandShareNumerator = r.LandShareNumerator;
        unit.LandShareDenominator = r.LandShareDenominator;
        unit.RoomCount = r.RoomCount?.Trim();
        unit.Notes = r.Notes?.Trim();
    }

    private static readonly System.Linq.Expressions.Expression<Func<Unit, UnitDto>> ToDtoExpr = u => new UnitDto(
        u.Id, u.BlockId, u.Block.Name, u.Number, u.Floor, u.Type, u.GrossArea, u.NetArea,
        u.LandShareNumerator, u.LandShareDenominator, u.RoomCount, u.Notes);
}
