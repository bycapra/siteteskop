using FluentValidation;
using Siteteskop.Modules.Maintenance.Domain;
using Siteteskop.Shared.Identity;

namespace Siteteskop.Modules.Maintenance.Application;

/// <summary>Talebin yeri: bir bağımsız bölüm ya da ortak alan.</summary>
public enum MaintenanceScope
{
    /// <summary>Bağımsız bölüm</summary>
    Unit = 1,
    /// <summary>Ortak alan</summary>
    Common = 2,
}

// ---------- İstekler ----------

/// <summary>
/// Talep açma / düzenleme. <see cref="UnitId"/> boşsa ortak alan. <see cref="ReporterUserId"/> yalnızca açarken ve
/// yalnızca yönetim kadrosu için anlamlıdır (bir sakin adına talep açmak; boşsa açan kişi).
/// </summary>
public sealed record MaintenanceRequestInput(
    string Title,
    string Description,
    Guid CategoryId,
    MaintenancePriority Priority = MaintenancePriority.Normal,
    Guid? UnitId = null,
    string? Location = null,
    Guid? ReporterUserId = null);

/// <summary>Durum değişikliği. İptal ve talep sahibinin itirazında (Çözüldü → Açık) not zorunludur.</summary>
public sealed record ChangeStatusRequest(MaintenanceStatus Status, string? Note = null);

/// <summary>Sorumlu personel ve dış firma/usta (ikisi de boş olabilir).</summary>
public sealed record AssignRequest(Guid? AssigneeUserId = null, string? Contractor = null);

public sealed record CommentRequest(string Body, bool IsInternal = false);

public sealed record LinkExpenseRequest(Guid CashEntryId);

public sealed record MaintenanceCategoryRequest(string Name, bool IsActive = true, int SortOrder = 0);

public sealed record MaintenanceListQuery(
    string? Search = null,
    MaintenanceStatus? Status = null,
    bool ActiveOnly = false,
    Guid? CategoryId = null,
    MaintenancePriority? Priority = null,
    MaintenanceScope? Scope = null,
    Guid? UnitId = null,
    Guid? AssigneeUserId = null,
    bool AssignedToMe = false,
    bool Mine = false,
    int Page = 1,
    int PageSize = 25);

// ---------- Yanıtlar ----------

public sealed record UnitRef(Guid Id, string BlockName, string Number);

/// <summary>
/// Liste satırı. <see cref="Status"/> türetilmiş durumdur ("Çözüldü" 3 gün sonra "Kapandı" olur).
/// <see cref="ReporterName"/> yalnızca yönetim kadrosuna doldurulur.
/// </summary>
public sealed record MaintenanceListItem(
    Guid Id,
    int Number,
    string Title,
    Guid CategoryId,
    string CategoryName,
    MaintenancePriority Priority,
    MaintenanceStatus Status,
    UnitRef? Unit,
    string? Location,
    bool IsMine,
    string? ReporterName,
    Guid? AssigneeUserId,
    string? AssigneeName,
    string? Contractor,
    int CommentCount,
    int AttachmentCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    DateTimeOffset? ResolvedAt,
    DateTimeOffset? AutoCloseAt,
    DateTimeOffset? ClosedAt);

public sealed record MaintenanceAttachmentDto(Guid Id, string FileName, string ContentType, long Size, Guid? EventId, bool IsMine);

/// <summary>
/// Zaman çizelgesi satırı. <see cref="AuthorName"/>, sakinlere yalnızca yönetim kadrosunun ve kendi yazdıklarının adını
/// gösterir. <see cref="IsAuto"/>: süre dolunca kendiliğinden kapanma (kayıtlı bir olay değildir).
/// </summary>
public sealed record MaintenanceEventDto(
    Guid Id,
    MaintenanceEventKind Kind,
    string? Body,
    MaintenanceStatus? FromStatus,
    MaintenanceStatus? ToStatus,
    string? AssigneeName,
    string? AuthorName,
    bool ByStaff,
    bool IsMine,
    bool IsAuto,
    DateTimeOffset At,
    IReadOnlyList<MaintenanceAttachmentDto> Attachments);

/// <summary>Talebe bağlı gider kaydı. İptal edilmiş gider toplam maliyete katılmaz.</summary>
public sealed record MaintenanceExpenseDto(
    Guid CashEntryId,
    DateOnly Date,
    decimal Amount,
    string Description,
    string CategoryName,
    string AccountName,
    string? Counterparty,
    bool IsReversed);

/// <summary>Kullanıcının bu talepte yapabilecekleri (ekrandaki düğmeler buna göre gösterilir).</summary>
public sealed record MaintenanceActions(
    IReadOnlyList<MaintenanceStatus> Transitions,
    bool CanEdit,
    bool CanComment,
    bool CanAddInternalNote,
    bool CanAttach,
    bool CanAssign,
    bool CanLinkExpense);

/// <summary>Talep ayrıntısı. <see cref="Expenses"/> ve <see cref="TotalCost"/> yalnızca yönetici/muhasebeciye doldurulur.</summary>
public sealed record MaintenanceDetail(
    Guid Id,
    int Number,
    string Title,
    string Description,
    Guid CategoryId,
    string CategoryName,
    MaintenancePriority Priority,
    MaintenanceStatus Status,
    UnitRef? Unit,
    string? Location,
    bool IsMine,
    Guid? ReporterUserId,
    string? ReporterName,
    Guid? AssigneeUserId,
    string? AssigneeName,
    string? Contractor,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    DateTimeOffset? ResolvedAt,
    DateTimeOffset? AutoCloseAt,
    DateTimeOffset? ClosedAt,
    DateTimeOffset? CancelledAt,
    IReadOnlyList<MaintenanceAttachmentDto> Attachments,
    IReadOnlyList<MaintenanceEventDto> Events,
    IReadOnlyList<MaintenanceExpenseDto>? Expenses,
    decimal? TotalCost,
    MaintenanceActions Actions);

/// <summary>
/// Talep sayıları (kullanıcının görebildikleri üzerinden). <see cref="AwaitingMyConfirmation"/>: kullanıcının açtığı,
/// "Çözüldü" durumunda onay bekleyen talepler.
/// </summary>
public sealed record MaintenanceSummary(
    int Open,
    int InProgress,
    int Resolved,
    int Closed,
    int Cancelled,
    int UrgentActive,
    int AssignedToMe,
    int Unassigned,
    int AwaitingMyConfirmation);

/// <summary>Talep atanabilecek personel (sitenin aktif yönetici, muhasebeci ve görevlileri).</summary>
public sealed record MaintenanceAssignee(Guid UserId, string FullName, SiteRole Role);

/// <summary>Talep açılabilecek bölüm. <see cref="IsMine"/>: kullanıcı şu an bu bölümde oturuyor.</summary>
public sealed record MaintenanceUnitOption(Guid Id, string BlockName, string Number, bool IsMine);

/// <summary>Yönetimin adına talep açabileceği sakin (aktif kat maliki / kiracı) ve güncel oturduğu bölümler.</summary>
public sealed record MaintenanceReporter(Guid UserId, string FullName, SiteRole Role, IReadOnlyList<Guid> UnitIds);

public sealed record MaintenanceCategoryDto(Guid Id, string Name, bool IsActive, int SortOrder, bool InUse);

// ---------- Doğrulama ----------

internal sealed class MaintenanceRequestInputValidator : AbstractValidator<MaintenanceRequestInput>
{
    public MaintenanceRequestInputValidator()
    {
        RuleFor(x => x.Title).Must(t => !string.IsNullOrWhiteSpace(t)).WithMessage("Başlık zorunludur.")
            .MaximumLength(200).WithMessage("Başlık en fazla 200 karakter olabilir.");
        RuleFor(x => x.Description).Must(t => !string.IsNullOrWhiteSpace(t)).WithMessage("Açıklama zorunludur.")
            .MaximumLength(4000).WithMessage("Açıklama en fazla 4.000 karakter olabilir.");
        RuleFor(x => x.CategoryId).NotEmpty().WithMessage("Kategori seçilmelidir.");
        RuleFor(x => x.Priority).IsInEnum().WithMessage("Geçersiz öncelik.");
        RuleFor(x => x.Location).MaximumLength(200).WithMessage("Yer bilgisi en fazla 200 karakter olabilir.");
    }
}

internal sealed class ChangeStatusRequestValidator : AbstractValidator<ChangeStatusRequest>
{
    public ChangeStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum().WithMessage("Geçersiz durum.");
        RuleFor(x => x.Note).MaximumLength(4000).WithMessage("Not en fazla 4.000 karakter olabilir.");
    }
}

internal sealed class AssignRequestValidator : AbstractValidator<AssignRequest>
{
    public AssignRequestValidator() =>
        RuleFor(x => x.Contractor).MaximumLength(200).WithMessage("Firma/usta adı en fazla 200 karakter olabilir.");
}

internal sealed class CommentRequestValidator : AbstractValidator<CommentRequest>
{
    public CommentRequestValidator() =>
        RuleFor(x => x.Body).Must(t => !string.IsNullOrWhiteSpace(t)).WithMessage("Mesaj boş olamaz.")
            .MaximumLength(4000).WithMessage("Mesaj en fazla 4.000 karakter olabilir.");
}

internal sealed class LinkExpenseRequestValidator : AbstractValidator<LinkExpenseRequest>
{
    public LinkExpenseRequestValidator() =>
        RuleFor(x => x.CashEntryId).NotEmpty().WithMessage("Gider kaydı seçilmelidir.");
}

internal sealed class MaintenanceCategoryRequestValidator : AbstractValidator<MaintenanceCategoryRequest>
{
    public MaintenanceCategoryRequestValidator()
    {
        RuleFor(x => x.Name).Must(t => !string.IsNullOrWhiteSpace(t)).WithMessage("Kategori adı zorunludur.")
            .MaximumLength(100).WithMessage("Kategori adı en fazla 100 karakter olabilir.");
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10_000);
    }
}
