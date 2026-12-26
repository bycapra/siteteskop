using FluentValidation;
using Siteteskop.Modules.Governance.Domain;

namespace Siteteskop.Modules.Governance.Application;

// ---------------------------------------------------------------------- istekler

public sealed record AssemblyAgendaRequest(string? Title, string? Description, DecisionType DecisionType);

public sealed record AssemblyRequest(
    AssemblyKind Kind,
    string? Title,
    string? Location,
    DateTimeOffset FirstAt,
    DateTimeOffset SecondAt,
    string? SecondLocation,
    IReadOnlyList<AssemblyAgendaRequest>? Agenda);

/// <param name="OwnerId">Bölümü listedeki bu malike bağlar.</param>
/// <param name="Name">Listede olmayan malikin adı. İkisi de boşsa bölümün maliki bilinmiyor olur.</param>
public sealed record AssemblyUnitOwnerRequest(Guid UnitId, Guid? OwnerId, string? Name);

public sealed record AssemblyOwnersRequest(IReadOnlyList<AssemblyUnitOwnerRequest>? Units);

public sealed record AssemblyReasonRequest(string? Reason);

public sealed record AssemblyBoardRequest(string? ChairName, string? ClerkName);

/// <param name="Kind">Boşsa malikin katılımı geri alınır.</param>
public sealed record AttendanceChange(Guid OwnerId, AttendanceKind? Kind, Guid? ProxyOwnerId, string? ProxyName);

/// <summary>Yalnız değişen malikler gönderilir; kapıda birden çok cihazla işaretleme birbirini ezmez.</summary>
public sealed record AssemblyAttendanceRequest(IReadOnlyList<AttendanceChange>? Changes);

public sealed record AssemblyVoteRequest(Guid OwnerId, VoteChoice Choice, string? Reason);

/// <param name="Votes">Katılan her malikin oyu. Katılımla uyuşmazsa 409: sonradan gelen malik fark edilmeden sayılmaz.</param>
public sealed record AssemblyVotesRequest(
    IReadOnlyList<AssemblyVoteRequest>? Votes, string? DecisionText, AssemblyResult? Result, string? ResultNote);

public sealed record AssemblyListQuery(AssemblyStatus? Status = null, int Page = 1, int PageSize = 20);

// ---------------------------------------------------------------------- yanıtlar

/// <param name="MeetingAt">Geçerli turun zamanı.</param>
public sealed record AssemblyListItem(
    Guid Id, AssemblyKind Kind, string Title, AssemblyStatus Status, int Round, DateTimeOffset MeetingAt, string Location, int AgendaCount);

/// <summary>Oy sayıları (malik değil oy; malikin oyu üçte birle sınırlıdır).</summary>
public sealed record AssemblyTally(int Yes, int No, int Abstain, int Excluded);

public sealed record AssemblyVotePreview(AssemblyTally Tally, AssemblyResult? Suggested);

public sealed record AssemblyVoteDto(Guid OwnerId, VoteChoice Choice, string? Reason);

/// <param name="DecisionText">Karar metni, sonuç ve oy toplamları yönetim dışındakilere yalnız toplantı tamamlanınca döner.</param>
/// <param name="Saved">Oylar kayıtlı ve katılımla uyumlu. <paramref name="Result"/> dolu ama bu yanlışsa yeniden kaydedilmelidir.</param>
/// <param name="ResultNote">Yalnız yönetime.</param>
/// <param name="Suggested">Yalnız yönetime; hesaplanamıyorsa boş.</param>
/// <param name="Votes">Yalnız yönetime.</param>
public sealed record AssemblyAgendaDto(
    Guid Id, string Title, string? Description, DecisionType DecisionType, string? DecisionText, AssemblyResult? Result, AssemblyTally? Tally,
    bool Saved, string? ResultNote, AssemblyResult? Suggested, IReadOnlyList<AssemblyVoteDto>? Votes);

public sealed record AssemblyUnitDto(Guid UnitId, string BlockName, string UnitNumber, string? LandShare, bool IsManual);

/// <param name="Name">Boşsa malik bilinmiyor.</param>
/// <param name="IsRegistered">Sakin kaydından gelir; ad elle değiştirilemez.</param>
public sealed record AssemblyOwnerDto(Guid Id, string? Name, bool IsRegistered, int Votes, string? LandShare, IReadOnlyList<AssemblyUnitDto> Units);

public enum QuorumState
{
    Met,
    NotMet,
    /// <summary>Arsa payı eksik olduğu için hesaplanamıyor</summary>
    Unknown,
    /// <summary>İkinci toplantıda yeter sayı aranmaz</summary>
    NotRequired,
}

public sealed record AssemblyAttendanceDto(Guid OwnerId, AttendanceKind Kind, Guid? ProxyOwnerId, string? ProxyName);

public sealed record AssemblyRoundDto(
    int Round, int Owners, int Votes, string? LandShare, decimal? LandSharePercent, QuorumState Quorum, IReadOnlyList<AssemblyAttendanceDto> Attendance);

public sealed record AssemblyEventDto(AssemblyEventKind Kind, string? Note, string? ByName, DateTimeOffset At);

/// <param name="LandShareIsWhole">Arsa payları 1'e tamamlanıyor mu; eksik pay varsa boş.</param>
/// <param name="RosterOutdated">Toplantı başlamadı ve liste sakin/bölüm kayıtlarından farklı.</param>
public sealed record AssemblyManagementDto(
    string? ChairName, string? ClerkName, int TotalOwners, int TotalVotes, string? LandShare, bool? LandShareIsWhole,
    IReadOnlyList<string> UnitsMissingShare, bool RosterOutdated, bool CanAdjourn,
    IReadOnlyList<AssemblyOwnerDto> Owners, IReadOnlyList<AssemblyRoundDto> Rounds, IReadOnlyList<AssemblyEventDto> Events);

/// <param name="Management">Malik adları, katılım, oylar ve geçmiş; yalnız yönetim ve muhasebeye.</param>
public sealed record AssemblyDto(
    Guid Id, AssemblyKind Kind, string Title, string Location, DateTimeOffset FirstAt, DateTimeOffset SecondAt, string? SecondLocation,
    AssemblyStatus Status, int Round, DateTimeOffset? CalledAt, DateTimeOffset? CompletedAt, DateTimeOffset? CancelledAt,
    IReadOnlyList<AssemblyAgendaDto> Agenda, AssemblyManagementDto? Management);

// ---------------------------------------------------------------------- doğrulama

internal sealed class AssemblyRequestValidator : AbstractValidator<AssemblyRequest>
{
    public AssemblyRequestValidator()
    {
        RuleFor(x => x.Kind).IsInEnum().WithMessage("Toplantı türünü seçin.");
        RuleFor(x => x.Title).Must(HasText).WithMessage("Başlık zorunludur.")
            .MaximumLength(200).WithMessage("Başlık en fazla 200 karakter olabilir.");
        RuleFor(x => x.Location).Must(HasText).WithMessage("Toplantı yeri zorunludur.")
            .MaximumLength(300).WithMessage("Toplantı yeri en fazla 300 karakter olabilir.");
        RuleFor(x => x.SecondLocation).MaximumLength(300).WithMessage("Toplantı yeri en fazla 300 karakter olabilir.");
        RuleFor(x => x.FirstAt).NotEmpty().WithMessage("İlk toplantının tarihini girin.");
        // KMK md. 29–30: iki toplantı arasında en az 7, en çok 15 gün.
        RuleFor(x => x.SecondAt).Must((x, second) => (Day(second).DayNumber - Day(x.FirstAt).DayNumber) is >= 7 and <= 15)
            .WithMessage("İkinci toplantı ilk toplantıdan en az 7, en çok 15 gün sonra olmalıdır.");
        RuleFor(x => x.Agenda).Must(a => a is null || a.Count <= 50).WithMessage("En fazla 50 gündem maddesi eklenebilir.");
        RuleForEach(x => x.Agenda).ChildRules(item =>
        {
            item.RuleFor(i => i.Title).Must(HasText).WithMessage("Madde başlığı zorunludur.")
                .MaximumLength(300).WithMessage("Madde başlığı en fazla 300 karakter olabilir.");
            item.RuleFor(i => i.Description).MaximumLength(2000).WithMessage("Madde açıklaması en fazla 2000 karakter olabilir.");
            item.RuleFor(i => i.DecisionType).IsInEnum().WithMessage("Karar türünü seçin.");
        });
    }

    private static bool HasText(string? text) => !string.IsNullOrWhiteSpace(text);

    /// <summary>Takvim günü Türkiye saatiyle.</summary>
    private static DateOnly Day(DateTimeOffset at) =>
        at.UtcDateTime > DateTime.MaxValue.AddDays(-1) ? DateOnly.MaxValue : DateOnly.FromDateTime(at.UtcDateTime.AddHours(3));
}

internal sealed class AssemblyOwnersRequestValidator : AbstractValidator<AssemblyOwnersRequest>
{
    public AssemblyOwnersRequestValidator()
    {
        RuleFor(x => x.Units).Must(u => u is { Count: > 0 } && u.Select(x => x.UnitId).Distinct().Count() == u.Count)
            .WithMessage("Değişecek bölümleri birer kez gönderin.");
        RuleForEach(x => x.Units).Must(u => (u.Name?.Trim().Length ?? 0) <= 200).WithMessage("Malik adı en fazla 200 karakter olabilir.");
    }
}

internal sealed class AssemblyReasonRequestValidator : AbstractValidator<AssemblyReasonRequest>
{
    public AssemblyReasonRequestValidator() =>
        RuleFor(x => x.Reason).Must(r => !string.IsNullOrWhiteSpace(r)).WithMessage("Gerekçe zorunludur.")
            .MaximumLength(1000).WithMessage("Gerekçe en fazla 1000 karakter olabilir.");
}

internal sealed class AssemblyBoardRequestValidator : AbstractValidator<AssemblyBoardRequest>
{
    public AssemblyBoardRequestValidator()
    {
        RuleFor(x => x.ChairName).MaximumLength(200).WithMessage("Ad en fazla 200 karakter olabilir.");
        RuleFor(x => x.ClerkName).MaximumLength(200).WithMessage("Ad en fazla 200 karakter olabilir.");
    }
}

internal sealed class AssemblyAttendanceRequestValidator : AbstractValidator<AssemblyAttendanceRequest>
{
    public AssemblyAttendanceRequestValidator()
    {
        RuleFor(x => x.Changes).Must(c => c is { Count: > 0 } && c.Select(x => x.OwnerId).Distinct().Count() == c.Count)
            .WithMessage("Değişecek malikleri birer kez gönderin.");
        RuleForEach(x => x.Changes).ChildRules(c =>
        {
            c.RuleFor(x => x.Kind).IsInEnum().WithMessage("Geçersiz katılım türü.");
            c.RuleFor(x => x.ProxyName).MaximumLength(200).WithMessage("Vekilin adı en fazla 200 karakter olabilir.");
        });
    }
}

internal sealed class AssemblyVotesRequestValidator : AbstractValidator<AssemblyVotesRequest>
{
    public AssemblyVotesRequestValidator()
    {
        RuleFor(x => x.Votes).Must(v => v is null || v.Select(x => x.OwnerId).Distinct().Count() == v.Count)
            .WithMessage("Her malik için tek oy gönderin.");
        RuleForEach(x => x.Votes).ChildRules(v =>
        {
            v.RuleFor(x => x.Choice).IsInEnum().WithMessage("Geçersiz oy.");
            v.RuleFor(x => x.Reason).MaximumLength(1000).WithMessage("Karşı oy nedeni en fazla 1000 karakter olabilir.");
        });
        RuleFor(x => x.DecisionText).MaximumLength(4000).WithMessage("Karar metni en fazla 4000 karakter olabilir.");
        RuleFor(x => x.Result).IsInEnum().WithMessage("Geçersiz sonuç.");
        RuleFor(x => x.ResultNote).MaximumLength(1000).WithMessage("Not en fazla 1000 karakter olabilir.");
    }
}
