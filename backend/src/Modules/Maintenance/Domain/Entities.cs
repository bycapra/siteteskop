using Siteteskop.Shared.Domain;

namespace Siteteskop.Modules.Maintenance.Domain;

public enum MaintenancePriority
{
    /// <summary>Düşük</summary>
    Low = 1,
    /// <summary>Normal</summary>
    Normal = 2,
    /// <summary>Yüksek</summary>
    High = 3,
    /// <summary>Acil</summary>
    Urgent = 4,
}

/// <summary>
/// Talebin kayıtlı durumu. "Çözüldü" durumunda <see cref="MaintenanceRequest.AutoCloseDays"/> gün içinde talep sahibi
/// onaylamaz veya itiraz etmezse talep okunurken "Kapandı" sayılır (arka plan işi yok).
/// </summary>
public enum MaintenanceStatus
{
    /// <summary>Açık (yeni, işlem bekliyor)</summary>
    Open = 1,
    /// <summary>İşlemde</summary>
    InProgress = 2,
    /// <summary>Çözüldü (talep sahibinin onayı bekleniyor)</summary>
    Resolved = 3,
    /// <summary>Kapandı</summary>
    Closed = 4,
    /// <summary>İptal edildi</summary>
    Cancelled = 5,
}

/// <summary>Arıza/talep kategorisi (site tanımlı; ilk kullanımda hazır liste eklenir). Kullanılmışsa silinemez.</summary>
public class MaintenanceCategory : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

/// <summary>
/// Arıza / talep. <see cref="UnitId"/> boşsa ortak alan talebidir (sitenin bütün sakinleri görür); doluysa yalnızca
/// talep sahibi ve yönetim kadrosu görür. Silinmez; iptal edilir.
/// </summary>
public class MaintenanceRequest : BaseEntity, ITenantEntity
{
    /// <summary>"Çözüldü" durumundaki talebin kendiliğinden kapanacağı gün sayısı.</summary>
    public const int AutoCloseDays = 3;

    public Guid SiteId { get; set; }
    /// <summary>Sitede artan talep numarası (1, 2, 3…).</summary>
    public int Number { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Guid CategoryId { get; set; }
    public MaintenancePriority Priority { get; set; } = MaintenancePriority.Normal;
    /// <summary>Bağımsız bölüm; boşsa ortak alan.</summary>
    public Guid? UnitId { get; set; }
    /// <summary>Yer bilgisi (ör. "B blok asansörü", "otopark girişi").</summary>
    public string? Location { get; set; }
    /// <summary>Talebi açan ya da adına açılan kişi (onay/itiraz bu kişiye aittir).</summary>
    public Guid ReporterUserId { get; set; }
    public MaintenanceStatus Status { get; set; } = MaintenanceStatus.Open;
    public DateTimeOffset? ResolvedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    /// <summary>Sorumlu site personeli (yönetici, muhasebeci veya görevli).</summary>
    public Guid? AssigneeUserId { get; set; }
    /// <summary>İşi yapan dış firma / usta (serbest metin).</summary>
    public string? Contractor { get; set; }
}

public enum MaintenanceEventKind
{
    /// <summary>Yorum (talep sahibi ve yönetim görür)</summary>
    Comment = 1,
    /// <summary>İç not (yalnızca yönetim kadrosu görür)</summary>
    InternalNote = 2,
    /// <summary>Durum değişikliği</summary>
    StatusChange = 3,
    /// <summary>Sorumlu / dış firma değişikliği</summary>
    Assignment = 4,
    /// <summary>Gider bağlandı</summary>
    ExpenseLinked = 5,
    /// <summary>Gider bağlantısı kaldırıldı</summary>
    ExpenseUnlinked = 6,
}

/// <summary>Talebin zaman çizelgesi: yorumlar, iç notlar, durum ve atama değişiklikleri. Değiştirilmez, silinmez.</summary>
public class MaintenanceEvent : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid RequestId { get; set; }
    public MaintenanceEventKind Kind { get; set; }
    /// <summary>Yazan, o an yönetim kadrosunda mıydı (yönetici, muhasebeci, görevli veya sistem yöneticisi).</summary>
    public bool ByStaff { get; set; }
    public string? Body { get; set; }
    public MaintenanceStatus? FromStatus { get; set; }
    public MaintenanceStatus? ToStatus { get; set; }
    public Guid? AssigneeUserId { get; set; }
    public Guid? CashEntryId { get; set; }
}

/// <summary>
/// Talep eki (fotoğraf, belge). <see cref="EventId"/> boşsa talebin kendisine, doluysa bir yoruma/iç nota aittir;
/// iç nota ait ekleri sakinler göremez. İçerik <c>IFileStorage</c>'da durur.
/// </summary>
public class MaintenanceAttachment : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid RequestId { get; set; }
    public Guid? EventId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long Size { get; set; }
    public string StorageKey { get; set; } = string.Empty;
}

/// <summary>Talebe bağlanan gider kaydı (Gelir-Gider). Bir gider en fazla bir talebe bağlanır; bağlantı kaldırılabilir.</summary>
public class MaintenanceExpense : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid RequestId { get; set; }
    public Guid CashEntryId { get; set; }
}
