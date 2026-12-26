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

    /// <summary>Sitenin üyeleri (pasif kullanıcılar dahil; <see cref="SiteMemberInfo.IsActive"/> ile ayırt edilir).</summary>
    Task<IReadOnlyList<SiteMemberInfo>> ListMembersAsync(Guid siteId, CancellationToken ct = default);
}

/// <summary>Diğer modüllerin ihtiyaç duyduğu üye bilgisi.</summary>
public sealed record SiteMemberInfo(Guid UserId, string FullName, string Email, SiteRole Role, bool IsActive);

/// <summary>Site varlık/isim bilgisi. Sites modülü tarafından uygulanır.</summary>
public interface ISiteDirectory
{
    Task<bool> ExistsAsync(Guid siteId, CancellationToken ct = default);
    Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(IEnumerable<Guid> siteIds, CancellationToken ct = default);

    /// <summary>Belge başlığı için site adı ve adresi; site yoksa null.</summary>
    Task<SiteHeaderInfo?> GetHeaderAsync(Guid siteId, CancellationToken ct = default);
}

public sealed record SiteHeaderInfo(string Name, string? Address, string? District, string? City);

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

    /// <summary>
    /// Aktif sitenin güncel sakin kayıtları (çıkış tarihi boş ya da ileride). <paramref name="userId"/> verilirse
    /// yalnızca o kullanıcınınkiler.
    /// </summary>
    Task<IReadOnlyList<CurrentResidentInfo>> ListCurrentAsync(Guid? userId = null, CancellationToken ct = default);

    /// <summary>
    /// Aktif sitenin verilen anlardaki sakin kayıtları: o anda ya da önce oluşturulmuş, çıkış tarihi boş ya da o günden
    /// (Türkiye saati) sonra olanlar. Tek sorgu yapar; sonuçta istenen her an bulunur.
    /// </summary>
    Task<IReadOnlyDictionary<DateTimeOffset, IReadOnlyList<CurrentResidentInfo>>> ListAtAsync(
        IReadOnlyCollection<DateTimeOffset> instants, CancellationToken ct = default);
}

/// <summary>Güncel (ya da sorulan anda güncel olan) bir sakinlik kaydı: kim, hangi bölümde, hangi blokta; malik mi kiracı mı.</summary>
/// <param name="MoveInDate">Giriş tarihi; eski kayıtlarda boş olabilir.</param>
/// <param name="RecordedAt">Kaydın son değiştiği an (sunucu saati). Yöneticinin yazdığı tarihlerin aksine geriye alınamaz.</param>
public sealed record CurrentResidentInfo(
    Guid UserId, Guid UnitId, Guid BlockId, string BlockName, string UnitNumber, bool IsOwner, DateOnly? MoveInDate,
    DateTimeOffset RecordedAt);
