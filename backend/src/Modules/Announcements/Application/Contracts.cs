using FluentValidation;
using Siteteskop.Modules.Announcements.Domain;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Announcements.Application;

/// <summary>Duyurunun o anki yayın durumu (türetilir).</summary>
public enum AnnouncementStatus
{
    /// <summary>Yayında</summary>
    Published = 1,
    /// <summary>Zamanlanmış (yayın tarihi ileride)</summary>
    Scheduled = 2,
    /// <summary>Süresi dolmuş</summary>
    Expired = 3,
}

public sealed record AnnouncementRequest(
    string Title,
    string Body,
    AnnouncementImportance Importance = AnnouncementImportance.Normal,
    bool IsPinned = false,
    DateTimeOffset? PublishAt = null,
    DateTimeOffset? ExpiresAt = null,
    IReadOnlyList<Guid>? BlockIds = null);

public sealed record BlockRef(Guid Id, string Name);

public sealed record AttachmentDto(Guid Id, string FileName, string ContentType, long Size);

/// <summary>
/// Liste satırı. <see cref="ReadCount"/>/<see cref="AudienceCount"/> yalnızca yönetim kadrosuna doldurulur
/// (sakinler için null); hedef kitle, duyurunun gittiği sakinlerdir (kat maliki ve kiracı üyeler).
/// </summary>
public sealed record AnnouncementListItem(
    Guid Id,
    string Title,
    string Excerpt,
    AnnouncementImportance Importance,
    bool IsPinned,
    DateTimeOffset PublishAt,
    DateTimeOffset? ExpiresAt,
    AnnouncementStatus Status,
    IReadOnlyList<BlockRef> Blocks,
    int AttachmentCount,
    bool IsRead,
    int? ReadCount,
    int? AudienceCount,
    string? AuthorName,
    DateTimeOffset CreatedAt);

public sealed record AnnouncementDetail(
    Guid Id,
    string Title,
    string Body,
    AnnouncementImportance Importance,
    bool IsPinned,
    DateTimeOffset PublishAt,
    DateTimeOffset? ExpiresAt,
    AnnouncementStatus Status,
    IReadOnlyList<BlockRef> Blocks,
    IReadOnlyList<AttachmentDto> Attachments,
    bool IsRead,
    int? ReadCount,
    int? AudienceCount,
    string? AuthorName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);

/// <summary>Hedef kitledeki bir sakinin okuma durumu.</summary>
public sealed record AnnouncementReader(
    Guid UserId,
    string FullName,
    string Email,
    SiteRole Role,
    IReadOnlyList<string> Units,
    DateTimeOffset? ReadAt);

public sealed record UnreadCount(int Count);

public sealed record AnnouncementListQuery(
    string? Search = null,
    AnnouncementStatus? Status = null,
    AnnouncementImportance? Importance = null,
    bool UnreadOnly = false,
    int Page = 1,
    int PageSize = 25);

internal sealed class AnnouncementRequestValidator : AbstractValidator<AnnouncementRequest>
{
    public AnnouncementRequestValidator()
    {
        RuleFor(x => x.Title).Must(t => !string.IsNullOrWhiteSpace(t)).WithMessage("Başlık zorunludur.")
            .MaximumLength(200).WithMessage("Başlık en fazla 200 karakter olabilir.");
        RuleFor(x => x.Body).Must(t => !string.IsNullOrWhiteSpace(t)).WithMessage("Duyuru metni zorunludur.")
            .MaximumLength(10000).WithMessage("Duyuru metni en fazla 10.000 karakter olabilir.");
        RuleFor(x => x.Importance).IsInEnum().WithMessage("Geçersiz önem seviyesi.");
        RuleFor(x => x.ExpiresAt)
            .Must((r, e) => e is null || e > (r.PublishAt ?? DateTimeOffset.UtcNow))
            .WithMessage("Bitiş tarihi yayın tarihinden sonra olmalıdır.");
        RuleFor(x => x.BlockIds).Must(b => b is null || b.Count <= 100).WithMessage("En fazla 100 blok seçilebilir.");
    }
}
