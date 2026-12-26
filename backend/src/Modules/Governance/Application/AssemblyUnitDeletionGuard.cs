using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Governance.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.SiteStructure;

namespace Siteteskop.Modules.Governance.Application;

/// <summary>Bir toplantının malik listesinde olan bağımsız bölümün silinmesini engeller.</summary>
internal sealed class AssemblyUnitDeletionGuard(AppDbContext db) : IUnitDeletionGuard
{
    public async Task EnsureCanDeleteAsync(IReadOnlyCollection<Guid> unitIds, CancellationToken ct = default)
    {
        if (await db.Set<AssemblyUnit>().AnyAsync(u => unitIds.Contains(u.UnitId), ct))
            throw new ConflictException("Genel kurul malik listesinde bulunan bağımsız bölüm silinemez.");
    }
}
