using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Siteteskop.Modules.Identity.Application;
using Siteteskop.Modules.Identity.Endpoints;
using Siteteskop.Modules.Identity.Infrastructure;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.Modules;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;

namespace Siteteskop.Modules.Identity;

/// <summary>Kimlik doğrulama, kullanıcı yönetimi ve site üyelikleri.</summary>
public sealed class IdentityModule : IModule
{
    public const string AuthRateLimitPolicy = IdentityEndpoints.AuthRateLimitPolicy;

    public string Name => "Identity";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddIdentityCore<AppUser>(o =>
            {
                o.User.RequireUniqueEmail = true;
                o.Password.RequiredLength = 8;
                o.Password.RequireDigit = true;
                o.Password.RequireLowercase = true;
                o.Password.RequireUppercase = false;
                o.Password.RequireNonAlphanumeric = false;
                o.Lockout.AllowedForNewUsers = true;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
            })
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddErrorDescriber<TurkishIdentityErrorDescriber>()
            .AddDefaultTokenProviders();

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(o => o.Key.Length >= 32, "Jwt:Key en az 32 karakter olmalı.")
            .ValidateOnStart();

        services.AddSingleton<JwtTokenService>();
        services.AddScoped<AuthService>();
        services.AddScoped<UserService>();
        services.AddScoped<MemberService>();
        services.AddScoped<ISiteMembershipResolver, SiteMembershipResolver>();
        services.AddScoped<IDataSeeder, IdentitySeeder>();

        services.AddValidatorsFromAssembly(typeof(IdentityModule).Assembly, includeInternalTypes: true);
    }

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        IdentityEndpoints.MapAuth(app);
        IdentityEndpoints.MapUsers(app);
        IdentityEndpoints.MapMembers(app);
    }
}
