using FluentValidation;
using Siteteskop.Modules.WorkTasks.Domain;
using Siteteskop.Shared.Domain;
using Siteteskop.Shared.Identity;

namespace Siteteskop.Modules.WorkTasks.Application;

// ---------- Görev tanımı ----------

/// <summary>
/// Görev oluşturma/güncelleme. Kind'e göre: Calendar → Frequency (+ Weekdays / MonthDay), Interval → IntervalDays,
/// OneOff → DueDate. StartDate yalnızca oluştururken (ve henüz başlamamış görevde) dikkate alınır.
/// </summary>
public sealed record WorkTaskRequest(
    string Title,
    string? Description,
    string? Location,
    WorkTaskKind Kind,
    ScheduleFrequency? Frequency = null,
    int[]? Weekdays = null,
    int? MonthDay = null,
    int? IntervalDays = null,
    DateOnly? DueDate = null,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    Guid? AssigneeUserId = null);

internal sealed class WorkTaskRequestValidator : AbstractValidator<WorkTaskRequest>
{
    public WorkTaskRequestValidator()
    {
        RuleFor(x => x.Title).Must(t => !string.IsNullOrWhiteSpace(t)).WithMessage("Görev başlığı zorunludur.")
            .MaximumLength(200).WithMessage("Görev başlığı en fazla 200 karakter olabilir.");
        RuleFor(x => x.Description).MaximumLength(2000).WithMessage("Açıklama en fazla 2.000 karakter olabilir.");
        RuleFor(x => x.Location).MaximumLength(200).WithMessage("Yer bilgisi en fazla 200 karakter olabilir.");
        RuleFor(x => x.Kind).IsInEnum().WithMessage("Geçersiz görev türü.");

        When(x => x.Kind == WorkTaskKind.Calendar, () =>
        {
            RuleFor(x => x.Frequency).NotNull().WithMessage("Tekrar sıklığını seçin.").IsInEnum().WithMessage("Geçersiz sıklık.");
            RuleFor(x => x.Weekdays).Must(d => d is { Length: > 0 } && d.All(x => x is >= 1 and <= 7))
                .When(x => x.Frequency == ScheduleFrequency.Weekly).WithMessage("En az bir gün seçin.");
            RuleFor(x => x.MonthDay).Must(d => d is >= 1 and <= 31)
                .When(x => x.Frequency == ScheduleFrequency.Monthly).WithMessage("Ayın günü 1 ile 31 arasında olmalıdır.");
        });
        When(x => x.Kind == WorkTaskKind.Interval, () =>
            RuleFor(x => x.IntervalDays).Must(d => d is >= 1 and <= 365).WithMessage("Aralık 1 ile 365 gün arasında olmalıdır."));
        // Vade geçmiş olabilir: gecikmiş tek seferlik işin başlığı düzenlenirken mevcut vade geri gönderilir.
        When(x => x.Kind == WorkTaskKind.OneOff, () =>
            RuleFor(x => x.DueDate).NotNull().WithMessage("Bitiş tarihi zorunludur."));

        RuleFor(x => x.StartDate).Must(d => d >= SiteClock.Today()).When(x => x.StartDate is not null)
            .WithMessage("Başlangıç tarihi geçmişte olamaz.");
        // Geçmiş bitiş tarihi serviste denetlenir: değişmeyen (zaten geçmiş) bitiş tarihi düzenlemede geri gönderilir.
        RuleFor(x => x.EndDate).Must((x, end) => end >= x.StartDate)
            .When(x => x.EndDate is not null && x.StartDate is not null && x.Kind != WorkTaskKind.OneOff)
            .WithMessage("Bitiş tarihi başlangıçtan önce olamaz.");
    }
}

public sealed record WorkTaskListQuery(
    string? Search = null, bool? Active = null, Guid? AssigneeUserId = null, WorkTaskKind? Kind = null,
    int Page = 1, int PageSize = 50);

/// <summary>Kural sürümü. <see cref="ValidTo"/> hariçtir (sürümün kapandığı gün).</summary>
public sealed record ScheduleDto(
    DateOnly ValidFrom, DateOnly? ValidTo, Guid? AssigneeUserId, ScheduleFrequency? Frequency, int[] Weekdays,
    int? MonthDay, int? IntervalDays, DateOnly? DueDate);

/// <summary>Görev; <see cref="Schedule"/> güncel (pasifse son) sürüm, <see cref="NextDate"/> sıradaki bekleyen iş.</summary>
public sealed record WorkTaskDto(
    Guid Id, string Title, string? Description, string? Location, WorkTaskKind Kind, bool IsActive, DateOnly? EndDate,
    ScheduleDto Schedule, string? AssigneeName, DateOnly? NextDate, OccurrenceStatus? NextStatus, bool HasRecords);

public sealed record WorkTaskDetailDto(WorkTaskDto Task, IReadOnlyList<ScheduleDto> Versions, IReadOnlyList<OccurrenceDto> Recent);

public sealed record AssigneeDto(Guid UserId, string FullName, SiteRole Role);

// ---------- İşler ve kayıtlar ----------

public sealed record AttachmentDto(Guid Id, string FileName, string ContentType, long Size);

public sealed record RecordDto(
    Guid Id, DateOnly OccurrenceDate, WorkTaskRecordKind Kind, DateOnly DoneOn, Guid ByUserId, string ByName, string? Note,
    IReadOnlyList<AttachmentDto> Attachments);

/// <summary>
/// Hesaplanmış iş. <see cref="AssigneeUserId"/>, atanan artık sitenin aktif yönetici/görevlisi değilse null (iş herkese
/// görünür).
/// </summary>
public sealed record OccurrenceDto(
    Guid TaskId, string Title, string? Location, WorkTaskKind Kind, DateOnly Date, OccurrenceStatus Status, int DaysOverdue,
    Guid? AssigneeUserId, string? AssigneeName, RecordDto? Record, bool CanUndo);

/// <summary>İşaretleme. <see cref="Date"/> yalnızca takvime bağlı görevde (boş = bugün); aralık/tek seferlikte sıradaki vade kullanılır.</summary>
public sealed record RecordRequest(DateOnly? Date, WorkTaskRecordKind Kind, string? Note);

internal sealed class RecordRequestValidator : AbstractValidator<RecordRequest>
{
    public RecordRequestValidator()
    {
        RuleFor(x => x.Kind).IsInEnum().WithMessage("Geçersiz kayıt türü.");
        RuleFor(x => x.Note).MaximumLength(1000).WithMessage("Not en fazla 1.000 karakter olabilir.");
    }
}

public sealed record TodayDto(DateOnly Date, IReadOnlyList<OccurrenceDto> Items);

public sealed record HistoryQuery(
    DateOnly? From = null, DateOnly? To = null, Guid? TaskId = null, Guid? UserId = null, OccurrenceStatus? Status = null,
    int Page = 1, int PageSize = 50);

public sealed record HistoryCounts(int Done, int Late, int Skipped, int Missed);

public sealed record HistoryDto(IReadOnlyList<OccurrenceDto> Items, int TotalCount, int Page, int PageSize, HistoryCounts Counts);

/// <summary>Özet: bugünün işleri, bu hafta (Pazartesi'den dün dahil) kaçırılan, gecikmiş ve bana düşen açık iş (menü rozeti).</summary>
public sealed record WorkTaskSummaryDto(int TodayTotal, int TodayDone, int MissedThisWeek, int Overdue, int OpenForMe);
