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

/// <summary>Sistem geneli kullanıcı yönetimi (yalnızca SuperAdmin).</summary>
public sealed class UserService(
    AppDbContext db,
    UserManager<AppUser> users,
    ISiteDirectory sites,
    ICurrentUser currentUser)
{
    public async Task<PagedResult<UserDto>> ListAsync(UserListQuery query, CancellationToken ct)
    {
        var page = new PageQuery(query.Page, query.PageSize);
        var q = db.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = $"%{query.Search.Trim()}%";
            q = q.Where(u => EF.Functions.ILike(u.FullName, s) ||
                             EF.Functions.ILike(u.Email!, s) ||
                             (u.PhoneNumber != null && EF.Functions.ILike(u.PhoneNumber, s)));
        }

        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(u => u.FullName)
            .Skip(page.Skip).Take(page.SafePageSize)
            .ToListAsync(ct);

        var superAdminIds = await GetSuperAdminIdsAsync(ct);
        return new PagedResult<UserDto>(
            items.Select(u => ToDto(u, superAdminIds.Contains(u.Id))).ToList(),
            total, page.SafePage, page.SafePageSize);
    }

    public async Task<UserDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(id.ToString()) ?? throw new NotFoundException("Kullanıcı bulunamadı.");
        var isSuperAdmin = await users.IsInRoleAsync(user, SystemRoles.SuperAdmin);

        var memberships = await db.Set<SiteMembership>().AsNoTracking()
            .Where(m => m.UserId == id)
            .Select(m => new { m.SiteId, m.Role })
            .ToListAsync(ct);
        var names = await sites.GetNamesAsync(memberships.Select(m => m.SiteId), ct);

        return new UserDetailDto(
            ToDto(user, isSuperAdmin),
            memberships.Where(m => names.ContainsKey(m.SiteId))
                .Select(m => new MembershipSummary(m.SiteId, names[m.SiteId], m.Role))
                .OrderBy(m => m.SiteName)
                .ToList());
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken ct)
    {
        var user = new AppUser
        {
            UserName = request.Email.Trim(),
            Email = request.Email.Trim(),
            FullName = request.FullName.Trim(),
            PhoneNumber = PhoneRules.Normalize(request.PhoneNumber),
            EmailConfirmed = true,
        };

        (await users.CreateAsync(user, request.Password)).ThrowIfFailed();
        if (request.IsSuperAdmin)
            (await users.AddToRoleAsync(user, SystemRoles.SuperAdmin)).ThrowIfFailed();

        return ToDto(user, request.IsSuperAdmin);
    }

    public async Task<UserDto> UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(id.ToString()) ?? throw new NotFoundException("Kullanıcı bulunamadı.");
        var isSelf = currentUser.UserId == id;

        if (isSelf && (!request.IsActive || !request.IsSuperAdmin))
            throw new ConflictException("Kendi hesabınızı pasifleştiremez veya yöneticilik yetkinizi kaldıramazsınız.");

        user.FullName = request.FullName.Trim();
        user.PhoneNumber = PhoneRules.Normalize(request.PhoneNumber);
        user.IsActive = request.IsActive;
        (await users.UpdateAsync(user)).ThrowIfFailed();

        var wasSuperAdmin = await users.IsInRoleAsync(user, SystemRoles.SuperAdmin);
        if (request.IsSuperAdmin && !wasSuperAdmin)
            (await users.AddToRoleAsync(user, SystemRoles.SuperAdmin)).ThrowIfFailed();
        else if (!request.IsSuperAdmin && wasSuperAdmin)
            (await users.RemoveFromRoleAsync(user, SystemRoles.SuperAdmin)).ThrowIfFailed();

        if (!request.IsActive)
            await users.UpdateSecurityStampAsync(user);

        return ToDto(user, request.IsSuperAdmin);
    }

    public async Task ResetPasswordAsync(Guid id, ResetPasswordRequest request, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(id.ToString()) ?? throw new NotFoundException("Kullanıcı bulunamadı.");
        var token = await users.GeneratePasswordResetTokenAsync(user);
        (await users.ResetPasswordAsync(user, token, request.NewPassword)).ThrowIfFailed();
    }

    private async Task<HashSet<Guid>> GetSuperAdminIdsAsync(CancellationToken ct) =>
        (await users.GetUsersInRoleAsync(SystemRoles.SuperAdmin)).Select(u => u.Id).ToHashSet();

    internal static UserDto ToDto(AppUser u, bool isSuperAdmin) => new(
        u.Id, u.Email ?? string.Empty, u.FullName, u.PhoneNumber, u.IsActive, isSuperAdmin, u.CreatedAt, u.LastLoginAt);
}

internal static class IdentityResultExtensions
{
    public static void ThrowIfFailed(this IdentityResult result)
    {
        if (result.Succeeded) return;

        var errors = result.Errors
            .GroupBy(e => e.Code.StartsWith("Password") ? "password" : e.Code.Contains("Email") || e.Code.Contains("UserName") ? "email" : "general")
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());
        throw new AppValidationException(errors);
    }
}
