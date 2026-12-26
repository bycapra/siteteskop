using System.Globalization;
using FluentValidation;
using Siteteskop.Modules.Governance.Domain;

namespace Siteteskop.Modules.Governance.Application;

public sealed record PollRequest(
    string? Question,
    string? Description,
    PollAudience Audience,
    DateTimeOffset EndsAt,
    IReadOnlyList<string?>? Options);

public sealed record PollEndRequest(DateTimeOffset EndsAt);

public sealed record PollVoteRequest(Guid OptionId);

public sealed record PollListQuery(PollStatus? Status = null, int Page = 1, int PageSize = 20);

/// <param name="EligibleUnits">Oy hakkı olan sakini kayıtlı bölümler ile oy vermiş bölümlerin toplamı.</param>
/// <param name="AwaitingMyVote">Anket açık ve kullanıcının oy vermediği bir bölümü var.</param>
public sealed record PollListItem(
    Guid Id,
    string Question,
    PollAudience Audience,
    PollStatus Status,
    DateTimeOffset EndsAt,
    DateTimeOffset? PublishedAt,
    int VotedUnits,
    int EligibleUnits,
    bool AwaitingMyVote);

/// <param name="Votes">Yalnız biten ankette dolu; öncesinde yönetici dahil herkese boş döner.</param>
public sealed record PollOptionDto(Guid Id, string Text, int? Votes, decimal? Percent);

/// <summary>Kullanıcının bu ankette oy hakkı olan bölümü ve o bölümün şu anki seçimi.</summary>
/// <param name="OptionId">Oy verilmişse ama kullanıcı daireye oydan sonra bağlanmışsa boş döner (<paramref name="Voted"/> yine doğrudur).</param>
public sealed record MyPollUnitDto(Guid UnitId, string BlockName, string UnitNumber, bool Voted, Guid? OptionId);

public sealed record PollDto(
    Guid Id,
    string Question,
    string? Description,
    PollAudience Audience,
    PollStatus Status,
    DateTimeOffset EndsAt,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? EndedAt,
    int VotedUnits,
    int EligibleUnits,
    IReadOnlyList<PollOptionDto> Options,
    IReadOnlyList<MyPollUnitDto> MyUnits);

internal sealed class PollRequestValidator : AbstractValidator<PollRequest>
{
    private static readonly StringComparer Tr = StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), ignoreCase: true);

    public PollRequestValidator()
    {
        RuleFor(x => x.Question).Must(t => !string.IsNullOrWhiteSpace(t)).WithMessage("Soru zorunludur.")
            .MaximumLength(300).WithMessage("Soru en fazla 300 karakter olabilir.");
        RuleFor(x => x.Description).MaximumLength(4000).WithMessage("Açıklama en fazla 4000 karakter olabilir.");
        RuleFor(x => x.Audience).IsInEnum().WithMessage("Kimlerin oy verebileceğini seçin.");
        RuleFor(x => x.EndsAt).Must(e => e > DateTimeOffset.UtcNow).WithMessage("Bitiş zamanı ileride olmalıdır.");
        RuleFor(x => x.Options).Cascade(CascadeMode.Stop)
            .Must(o => o is { Count: >= 2 and <= 10 }).WithMessage("En az 2, en fazla 10 seçenek girin.")
            .Must(o => o!.All(t => !string.IsNullOrWhiteSpace(t))).WithMessage("Seçenek boş olamaz.")
            .Must(o => o!.All(t => t!.Trim().Length <= 200)).WithMessage("Seçenek en fazla 200 karakter olabilir.")
            .Must(o => o!.Select(t => t!.Trim()).Distinct(Tr).Count() == o!.Count).WithMessage("Seçenekler birbirinden farklı olmalıdır.");
    }
}
