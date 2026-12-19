using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Identity.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.Validation;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Identity.Application;

/// <summary>
/// Aktif sitenin üyelerini yönetir. Siteden çıkarılan üyenin güncel sakin kayıtları
/// aynı işlemde kapatılır (<see cref="ISiteResidency"/>).
/// </summary>
public sealed class MemberService(
    AppDbContext db,
    UserManager<AppUser> users,
    ITenantContext tenant,
    ICurrentUser currentUser,
    ISiteResidency residency)
{
    private Guid SiteId => tenant.SiteId ?? throw new AppValidationException("siteId", "Aktif site seçilmedi.");

    public async Task<IReadOnlyList<MemberDto>> ListAsync(SiteRole? role, string? search, CancellationToken ct)
    {
        var q = db.Set<SiteMembership>().AsNoTracking().Where(m => m.SiteId == SiteId);
        if (role is not null)
            q = q.Where(m => m.Role == role);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = $"%{search.Trim()}%";
            q = q.Where(m => EF.Functions.ILike(m.User.FullName, s) || EF.Functions.ILike(m.User.Email!, s));
        }

        return await q.OrderBy(m => m.Role).ThenBy(m => m.User.FullName)
            .Select(m => new MemberDto(
                m.Id, m.UserId, m.User.Email!, m.User.FullName, m.User.PhoneNumber,
                m.Role, m.User.IsActive, m.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<MemberDto> AddAsync(AddMemberRequest request, CancellationToken ct)
    {
        var siteId = SiteId;
        var email = request.Email.Trim();
        var user = await users.FindByEmailAsync(email);

        if (user is null)
        {
            var errors = new Dictionary<string, string[]>();
            if (string.IsNullOrWhiteSpace(request.FullName))
                errors["fullName"] = ["Yeni kullanıcı için ad soyad zorunludur."];
            if (string.IsNullOrWhiteSpace(request.Password))
                errors["password"] = ["Yeni kullanıcı için şifre zorunludur."];
            if (errors.Count > 0)
                throw new AppValidationException(errors);

            user = new AppUser
            {
                UserName = email,
                Email = email,
                FullName = request.FullName!.Trim(),
                PhoneNumber = PhoneRules.Normalize(request.PhoneNumber),
                EmailConfirmed = true,
            };
            (await users.CreateAsync(user, request.Password!)).ThrowIfFailed();
        }
        else if (await db.Set<SiteMembership>().AnyAsync(m => m.UserId == user.Id && m.SiteId == siteId, ct))
        {
            throw new ConflictException("Bu kullanıcı zaten sitenin üyesi.");
        }

        var membership = new SiteMembership { UserId = user.Id, SiteId = siteId, Role = request.Role };
        db.Set<SiteMembership>().Add(membership);
        await db.SaveChangesAsync(ct);

        return new MemberDto(membership.Id, user.Id, user.Email!, user.FullName, user.PhoneNumber,
            membership.Role, user.IsActive, membership.CreatedAt);
    }

    public async Task<MemberDto> UpdateAsync(Guid membershipId, UpdateMemberRequest request, CancellationToken ct)
    {
        var membership = await FindAsync(membershipId, ct);
        GuardSelf(membership);

        if (membership.Role == SiteRole.SiteManager && request.Role != SiteRole.SiteManager)
            await GuardLastManagerAsync(membership, ct);

        membership.Role = request.Role;
        await db.SaveChangesAsync(ct);

        var u = membership.User;
        return new MemberDto(membership.Id, u.Id, u.Email!, u.FullName, u.PhoneNumber,
            membership.Role, u.IsActive, membership.CreatedAt);
    }

    public async Task RemoveAsync(Guid membershipId, CancellationToken ct)
    {
        var membership = await FindAsync(membershipId, ct);
        GuardSelf(membership);

        if (membership.Role == SiteRole.SiteManager)
            await GuardLastManagerAsync(membership, ct);

        await residency.EndResidenciesAsync(membership.SiteId, [membership.UserId], ct);
        db.Remove(membership);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Seçili üyeleri siteden çıkarır (hep-ya-da-hiç). Tekli çıkarmadaki korumalar geçerlidir.</summary>
    public async Task<BulkDeleteResult> BulkRemoveAsync(BulkDeleteRequest request, CancellationToken ct)
    {
        var siteId = SiteId;
        var ids = request.DistinctIds();
        var memberships = await db.Set<SiteMembership>().Where(m => m.SiteId == siteId && ids.Contains(m.Id)).ToListAsync(ct);
        if (memberships.Count != ids.Count)
            throw new NotFoundException("Seçilen üyelerden bazıları bulunamadı.");

        if (!currentUser.IsSuperAdmin)
        {
            if (memberships.Any(m => m.UserId == currentUser.UserId))
                throw new ConflictException("Kendi üyeliğinizi kaldıramazsınız.");

            if (memberships.Any(m => m.Role == SiteRole.SiteManager))
            {
                var remainingManagers = await db.Set<SiteMembership>().CountAsync(m =>
                    m.SiteId == siteId && m.Role == SiteRole.SiteManager && !ids.Contains(m.Id), ct);
                if (remainingManagers == 0)
                    throw new ConflictException("Sitenin son yöneticisi kaldırılamaz.");
            }
        }

        await residency.EndResidenciesAsync(siteId, memberships.Select(m => m.UserId).ToList(), ct);
        db.RemoveRange(memberships);
        await db.SaveChangesAsync(ct);
        return new BulkDeleteResult(memberships.Count);
    }

    private async Task<SiteMembership> FindAsync(Guid id, CancellationToken ct) =>
        await db.Set<SiteMembership>().Include(m => m.User)
            .FirstOrDefaultAsync(m => m.Id == id && m.SiteId == SiteId, ct)
        ?? throw new NotFoundException("Üyelik bulunamadı.");

    private void GuardSelf(SiteMembership membership)
    {
        if (membership.UserId == currentUser.UserId && !currentUser.IsSuperAdmin)
            throw new ConflictException("Kendi üyeliğinizi değiştiremezsiniz.");
    }

    private async Task GuardLastManagerAsync(SiteMembership membership, CancellationToken ct)
    {
        if (currentUser.IsSuperAdmin) return;

        var otherManagers = await db.Set<SiteMembership>().CountAsync(m =>
            m.SiteId == membership.SiteId && m.Role == SiteRole.SiteManager && m.Id != membership.Id, ct);
        if (otherManagers == 0)
            throw new ConflictException("Sitenin son yöneticisi kaldırılamaz.");
    }
}
