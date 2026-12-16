using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Siteteskop.Modules.Identity.Application;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Identity.Endpoints;

internal static class IdentityEndpoints
{
    public const string AuthRateLimitPolicy = "auth";

    public static void MapAuth(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/auth").WithTags("Auth");

        g.MapPost("/login", (LoginRequest req, AuthService svc, HttpContext http, CancellationToken ct) =>
                svc.LoginAsync(req, http.Connection.RemoteIpAddress?.ToString(), ct))
            .Validate<LoginRequest>()
            .AllowAnonymous()
            .RequireRateLimiting(AuthRateLimitPolicy)
            .WithSummary("Giriş yap; access ve refresh token döner.");

        g.MapPost("/refresh", (RefreshRequest req, AuthService svc, HttpContext http, CancellationToken ct) =>
                svc.RefreshAsync(req, http.Connection.RemoteIpAddress?.ToString(), ct))
            .Validate<RefreshRequest>()
            .AllowAnonymous()
            .RequireRateLimiting(AuthRateLimitPolicy)
            .WithSummary("Refresh token ile yeni token çifti al.");

        g.MapPost("/logout", async (RefreshRequest req, AuthService svc, CancellationToken ct) =>
            {
                await svc.LogoutAsync(req, ct);
                return Results.NoContent();
            })
            .Validate<RefreshRequest>()
            .AllowAnonymous()
            .WithSummary("Refresh token'ı iptal et.");

        g.MapGet("/me", (AuthService svc, ICurrentUser user, CancellationToken ct) =>
                svc.GetMeAsync(user.UserId ?? throw new UnauthorizedException(), ct))
            .RequireAuthorization()
            .WithSummary("Oturum açmış kullanıcı ve site üyelikleri.");
    }

    public static void MapUsers(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/users").WithTags("Users").RequireAuthorization(Policies.SuperAdmin);

        g.MapGet("/", ([AsParameters] UserListQuery query, UserService svc, CancellationToken ct) =>
            svc.ListAsync(query, ct));

        g.MapGet("/{id:guid}", (Guid id, UserService svc, CancellationToken ct) => svc.GetAsync(id, ct));

        g.MapPost("/", async (CreateUserRequest req, UserService svc, CancellationToken ct) =>
            {
                var user = await svc.CreateAsync(req, ct);
                return Results.Created($"/api/users/{user.Id}", user);
            })
            .Validate<CreateUserRequest>();

        g.MapPut("/{id:guid}", (Guid id, UpdateUserRequest req, UserService svc, CancellationToken ct) =>
                svc.UpdateAsync(id, req, ct))
            .Validate<UpdateUserRequest>();

        g.MapPost("/{id:guid}/reset-password", async (Guid id, ResetPasswordRequest req, UserService svc, CancellationToken ct) =>
            {
                await svc.ResetPasswordAsync(id, req, ct);
                return Results.NoContent();
            })
            .Validate<ResetPasswordRequest>();
    }

    public static void MapMembers(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/members").WithTags("Site Members")
            .WithDescription("Aktif sitenin (X-Site-Id) üyeleri.");

        g.MapGet("/", (SiteRole? role, string? search, MemberService svc, CancellationToken ct) =>
                svc.ListAsync(role, search, ct))
            .RequireAuthorization(Policies.SiteStaff);

        g.MapPost("/", async (AddMemberRequest req, MemberService svc, CancellationToken ct) =>
            {
                var member = await svc.AddAsync(req, ct);
                return Results.Created($"/api/members/{member.MembershipId}", member);
            })
            .Validate<AddMemberRequest>()
            .RequireAuthorization(Policies.SiteManagement);

        g.MapPost("/bulk-delete", (BulkDeleteRequest req, MemberService svc, CancellationToken ct) => svc.BulkRemoveAsync(req, ct))
            .RequireAuthorization(Policies.SiteManagement)
            .WithSummary("Seçili üyeleri toplu çıkar (kendi üyeliğiniz ve son yönetici korunur).");

        g.MapPut("/{id:guid}", (Guid id, UpdateMemberRequest req, MemberService svc, CancellationToken ct) =>
                svc.UpdateAsync(id, req, ct))
            .Validate<UpdateMemberRequest>()
            .RequireAuthorization(Policies.SiteManagement);

        g.MapDelete("/{id:guid}", async (Guid id, MemberService svc, CancellationToken ct) =>
            {
                await svc.RemoveAsync(id, ct);
                return Results.NoContent();
            })
            .RequireAuthorization(Policies.SiteManagement);
    }
}
