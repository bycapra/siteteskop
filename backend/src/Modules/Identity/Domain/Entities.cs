using Siteteskop.Shared.Domain;
using Siteteskop.Shared.Identity;

namespace Siteteskop.Modules.Identity.Domain;

/// <summary>
/// Bir kullanıcının bir sitedeki rolü. Bir kullanıcı birden çok sitede farklı rollerle bulunabilir.
/// Not: Site filtresine tabi değildir (kullanıcı kendi tüm üyeliklerini görebilmeli);
/// erişim kontrolü servis katmanında yapılır.
/// </summary>
public class SiteMembership : BaseEntity
{
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;

    public Guid SiteId { get; set; }
    public SiteRole Role { get; set; }
}

/// <summary>Refresh token kaydı. Token'ın kendisi değil SHA-256 özeti saklanır.</summary>
public class RefreshToken
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public string? ReplacedByTokenHash { get; set; }
    public string? CreatedByIp { get; set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;
}
