using Siteteskop.Shared.Domain;

namespace Siteteskop.Modules.Documents.Domain;

/// <summary>Belgeyi kimlerin görebileceği. Varsayılan (0) bilerek kapalı taraftır: belirtilmezse belge sakinlere açılmaz.</summary>
public enum DocumentVisibility
{
    /// <summary>Sadece yönetim (yönetici ve muhasebeci)</summary>
    Management = 0,
    /// <summary>Sakinlere açık (sitenin bütün üyeleri)</summary>
    Residents = 1,
}

/// <summary>Belge kategorisi (site tanımlı; ilk kullanımda hazır liste eklenir). Kullanılmışsa silinemez.</summary>
public class DocumentCategory : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

/// <summary>
/// Arşiv belgesi: bilgiler + tek dosya. İçerik <c>IFileStorage</c>'da <see cref="StorageKey"/> ile durur ve yüklendikten
/// sonra değişmez.
/// </summary>
public class Document : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid CategoryId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateOnly DocumentDate { get; set; }
    public DocumentVisibility Visibility { get; set; } = DocumentVisibility.Management;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long Size { get; set; }
    public string StorageKey { get; set; } = string.Empty;
}
