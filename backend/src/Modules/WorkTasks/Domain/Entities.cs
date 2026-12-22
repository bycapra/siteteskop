using Siteteskop.Shared.Domain;

namespace Siteteskop.Modules.WorkTasks.Domain;

/// <summary>Görev tanımı. Kuralı <see cref="WorkTaskSchedule"/> sürümlerindedir; kaydı olan görev silinmez, pasife alınır.</summary>
public sealed class WorkTask : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public string? Location { get; set; }
    public WorkTaskKind Kind { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>İsteğe bağlı son gün (dahil); bu tarihten sonra iş üretilmez.</summary>
    public DateOnly? EndDate { get; set; }

    public List<WorkTaskSchedule> Schedules { get; set; } = [];
}

/// <summary>
/// Kural sürümü: [ValidFrom, ValidTo) aralığında geçerli kural ve atanan. Değişiklik bugünden yeni sürüm açar; geçmiş
/// sürümler yerinde değiştirilmez (yalnızca açık sürümün ValidTo'su kapatılır).
/// </summary>
public sealed class WorkTaskSchedule : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid TaskId { get; set; }
    public DateOnly ValidFrom { get; set; }
    public DateOnly? ValidTo { get; set; }
    public Guid? AssigneeUserId { get; set; }
    public ScheduleFrequency? Frequency { get; set; }
    public int[] Weekdays { get; set; } = [];
    public int? MonthDay { get; set; }
    public int? IntervalDays { get; set; }
    public DateOnly? DueDate { get; set; }
}

/// <summary>Bir işin kaydı (yapıldı/atlandı). Görev + iş tarihi başına bir kayıt; geri alma soft delete.</summary>
public sealed class WorkTaskRecord : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid TaskId { get; set; }
    public DateOnly OccurrenceDate { get; set; }
    public WorkTaskRecordKind Kind { get; set; }

    /// <summary>Kaydın Türkiye saatiyle günü; iş tarihinden sonraysa "geç yapıldı".</summary>
    public DateOnly DoneOn { get; set; }
    public Guid ByUserId { get; set; }
    public string? Note { get; set; }
    public List<WorkTaskAttachment> Attachments { get; set; } = [];
}

/// <summary>Kayda eklenen fotoğraf/dosya; içerik <c>IFileStorage</c>'da.</summary>
public sealed class WorkTaskAttachment : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid RecordId { get; set; }
    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public long Size { get; set; }
    public required string StorageKey { get; set; }
}
