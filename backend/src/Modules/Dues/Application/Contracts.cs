using FluentValidation;
using Siteteskop.Modules.Dues.Domain;

namespace Siteteskop.Modules.Dues.Application;

public enum AccrualStatus
{
    /// <summary>Geçerli</summary>
    Active = 1,
    /// <summary>İptal edildi (ters kaydı var)</summary>
    Reversed = 2,
    /// <summary>Bu kayıt bir iptal (ters) kaydı</summary>
    Reversal = 3,
}

/// <summary>
/// Tahakkuk oluşturma / önizleme isteği. <see cref="MonthCount"/> &gt; 1 ise (yalnızca aidat) dönemden başlayarak
/// ardışık aylar için ayrı tahakkuklar oluşturulur; tarihler her ay bir ay ileri kayar.
/// </summary>
public sealed record AccrualRequest(
    AccrualKind Kind,
    string? Title,
    string? Description,
    int? PeriodYear,
    int? PeriodMonth,
    DateOnly AccrualDate,
    DateOnly DueDate,
    DistributionMethod Method,
    AmountBasis Basis,
    decimal Amount,
    IReadOnlyList<string>? UnitTypes = null,
    IReadOnlyList<Guid>? BlockIds = null,
    int MonthCount = 1);

public sealed record ReverseAccrualRequest(string Reason);

public sealed record AccrualLineDto(
    Guid UnitId,
    Guid BlockId,
    string BlockName,
    string UnitNumber,
    int Floor,
    string UnitType,
    decimal Weight,
    decimal Amount);

public sealed record AccrualPreviewDto(
    IReadOnlyList<string> Titles,
    int MonthCount,
    int UnitCount,
    decimal AmountPerPeriod,
    decimal GrandTotal,
    IReadOnlyList<AccrualLineDto> Lines);

public sealed record AccrualDto(
    Guid Id,
    AccrualKind Kind,
    string Title,
    string? Description,
    int? PeriodYear,
    int? PeriodMonth,
    DateOnly AccrualDate,
    DateOnly DueDate,
    DistributionMethod Method,
    AmountBasis Basis,
    decimal InputAmount,
    decimal TotalAmount,
    int UnitCount,
    IReadOnlyList<string> UnitTypes,
    IReadOnlyList<Guid> BlockIds,
    AccrualStatus Status,
    Guid? ReversalOfId,
    Guid? ReversedById,
    string? ReversalReason,
    DateTimeOffset CreatedAt,
    string? CreatedByName);

public sealed record AccrualDetailDto(AccrualDto Accrual, IReadOnlyList<AccrualLineDto> Lines);

/// <summary>Bir bağımsız bölüme yazılmış tahakkuk satırı (cari ekstrenin borç tarafı).</summary>
public sealed record UnitAccrualDto(
    Guid AccrualId,
    AccrualKind Kind,
    string Title,
    int? PeriodYear,
    int? PeriodMonth,
    DateOnly AccrualDate,
    DateOnly DueDate,
    decimal Amount,
    AccrualStatus Status);

public sealed record AccrualListQuery(
    AccrualKind? Kind = null,
    int? Year = null,
    AccrualStatus? Status = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 25);

// ---------- Validators ----------
internal sealed class AccrualRequestValidator : AbstractValidator<AccrualRequest>
{
    public const int MaxMonths = 12;
    public const decimal MaxAmount = 1_000_000_000m;

    public AccrualRequestValidator()
    {
        RuleFor(x => x.Kind).IsInEnum().WithMessage("Geçersiz tahakkuk türü.");
        RuleFor(x => x.Method).IsInEnum().WithMessage("Geçersiz dağıtım yöntemi.");
        RuleFor(x => x.Basis).IsInEnum().WithMessage("Geçersiz tutar türü.");

        RuleFor(x => x.Title).NotEmpty().When(x => x.Kind != AccrualKind.Dues)
            .WithMessage("Başlık zorunludur.");
        RuleFor(x => x.Title).MaximumLength(200).WithMessage("Başlık en fazla 200 karakter olabilir.");
        RuleFor(x => x.Description).MaximumLength(1000).WithMessage("Açıklama en fazla 1000 karakter olabilir.");

        RuleFor(x => x.PeriodYear).NotNull().When(x => x.Kind == AccrualKind.Dues).WithMessage("Aidat için dönem (yıl) zorunludur.");
        RuleFor(x => x.PeriodMonth).NotNull().When(x => x.Kind == AccrualKind.Dues).WithMessage("Aidat için dönem (ay) zorunludur.");
        RuleFor(x => x.PeriodYear).InclusiveBetween(2000, 2100).When(x => x.PeriodYear is not null).WithMessage("Geçersiz yıl.");
        RuleFor(x => x.PeriodMonth).InclusiveBetween(1, 12).When(x => x.PeriodMonth is not null).WithMessage("Ay 1 ile 12 arasında olmalıdır.");
        RuleFor(x => x.PeriodMonth).NotNull().When(x => x.PeriodYear is not null).WithMessage("Dönem için ay da seçilmelidir.");
        RuleFor(x => x.PeriodYear).NotNull().When(x => x.PeriodMonth is not null).WithMessage("Dönem için yıl da seçilmelidir.");

        RuleFor(x => x.MonthCount).InclusiveBetween(1, MaxMonths).WithMessage($"Ay sayısı 1 ile {MaxMonths} arasında olmalıdır.");
        RuleFor(x => x.MonthCount).Equal(1).When(x => x.Kind != AccrualKind.Dues)
            .WithMessage("Birden fazla ay yalnızca aidat tahakkukunda oluşturulabilir.");

        RuleFor(x => x.DueDate).GreaterThanOrEqualTo(x => x.AccrualDate).WithMessage("Son ödeme tarihi tahakkuk tarihinden önce olamaz.");

        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("Tutar sıfırdan büyük olmalıdır.")
            .LessThanOrEqualTo(MaxAmount).WithMessage("Tutar çok büyük.")
            .Must(a => decimal.Round(a, 2) == a).WithMessage("Tutar en fazla 2 ondalık basamak içerebilir.");

        RuleFor(x => x.Basis).NotEqual(AmountBasis.PerUnit).When(x => x.Method == DistributionMethod.LandShare)
            .WithMessage("Arsa payına göre dağıtımda yalnızca toplam tutar girilebilir.");
    }
}

internal sealed class ReverseAccrualRequestValidator : AbstractValidator<ReverseAccrualRequest>
{
    public ReverseAccrualRequestValidator() =>
        RuleFor(x => x.Reason).NotEmpty().WithMessage("İptal gerekçesi zorunludur.")
            .MaximumLength(500).WithMessage("Gerekçe en fazla 500 karakter olabilir.");
}

// ---------- Tahsilat ----------
public enum PaymentStatus
{
    /// <summary>Geçerli</summary>
    Active = 1,
    /// <summary>İptal edildi (ters kaydı var)</summary>
    Reversed = 2,
    /// <summary>Bu kayıt bir iptal (ters) kaydı</summary>
    Reversal = 3,
}

/// <summary>
/// Tahsilat isteği. Tutar önce işlemiş gecikme tazminatına, sonra en eski vadeli borca mahsup edilir; artan avans olur.
/// <see cref="WaiveLateFee"/> ise ödeme tarihine kadar işlemiş tazminattan vazgeçilir.
/// </summary>
public sealed record PaymentRequest(
    Guid UnitId,
    DateOnly PaymentDate,
    decimal Amount,
    PaymentMethod Method,
    string? PayerName = null,
    string? Reference = null,
    string? Description = null,
    bool WaiveLateFee = false,
    // Paranın girdiği kasa/banka hesabı; boşsa sitenin varsayılan hesabı.
    Guid? AccountId = null);

public sealed record ReversePaymentRequest(string Reason);

public sealed record AllocationDto(
    Guid AccrualLineId,
    Guid AccrualId,
    string Title,
    DateOnly DueDate,
    AllocationKind Kind,
    decimal Amount);

public sealed record PaymentPreviewDto(
    Guid UnitId,
    decimal Amount,
    decimal OpenPrincipalBefore,
    decimal LateFeeDueBefore,
    decimal PrincipalAmount,
    decimal LateFeeAmount,
    decimal WaivedAmount,
    decimal AdvanceAmount,
    decimal OpenPrincipalAfter,
    IReadOnlyList<AllocationDto> Allocations);

public sealed record PaymentDto(
    Guid Id,
    int? ReceiptNo,
    Guid UnitId,
    string BlockName,
    string UnitNumber,
    DateOnly PaymentDate,
    decimal Amount,
    PaymentMethod Method,
    Guid AccountId,
    string AccountName,
    string? PayerName,
    string? Reference,
    string? Description,
    // Anaparaya mahsup edilen (sonradan avanstan yapılan mahsuplar dahil).
    decimal PrincipalAmount,
    decimal LateFeeAmount,
    decimal WaivedAmount,
    // Henüz mahsup edilmemiş kısım.
    decimal AdvanceAmount,
    PaymentStatus Status,
    Guid? ReversalOfId,
    Guid? ReversedById,
    string? ReversalReason,
    DateTimeOffset CreatedAt,
    string? CreatedByName);

public sealed record PaymentDetailDto(PaymentDto Payment, IReadOnlyList<AllocationDto> Allocations);

public sealed record PaymentListQuery(
    Guid? UnitId = null,
    Guid? AccountId = null,
    DateOnly? From = null,
    DateOnly? To = null,
    PaymentMethod? Method = null,
    PaymentStatus? Status = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 25);

// ---------- Cari (daire hesabı) ----------
public sealed record UnitBalanceDto(
    Guid UnitId,
    Guid BlockId,
    string BlockName,
    string UnitNumber,
    int Floor,
    string UnitType,
    // Artı: borç, eksi: alacak (avans).
    decimal Balance,
    decimal OpenPrincipal,
    decimal OverduePrincipal,
    decimal LateFeeDue,
    decimal Advance,
    DateOnly? LastPaymentDate);

public sealed record LedgerSummaryDto(
    int UnitCount,
    int DebtorCount,
    decimal OpenPrincipal,
    decimal OverduePrincipal,
    decimal LateFeeDue,
    decimal Advance,
    decimal CollectedThisMonth);

public enum LedgerEntryType
{
    /// <summary>Tahakkuk (borç)</summary>
    Accrual = 1,
    /// <summary>Tahakkuk iptali</summary>
    AccrualReversal = 2,
    /// <summary>Tahsil edilen gecikme tazminatı (borç)</summary>
    LateFee = 3,
    /// <summary>Tahsilat (alacak)</summary>
    Payment = 4,
    /// <summary>Tahsilat iptali</summary>
    PaymentReversal = 5,
}

public sealed record LedgerEntryDto(
    DateOnly Date,
    LedgerEntryType Type,
    string Description,
    decimal Debit,
    decimal Credit,
    decimal Balance,
    Guid? AccrualId,
    Guid? PaymentId);

public sealed record OpenItemDto(
    Guid AccrualLineId,
    Guid AccrualId,
    string Title,
    AccrualKind Kind,
    DateOnly AccrualDate,
    DateOnly DueDate,
    decimal Amount,
    decimal Paid,
    decimal Remaining,
    int DaysOverdue,
    decimal LateFeeDue);

public sealed record UnitLedgerDto(
    UnitBalanceDto Unit,
    DateOnly AsOf,
    // Bugün ödenmesi gereken: vadesi geçmiş anapara + işlemiş tazminat - avans (en az 0).
    decimal DueNow,
    IReadOnlyList<OpenItemDto> OpenItems,
    IReadOnlyList<LedgerEntryDto> Entries);

/// <summary>Bir ayın tahakkuk ve tahsilat toplamı (iptaller düşülmüş, net). <c>Month</c> ayın ilk günüdür.</summary>
public sealed record LedgerMonthDto(DateOnly Month, decimal Accrued, decimal Collected);

/// <summary>Sakinin (giriş yapan kullanıcının) halen oturduğu bir bölümün carisi.</summary>
public sealed record MyUnitLedgerDto(
    UnitBalanceDto Unit,
    // Malik ya da kiracı.
    string Relation,
    DateOnly AsOf,
    decimal DueNow,
    IReadOnlyList<OpenItemDto> OpenItems);

public sealed record LedgerListQuery(
    string? Search = null,
    Guid? BlockId = null,
    bool OnlyDebtors = false,
    // "unit" (blok/kat/numara, varsayılan) veya "debt" (en çok borçlu önce).
    string? Sort = null,
    int Page = 1,
    int PageSize = 50);

internal sealed class PaymentRequestValidator : AbstractValidator<PaymentRequest>
{
    public PaymentRequestValidator()
    {
        RuleFor(x => x.UnitId).NotEmpty().WithMessage("Bağımsız bölüm seçilmelidir.");
        RuleFor(x => x.Method).IsInEnum().WithMessage("Geçersiz tahsilat yöntemi.");
        RuleFor(x => x.PaymentDate).GreaterThanOrEqualTo(new DateOnly(2000, 1, 1)).WithMessage("Geçersiz ödeme tarihi.");
        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("Tutar sıfırdan büyük olmalıdır.")
            .LessThanOrEqualTo(AccrualRequestValidator.MaxAmount).WithMessage("Tutar çok büyük.")
            .Must(a => decimal.Round(a, 2) == a).WithMessage("Tutar en fazla 2 ondalık basamak içerebilir.");
        RuleFor(x => x.PayerName).MaximumLength(200).WithMessage("Ödeyen adı en fazla 200 karakter olabilir.");
        RuleFor(x => x.Reference).MaximumLength(100).WithMessage("Referans en fazla 100 karakter olabilir.");
        RuleFor(x => x.Description).MaximumLength(1000).WithMessage("Açıklama en fazla 1000 karakter olabilir.");
    }
}

internal sealed class ReversePaymentRequestValidator : AbstractValidator<ReversePaymentRequest>
{
    public ReversePaymentRequestValidator() =>
        RuleFor(x => x.Reason).NotEmpty().WithMessage("İptal gerekçesi zorunludur.")
            .MaximumLength(500).WithMessage("Gerekçe en fazla 500 karakter olabilir.");
}
