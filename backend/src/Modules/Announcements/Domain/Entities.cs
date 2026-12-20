using Siteteskop.Shared.Domain;

namespace Siteteskop.Modules.Announcements.Domain;

public enum AnnouncementImportance
{
    /// <summary>Normal</summary>
    Normal = 1,
    /// <summary>Önemli</summary>
    Important = 2,
    /// <summary>Acil</summary>
    Urgent = 3,
}

/// <summary>
/// Site duyurusu. <see cref="BlockIds"/> boşsa tüm siteye, doluysa yalnızca o bloklarda oturan sakinlere gider
/// (yönetim kadrosu hepsini görür). Yayın <see cref="PublishAt"/> ile başlar, <see cref="ExpiresAt"/> ile biter.
/// </summary>
public class Announcement : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public AnnouncementImportance Importance { get; set; } = AnnouncementImportance.Normal;
    public bool IsPinned { get; set; }
    public DateTimeOffset PublishAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public List<Guid> BlockIds { get; set; } = [];
}

/// <summary>Bir kullanıcının duyuruyu ilk açtığı an. (duyuru, kullanıcı) başına tek kayıt.</summary>
public class AnnouncementRead : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid AnnouncementId { get; set; }
    public Guid UserId { get; set; }
    public DateTimeOffset ReadAt { get; set; }
}

/// <summary>Duyuru eki. İçerik <c>IFileStorage</c>'da, <see cref="StorageKey"/> anahtarıyla durur.</summary>
public class AnnouncementAttachment : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid AnnouncementId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long Size { get; set; }
    public string StorageKey { get; set; } = string.Empty;
}
