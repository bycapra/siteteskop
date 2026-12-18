namespace Siteteskop.Shared.Domain;

/// <summary>Tüm domain entity'lerinin tabanı: kimlik, denetim alanları ve soft delete.</summary>
public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }

    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
}

/// <summary>
/// Bir siteye (tenant) ait veri. Bu arayüzü uygulayan entity'ler otomatik olarak
/// aktif siteye göre filtrelenir ve eklenirken SiteId aktif siteden doldurulur.
/// </summary>
public interface ITenantEntity
{
    Guid SiteId { get; set; }
}

/// <summary>
/// Değiştirilemez defter kaydı (tahakkuk, tahsilat vb.). Yalnızca eklenebilir; güncelleme veya silme
/// <see cref="Persistence.AppDbContext"/> tarafından reddedilir. Düzeltme ters kayıtla yapılır.
/// </summary>
public interface IImmutableEntity;
