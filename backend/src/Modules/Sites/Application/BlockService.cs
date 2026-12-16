using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Sites.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Sites.Application;

/// <summary>Aktif sitenin blokları (site filtresi otomatik uygulanır).</summary>
public sealed class BlockService(AppDbContext db)
{
    public Task<List<BlockDto>> ListAsync(CancellationToken ct) =>
        db.Set<Block>().AsNoTracking()
            .OrderBy(b => b.Name)
            .Select(b => new BlockDto(b.Id, b.Name, b.FloorCount, b.Description, b.Units.Count(u => !u.IsDeleted)))
            .ToListAsync(ct);

    public async Task<BlockDto> GetAsync(Guid id, CancellationToken ct) =>
        await db.Set<Block>().AsNoTracking()
            .Where(b => b.Id == id)
            .Select(b => new BlockDto(b.Id, b.Name, b.FloorCount, b.Description, b.Units.Count(u => !u.IsDeleted)))
            .FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("Blok bulunamadı.");

    public async Task<BlockDto> CreateAsync(BlockRequest request, CancellationToken ct)
    {
        await EnsureUniqueNameAsync(request.Name, null, ct);
        var block = new Block
        {
            Name = request.Name.Trim(),
            FloorCount = request.FloorCount,
            Description = request.Description?.Trim(),
        };
        db.Add(block);
        await db.SaveChangesAsync(ct);
        return new BlockDto(block.Id, block.Name, block.FloorCount, block.Description, 0);
    }

    public async Task<BlockDto> UpdateAsync(Guid id, BlockRequest request, CancellationToken ct)
    {
        var block = await db.Set<Block>().FirstOrDefaultAsync(b => b.Id == id, ct)
            ?? throw new NotFoundException("Blok bulunamadı.");
        await EnsureUniqueNameAsync(request.Name, id, ct);

        block.Name = request.Name.Trim();
        block.FloorCount = request.FloorCount;
        block.Description = request.Description?.Trim();
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var block = await db.Set<Block>().FirstOrDefaultAsync(b => b.Id == id, ct)
            ?? throw new NotFoundException("Blok bulunamadı.");

        if (await db.Set<Unit>().AnyAsync(u => u.BlockId == id, ct))
            throw new ConflictException("Bağımsız bölümü olan blok silinemez. Önce bölümleri silin.");

        db.Remove(block);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Seçili blokları siler; içinde bağımsız bölüm olan blok varsa hiçbiri silinmez.</summary>
    public async Task<BulkDeleteResult> BulkDeleteAsync(BulkDeleteRequest request, CancellationToken ct)
    {
        var ids = request.DistinctIds();
        var blocks = await db.Set<Block>().Where(b => ids.Contains(b.Id)).ToListAsync(ct);
        if (blocks.Count != ids.Count)
            throw new NotFoundException("Seçilen bloklardan bazıları bulunamadı.");

        var nonEmpty = await db.Set<Block>().Where(b => ids.Contains(b.Id) && b.Units.Any(u => !u.IsDeleted))
            .Select(b => b.Name).ToListAsync(ct);
        if (nonEmpty.Count > 0)
            throw new ConflictException($"Bağımsız bölümü olan bloklar silinemez: {string.Join(", ", nonEmpty)}. Önce bölümleri silin.");

        db.RemoveRange(blocks);
        await db.SaveChangesAsync(ct);
        return new BulkDeleteResult(blocks.Count);
    }

    private async Task EnsureUniqueNameAsync(string name, Guid? exceptId, CancellationToken ct)
    {
        var normalized = name.Trim().ToLower();
        if (await db.Set<Block>().AnyAsync(b => b.Name.ToLower() == normalized && b.Id != exceptId, ct))
            throw new ConflictException($"'{name.Trim()}' adında bir blok zaten var.");
    }
}
