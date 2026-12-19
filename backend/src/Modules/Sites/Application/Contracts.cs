using FluentValidation;
using Siteteskop.Modules.Sites.Domain;
using Siteteskop.Shared.Validation;

namespace Siteteskop.Modules.Sites.Application;

// ---------- Site ----------
public sealed record SiteDto(
    Guid Id,
    string Name,
    ManagementType ManagementType,
    string? Address,
    string? City,
    string? District,
    string? TaxOffice,
    string? TaxNumber,
    string? Iban,
    string? Phone,
    string? Email,
    bool IsActive,
    int BlockCount,
    int UnitCount,
    DateTimeOffset CreatedAt);

public sealed record SiteRequest(
    string Name,
    ManagementType ManagementType,
    string? Address,
    string? City,
    string? District,
    string? TaxOffice,
    string? TaxNumber,
    string? Iban,
    string? Phone,
    string? Email,
    bool IsActive = true);

// ---------- Block ----------
public sealed record BlockDto(Guid Id, string Name, int? FloorCount, string? Description, int UnitCount);

public sealed record BlockRequest(string Name, int? FloorCount, string? Description);

// ---------- Unit ----------
public sealed record UnitDto(
    Guid Id,
    Guid BlockId,
    string BlockName,
    string Number,
    int Floor,
    UnitType Type,
    decimal? GrossArea,
    decimal? NetArea,
    int? LandShareNumerator,
    int? LandShareDenominator,
    string? RoomCount,
    string? Notes);

public sealed record UnitRequest(
    Guid BlockId,
    string Number,
    int Floor,
    UnitType Type,
    decimal? GrossArea,
    decimal? NetArea,
    int? LandShareNumerator,
    int? LandShareDenominator,
    string? RoomCount,
    string? Notes);

public sealed record UnitListQuery(
    Guid? BlockId = null,
    UnitType? Type = null,
    int? Floor = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 50);

public enum UnitNumbering
{
    /// <summary>Blok içinde sıralı: 1, 2, 3, ...</summary>
    Sequential = 1,
    /// <summary>Kat bazlı: 101, 102, 201, ... (zemin: Z1, bodrum: B1-1)</summary>
    FloorBased = 2,
}

public sealed record BulkCreateUnitsRequest(
    int FromFloor,
    int ToFloor,
    int UnitsPerFloor,
    UnitNumbering Numbering = UnitNumbering.Sequential,
    int? StartNumber = null,
    UnitType Type = UnitType.Apartment,
    decimal? GrossArea = null,
    decimal? NetArea = null,
    string? RoomCount = null);

public sealed record BulkCreateUnitsResponse(int CreatedCount, IReadOnlyList<UnitDto> Units);

public sealed record UnitSummaryDto(
    int TotalUnits,
    IReadOnlyDictionary<UnitType, int> ByType,
    decimal TotalGrossArea,
    decimal TotalNetArea,
    LandShareSummary LandShare);

/// <summary>
/// Arsa payı tutarlılık özeti. Tüm birimlerde arsa payı girilmiş ve toplamı 1'e eşitse tutarlıdır.
/// </summary>
public sealed record LandShareSummary(
    int UnitsWithShare,
    int UnitsWithoutShare,
    IReadOnlyList<int> Denominators,
    decimal Total,
    bool IsConsistent,
    string? Warning);

// ---------- Sakin (bağımsız bölüm - kullanıcı bağı) ----------
public sealed record ResidentDto(
    Guid Id,
    Guid UnitId,
    Guid BlockId,
    string BlockName,
    string UnitNumber,
    int Floor,
    Guid UserId,
    string FullName,
    string Email,
    string? PhoneNumber,
    ResidencyType Type,
    DateOnly? MoveInDate,
    DateOnly? MoveOutDate);

public sealed record CreateResidentRequest(
    Guid UnitId,
    Guid UserId,
    ResidencyType Type,
    DateOnly? MoveInDate = null,
    DateOnly? MoveOutDate = null);

public sealed record UpdateResidentRequest(ResidencyType Type, DateOnly? MoveInDate, DateOnly? MoveOutDate);

/// <summary>Varsayılan olarak yalnızca güncel (taşınmamış) sakinler listelenir.</summary>
public sealed record ResidentListQuery(Guid? UnitId = null, Guid? UserId = null, bool IncludePast = false);

// ---------- Validators ----------
internal sealed class SiteRequestValidator : AbstractValidator<SiteRequest>
{
    public SiteRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Site adı zorunludur.").MaximumLength(200);
        RuleFor(x => x.ManagementType).IsInEnum();
        RuleFor(x => x.Address).MaximumLength(500);
        RuleFor(x => x.City).MaximumLength(100);
        RuleFor(x => x.District).MaximumLength(100);
        RuleFor(x => x.TaxOffice).MaximumLength(100);
        RuleFor(x => x.TaxNumber).Matches(@"^\d{10,11}$").When(x => !string.IsNullOrWhiteSpace(x.TaxNumber))
            .WithMessage("Vergi/TC kimlik no 10 veya 11 haneli olmalı.");
        RuleFor(x => x.Iban)
            .Must(BeValidIban!).When(x => !string.IsNullOrWhiteSpace(x.Iban))
            .WithMessage("Geçerli bir TR IBAN girin.");
        RuleFor(x => x.Phone).TurkishPhone();
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("Geçerli bir e-posta girin.");
    }

    /// <summary>TR IBAN: 26 karakter, mod-97 kontrolü.</summary>
    internal static bool BeValidIban(string iban)
    {
        var s = iban.Replace(" ", "").ToUpperInvariant();
        if (s.Length != 26 || !s.StartsWith("TR") || !s.Skip(2).All(char.IsDigit))
            return false;

        var rearranged = s[4..] + s[..4];
        var remainder = 0;
        foreach (var c in rearranged)
        {
            var value = char.IsDigit(c) ? (c - '0').ToString() : (c - 'A' + 10).ToString();
            foreach (var d in value)
                remainder = (remainder * 10 + (d - '0')) % 97;
        }
        return remainder == 1;
    }
}

internal sealed class BlockRequestValidator : AbstractValidator<BlockRequest>
{
    public BlockRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Blok adı zorunludur.").MaximumLength(100);
        RuleFor(x => x.FloorCount).InclusiveBetween(1, 200).When(x => x.FloorCount is not null);
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

internal sealed class UnitRequestValidator : AbstractValidator<UnitRequest>
{
    public UnitRequestValidator()
    {
        RuleFor(x => x.BlockId).NotEmpty().WithMessage("Blok seçilmelidir.");
        RuleFor(x => x.Number).NotEmpty().WithMessage("Bağımsız bölüm no zorunludur.").MaximumLength(20);
        RuleFor(x => x.Floor).InclusiveBetween(-10, 200).WithMessage("Kat -10 ile 200 arasında olmalı.");
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.GrossArea).GreaterThan(0).When(x => x.GrossArea is not null);
        RuleFor(x => x.NetArea).GreaterThan(0).When(x => x.NetArea is not null);
        RuleFor(x => x.NetArea).LessThanOrEqualTo(x => x.GrossArea)
            .When(x => x.NetArea is not null && x.GrossArea is not null)
            .WithMessage("Net alan brüt alandan büyük olamaz.");
        RuleFor(x => x.RoomCount).MaximumLength(20);
        RuleFor(x => x.Notes).MaximumLength(1000);

        RuleFor(x => x)
            .Must(x => (x.LandShareNumerator is null) == (x.LandShareDenominator is null))
            .WithName("landShare")
            .WithMessage("Arsa payının hem payı hem paydası girilmeli.");
        RuleFor(x => x.LandShareNumerator).GreaterThan(0).When(x => x.LandShareNumerator is not null);
        RuleFor(x => x.LandShareDenominator).GreaterThan(0).When(x => x.LandShareDenominator is not null);
        RuleFor(x => x.LandShareNumerator).LessThanOrEqualTo(x => x.LandShareDenominator)
            .When(x => x.LandShareNumerator is not null && x.LandShareDenominator is not null)
            .WithMessage("Arsa payı paydadan büyük olamaz.");
    }
}

internal sealed class BulkCreateUnitsRequestValidator : AbstractValidator<BulkCreateUnitsRequest>
{
    public const int MaxUnits = 500;

    public BulkCreateUnitsRequestValidator()
    {
        RuleFor(x => x.FromFloor).InclusiveBetween(-10, 200);
        RuleFor(x => x.ToFloor).InclusiveBetween(-10, 200)
            .GreaterThanOrEqualTo(x => x.FromFloor).WithMessage("Bitiş katı başlangıç katından küçük olamaz.");
        RuleFor(x => x.UnitsPerFloor).InclusiveBetween(1, 50).WithMessage("Kat başına birim 1-50 arasında olmalı.");
        RuleFor(x => x.Numbering).IsInEnum();
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.StartNumber).GreaterThan(0).When(x => x.StartNumber is not null);
        RuleFor(x => x.GrossArea).GreaterThan(0).When(x => x.GrossArea is not null);
        RuleFor(x => x.NetArea).GreaterThan(0).When(x => x.NetArea is not null);
        RuleFor(x => x)
            .Must(x => (x.ToFloor - x.FromFloor + 1) * x.UnitsPerFloor <= MaxUnits)
            .WithName("unitsPerFloor")
            .WithMessage($"Tek seferde en fazla {MaxUnits} birim oluşturulabilir.");
    }
}

internal sealed class CreateResidentRequestValidator : AbstractValidator<CreateResidentRequest>
{
    public CreateResidentRequestValidator()
    {
        RuleFor(x => x.UnitId).NotEmpty().WithMessage("Bağımsız bölüm seçilmelidir.");
        RuleFor(x => x.UserId).NotEmpty().WithMessage("Kullanıcı seçilmelidir.");
        RuleFor(x => x.Type).IsInEnum().WithMessage("Geçersiz ilişki türü.");
        RuleFor(x => x.MoveOutDate).GreaterThanOrEqualTo(x => x.MoveInDate)
            .When(x => x.MoveOutDate is not null && x.MoveInDate is not null)
            .WithMessage("Çıkış tarihi giriş tarihinden önce olamaz.");
    }
}

internal sealed class UpdateResidentRequestValidator : AbstractValidator<UpdateResidentRequest>
{
    public UpdateResidentRequestValidator()
    {
        RuleFor(x => x.Type).IsInEnum().WithMessage("Geçersiz ilişki türü.");
        RuleFor(x => x.MoveOutDate).GreaterThanOrEqualTo(x => x.MoveInDate)
            .When(x => x.MoveOutDate is not null && x.MoveInDate is not null)
            .WithMessage("Çıkış tarihi giriş tarihinden önce olamaz.");
    }
}
