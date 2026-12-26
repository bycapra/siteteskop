using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Governance.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.SiteStructure;

namespace Siteteskop.Modules.Governance.Application;

/// <summary>Anket oyu olan bağımsız bölümün silinmesini engeller (sonuçlar değişmesin).</summary>
internal sealed class PollUnitDeletionGuard(AppDbContext db) : IUnitDeletionGuard
{
    public async Task EnsureCanDeleteAsync(IReadOnlyCollection<Guid> unitIds, CancellationToken ct = default)
    {
        if (await db.Set<PollVote>().AnyAsync(v => unitIds.Contains(v.UnitId), ct))
            throw new ConflictException("Anket oyu bulunan bağımsız bölüm silinemez.");
    }
}
