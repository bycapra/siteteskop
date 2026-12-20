using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Identity.Domain;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;

namespace Siteteskop.Modules.Identity.Infrastructure;

internal sealed class SiteMembershipResolver(AppDbContext db) : ISiteMembershipResolver
{
    public async Task<SiteRole?> GetRoleAsync(Guid userId, Guid siteId, CancellationToken ct = default) =>
        await db.Set<SiteMembership>()
            .AsNoTracking()
            .Where(m => m.UserId == userId && m.SiteId == siteId && m.User.IsActive)
            .Select(m => (SiteRole?)m.Role)
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<Guid>> GetSiteIdsAsync(Guid userId, CancellationToken ct = default) =>
        await db.Set<SiteMembership>()
            .AsNoTracking()
            .Where(m => m.UserId == userId)
            .Select(m => m.SiteId)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SiteMemberInfo>> ListMembersAsync(Guid siteId, CancellationToken ct = default) =>
        await db.Set<SiteMembership>()
            .AsNoTracking()
            .Where(m => m.SiteId == siteId)
            .OrderBy(m => m.User.FullName)
            .Select(m => new SiteMemberInfo(m.UserId, m.User.FullName, m.User.Email ?? "", m.Role, m.User.IsActive))
            .ToListAsync(ct);
}
