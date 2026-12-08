using Microsoft.AspNetCore.Identity;

namespace Siteteskop.Shared.Identity;

/// <summary>
/// Uygulama kullanıcısı. Tüm modüller kullanıcıya referans verdiği için Shared'da tutulur;
/// kullanıcı yönetimi iş kuralları Identity modülündedir.
/// </summary>
public class AppUser : IdentityUser<Guid>
{
    public AppUser() => Id = Guid.CreateVersion7();

    public string FullName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
}

public class AppRole : IdentityRole<Guid>
{
    public AppRole() => Id = Guid.CreateVersion7();
    public AppRole(string name) : this() => Name = name;
}

/// <summary>Sistem geneli roller (Identity rolleri).</summary>
public static class SystemRoles
{
    public const string SuperAdmin = "SuperAdmin";
}

/// <summary>Bir kullanıcının belirli bir sitedeki rolü.</summary>
public enum SiteRole
{
    SiteManager = 1,
    Accountant = 2,
    Staff = 3,
    Owner = 4,
    Tenant = 5,
}
