using FluentValidation;
using Siteteskop.Modules.Documents.Domain;

namespace Siteteskop.Modules.Documents.Application;

/// <summary>
/// Belge bilgileri. Yüklemede form alanları olarak (dosyayla birlikte), düzenlemede JSON olarak gelir. Bilerek özellikli
/// yazıldı: form eşleyici, kurucu parametrelerini varsayılanı olsa da zorunlu sayar.
/// </summary>
public sealed record DocumentRequest
{
    public string? Title { get; init; }
    public Guid CategoryId { get; init; }
    public DateOnly? DocumentDate { get; init; }

    /// <summary>Tarayıcı çok parçalı formda satır sonunu CRLF gönderir; uzunluk sınırı ekrandakiyle aynı sayılsın diye LF yapılır.</summary>
    public string? Description { get; init => field = value?.ReplaceLineEndings("\n"); }


    public DocumentVisibility Visibility { get; init; } = DocumentVisibility.Management;
}

public sealed record DocumentDto(
    Guid Id,
    string Title,
    Guid CategoryId,
    string CategoryName,
    DateOnly DocumentDate,
    string? Description,
    DocumentVisibility Visibility,
    string FileName,
    string ContentType,
    long Size,
    DateTimeOffset CreatedAt);

public sealed record DocumentListQuery(
    string? Search = null,
    Guid? CategoryId = null,
    DocumentVisibility? Visibility = null,
    int Page = 1,
    int PageSize = 50);

public sealed record DocumentCategoryRequest(string Name, bool IsActive = true, int SortOrder = 0);

public sealed record DocumentCategoryDto(Guid Id, string Name, bool IsActive, int SortOrder, bool InUse);

internal sealed class DocumentRequestValidator : AbstractValidator<DocumentRequest>
{
    public DocumentRequestValidator()
    {
        RuleFor(x => x.Title).Must(t => !string.IsNullOrWhiteSpace(t)).WithMessage("Başlık zorunludur.")
            .MaximumLength(200).WithMessage("Başlık en fazla 200 karakter olabilir.");
        RuleFor(x => x.DocumentDate).NotNull().WithMessage("Belge tarihi zorunludur.");
        RuleFor(x => x.Description).MaximumLength(2000).WithMessage("Açıklama en fazla 2000 karakter olabilir.");
        RuleFor(x => x.Visibility).IsInEnum().WithMessage("Geçersiz görünürlük.");
    }
}

internal sealed class DocumentCategoryRequestValidator : AbstractValidator<DocumentCategoryRequest>
{
    public DocumentCategoryRequestValidator()
    {
        RuleFor(x => x.Name).Must(t => !string.IsNullOrWhiteSpace(t)).WithMessage("Kategori adı zorunludur.")
            .MaximumLength(100).WithMessage("Kategori adı en fazla 100 karakter olabilir.");
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10_000);
    }
}
