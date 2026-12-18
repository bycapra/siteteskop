using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.MultiTenancy;

namespace Siteteskop.Shared.Security;

/// <summary>Uygulamadaki yetki politikaları.</summary>
public static class Policies
{
    /// <summary>Yalnızca sistem yöneticisi.</summary>
    public const string SuperAdmin = nameof(SuperAdmin);

    /// <summary>Aktif sitede yönetici (veya SuperAdmin).</summary>
    public const string SiteManagement = nameof(SiteManagement);

    /// <summary>Aktif sitede yönetim kadrosu: yönetici, muhasebe, görevli.</summary>
    public const string SiteStaff = nameof(SiteStaff);

    /// <summary>Aktif sitede mali işler: yönetici veya muhasebe (veya SuperAdmin).</summary>
    public const string SiteFinance = nameof(SiteFinance);

    /// <summary>Aktif sitenin herhangi bir üyesi (sakinler dahil).</summary>
    public const string SiteMember = nameof(SiteMember);

    public static IServiceCollection AddAppAuthorization(this IServiceCollection services)
    {
        services.AddSingleton<IAuthorizationHandler, SiteRoleHandler>();
        services.AddAuthorizationBuilder()
            .AddPolicy(SuperAdmin, p => p.RequireRole(SystemRoles.SuperAdmin))
            .AddPolicy(SiteManagement, p => p.AddRequirements(new SiteRoleRequirement(SiteRole.SiteManager)))
            .AddPolicy(SiteStaff, p => p.AddRequirements(
                new SiteRoleRequirement(SiteRole.SiteManager, SiteRole.Accountant, SiteRole.Staff)))
            .AddPolicy(SiteFinance, p => p.AddRequirements(new SiteRoleRequirement(SiteRole.SiteManager, SiteRole.Accountant)))
            .AddPolicy(SiteMember, p => p.AddRequirements(new SiteRoleRequirement(Enum.GetValues<SiteRole>())));
        return services;
    }
}

/// <summary>Aktif site seçilmiş olmalı ve kullanıcının rolü listede bulunmalı. SuperAdmin her zaman geçer (site seçiliyse).</summary>
public sealed class SiteRoleRequirement(params SiteRole[] roles) : IAuthorizationRequirement
{
    public IReadOnlyCollection<SiteRole> Roles { get; } = roles;
}

public sealed class SiteRoleHandler : AuthorizationHandler<SiteRoleRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, SiteRoleRequirement requirement)
    {
        var tenant = (context.Resource as Microsoft.AspNetCore.Http.HttpContext)?
            .RequestServices.GetRequiredService<ITenantContext>();

        if (tenant?.SiteId is null)
            return Task.CompletedTask; // site seçilmeden site kaynaklarına erişilemez

        if (tenant.IsSuperAdmin || (tenant.Role is { } role && requirement.Roles.Contains(role)))
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}
