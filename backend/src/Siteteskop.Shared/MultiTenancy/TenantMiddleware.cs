using Microsoft.AspNetCore.Http;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Security;

namespace Siteteskop.Shared.MultiTenancy;

/// <summary>
/// <c>X-Site-Id</c> başlığından aktif siteyi okur ve kullanıcının o sitede üyeliğini doğrular.
/// Authentication'dan sonra, authorization'dan önce çalışmalıdır.
/// </summary>
public sealed class TenantMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Site-Id";

    public async Task InvokeAsync(
        HttpContext context,
        TenantContext tenant,
        ICurrentUser currentUser,
        ISiteMembershipResolver memberships,
        ISiteDirectory sites)
    {
        var isSuperAdmin = currentUser.IsSuperAdmin;
        Guid? siteId = null;
        Identity.SiteRole? role = null;

        if (currentUser.UserId is { } userId &&
            context.Request.Headers.TryGetValue(HeaderName, out var raw) &&
            !string.IsNullOrWhiteSpace(raw))
        {
            if (!Guid.TryParse(raw, out var parsed))
                throw new AppValidationException(HeaderName, "Geçersiz site kimliği.");

            role = await memberships.GetRoleAsync(userId, parsed, context.RequestAborted);
            if (role is null && !isSuperAdmin)
                throw new ForbiddenException("Bu siteye erişim yetkiniz yok.");

            if (role is null && !await sites.ExistsAsync(parsed, context.RequestAborted))
                throw new NotFoundException("Site bulunamadı.");

            siteId = parsed;
        }

        tenant.Set(siteId, role, isSuperAdmin);
        await next(context);
    }
}
