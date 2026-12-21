using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Siteteskop.Shared.Identity;

namespace Siteteskop.Shared.Security;

/// <summary>JWT içinde kullanılan claim adları.</summary>
public static class AppClaims
{
    public const string UserId = "sub";
    public const string Email = "email";
    public const string Name = "name";
    public const string Role = "role";
}

public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    Guid? UserId { get; }
    bool IsSuperAdmin { get; }

    /// <summary>Ad soyad (token'daki <c>name</c> claim'i).</summary>
    string? FullName { get; }
}

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid? UserId =>
        Guid.TryParse(Principal?.FindFirstValue(AppClaims.UserId), out var id) ? id : null;

    public bool IsSuperAdmin => Principal?.IsInRole(SystemRoles.SuperAdmin) == true;

    public string? FullName => Principal?.FindFirstValue(AppClaims.Name);
}
