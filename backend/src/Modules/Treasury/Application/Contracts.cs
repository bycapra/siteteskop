using FluentValidation;
using Siteteskop.Modules.Treasury.Domain;
using Siteteskop.Shared.Validation;

namespace Siteteskop.Modules.Treasury.Application;

// ---------- Hesaplar ----------
public sealed record CashAccountRequest(
    string Name,
    CashAccountType Type,
    string? BankName = null,
    string? Iban = null,
    bool IsActive = true,
    bool IsDefault = false);

public sealed record CashAccountDto(
    Guid Id,
    string Name,
    CashAccountType Type,
    string? BankName,
    string? Iban,
    bool IsActive,
    bool IsDefault,
    // Tahsilatlar + gelirler - giderler (iptaller dahil).
    decimal Balance,
    decimal PaymentsTotal,
    decimal IncomeTotal,
    decimal ExpenseTotal);

// ---------- Kategoriler ----------
public sealed record CashCategoryRequest(CashEntryKind Kind, string Name, bool IsActive = true, int SortOrder = 0);

public sealed record CashCategoryDto(Guid Id, CashEntryKind Kind, string Name, bool IsActive, int SortOrder, bool InUse);

// ---------- Gelir / gider ----------
public enum CashEntryStatus
{
    /// <summary>Geçerli</summary>
    Active = 1,
    /// <summary>İptal edildi (ters kaydı var)</summary>
    Reversed = 2,
    /// <summary>Bu kayıt bir iptal (ters) kaydı</summary>
    Reversal = 3,
}

public sealed record CashEntryRequest(
    CashEntryKind Kind,
    DateOnly Date,
    Guid AccountId,
    Guid CategoryId,
    decimal Amount,
    string Description,
    string? Counterparty = null,
    string? DocumentNo = null);

public sealed record ReverseCashEntryRequest(string Reason);

public sealed record CashEntryDto(
    Guid Id,
    CashEntryKind Kind,
    DateOnly Date,
    Guid AccountId,
    string AccountName,
    Guid CategoryId,
    string CategoryName,
    decimal Amount,
    string Description,
    string? Counterparty,
    string? DocumentNo,
    CashEntryStatus Status,
    Guid? ReversalOfId,
    Guid? ReversedById,
    string? ReversalReason,
    DateTimeOffset CreatedAt,
    string? CreatedByName);

public sealed record CashEntryListQuery(
    CashEntryKind? Kind = null,
    Guid? AccountId = null,
    Guid? CategoryId = null,
    DateOnly? From = null,
    DateOnly? To = null,
    CashEntryStatus? Status = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 25);

/// <summary>Listedeki filtrelere uyan geçerli kayıtların toplamı (iptaller net sıfırlanır).</summary>
public sealed record CashEntryTotalsDto(decimal Income, decimal Expense, decimal Net);

public sealed record CashEntryPageDto(
    IReadOnlyList<CashEntryDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    CashEntryTotalsDto Totals);

// ---------- Validators ----------
internal sealed class CashAccountRequestValidator : AbstractValidator<CashAccountRequest>
{
    public CashAccountRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Hesap adı zorunludur.")
            .MaximumLength(100).WithMessage("Hesap adı en fazla 100 karakter olabilir.");
        RuleFor(x => x.Type).IsInEnum().WithMessage("Geçersiz hesap türü.");
        RuleFor(x => x.BankName).MaximumLength(100).WithMessage("Banka adı en fazla 100 karakter olabilir.");
        RuleFor(x => x.Iban).TurkishIban();
        RuleFor(x => x.IsActive).Equal(true).When(x => x.IsDefault)
            .WithMessage("Varsayılan hesap pasif olamaz.");
    }
}

internal sealed class CashCategoryRequestValidator : AbstractValidator<CashCategoryRequest>
{
    public CashCategoryRequestValidator()
    {
        RuleFor(x => x.Kind).IsInEnum().WithMessage("Geçersiz kategori türü.");
        RuleFor(x => x.Name).NotEmpty().WithMessage("Kategori adı zorunludur.")
            .MaximumLength(100).WithMessage("Kategori adı en fazla 100 karakter olabilir.");
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10_000);
    }
}

internal sealed class CashEntryRequestValidator : AbstractValidator<CashEntryRequest>
{
    public const decimal MaxAmount = 1_000_000_000m;

    public CashEntryRequestValidator()
    {
        RuleFor(x => x.Kind).IsInEnum().WithMessage("Geçersiz kayıt türü.");
        RuleFor(x => x.Date).GreaterThanOrEqualTo(new DateOnly(2000, 1, 1)).WithMessage("Geçersiz tarih.");
        RuleFor(x => x.AccountId).NotEmpty().WithMessage("Hesap seçilmelidir.");
        RuleFor(x => x.CategoryId).NotEmpty().WithMessage("Kategori seçilmelidir.");
        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("Tutar sıfırdan büyük olmalıdır.")
            .LessThanOrEqualTo(MaxAmount).WithMessage("Tutar çok büyük.")
            .Must(a => decimal.Round(a, 2) == a).WithMessage("Tutar en fazla 2 ondalık basamak içerebilir.");
        RuleFor(x => x.Description).NotEmpty().WithMessage("Açıklama zorunludur.")
            .MaximumLength(500).WithMessage("Açıklama en fazla 500 karakter olabilir.");
        RuleFor(x => x.Counterparty).MaximumLength(200).WithMessage("En fazla 200 karakter olabilir.");
        RuleFor(x => x.DocumentNo).MaximumLength(100).WithMessage("Belge no en fazla 100 karakter olabilir.");
    }
}

internal sealed class ReverseCashEntryRequestValidator : AbstractValidator<ReverseCashEntryRequest>
{
    public ReverseCashEntryRequestValidator() =>
        RuleFor(x => x.Reason).NotEmpty().WithMessage("İptal gerekçesi zorunludur.")
            .MaximumLength(500).WithMessage("Gerekçe en fazla 500 karakter olabilir.");
}

/// <summary>Bir ayın aidat dışı gelir ve gider toplamı (iptaller düşülmüş, net). <c>Month</c> ayın ilk günüdür.</summary>
public sealed record CashMonthDto(DateOnly Month, decimal Income, decimal Expense);
