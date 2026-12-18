using Siteteskop.Shared.Identity;

namespace Siteteskop.Shared.MultiTenancy;

/// <summary>İstek boyunca geçerli aktif site bilgisi.</summary>
public interface ITenantContext
{
    /// <summary>Aktif site; seçilmediyse null.</summary>
    Guid? SiteId { get; }

    /// <summary>Kullanıcının aktif sitedeki rolü (SuperAdmin için null olabilir).</summary>
    SiteRole? Role { get; }

    /// <summary>
    /// Site filtresi devre dışı mı? Yalnızca site seçmemiş SuperAdmin için true:
    /// tüm sitelerin verisini görür.
    /// </summary>
    bool BypassFilter { get; }

    bool IsSuperAdmin { get; }
}

public sealed class TenantContext : ITenantContext
{
    public Guid? SiteId { get; private set; }
    public SiteRole? Role { get; private set; }
    public bool IsSuperAdmin { get; private set; }
    public bool BypassFilter => IsSuperAdmin && SiteId is null;

    public void Set(Guid? siteId, SiteRole? role, bool isSuperAdmin)
    {
        SiteId = siteId;
        Role = role;
        IsSuperAdmin = isSuperAdmin;
    }
}

/// <summary>Site üyeliklerini çözer. Identity modülü tarafından uygulanır.</summary>
public interface ISiteMembershipResolver
{
    Task<SiteRole?> GetRoleAsync(Guid userId, Guid siteId, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> GetSiteIdsAsync(Guid userId, CancellationToken ct = default);
}

/// <summary>Site varlık/isim bilgisi. Sites modülü tarafından uygulanır.</summary>
public interface ISiteDirectory
{
    Task<bool> ExistsAsync(Guid siteId, CancellationToken ct = default);
    Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(IEnumerable<Guid> siteIds, CancellationToken ct = default);
}

/// <summary>
/// Sakinlik kayıtları üzerinde modüller arası işlemler. Sites modülü tarafından uygulanır.
/// </summary>
public interface ISiteResidency
{
    /// <summary>
    /// Kullanıcıların sitedeki güncel sakin kayıtlarını bugünün tarihiyle kapatır (geçmiş korunur).
    /// Değişiklikleri yalnızca bağlama ekler; kaydetmek (ve böylece işlemi atomik tutmak) çağıranın işidir.
    /// </summary>
    Task<int> EndResidenciesAsync(Guid siteId, IReadOnlyCollection<Guid> userIds, CancellationToken ct = default);
}
