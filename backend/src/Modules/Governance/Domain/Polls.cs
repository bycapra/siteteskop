using Siteteskop.Shared.Domain;

namespace Siteteskop.Modules.Governance.Domain;

/// <summary>Ankette kimlerin oy hakkı var. Role değil, güncel sakin kaydına bakılır.</summary>
public enum PollAudience
{
    /// <summary>Yalnız malikler</summary>
    Owners = 1,
    /// <summary>Malikler ve kiracılar</summary>
    Residents = 2,
}

/// <summary>Kayıtlı değildir; <see cref="Poll.StatusAt"/> tarihlerden türetir.</summary>
public enum PollStatus
{
    Draft,
    Open,
    Ended,
    Cancelled,
}

/// <summary>Fikir toplamak için anket (bağlayıcı değildir). Her bağımsız bölümün bir oyu vardır.</summary>
public sealed class Poll : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public string Question { get; set; } = string.Empty;
    public string? Description { get; set; }
    public PollAudience Audience { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }

    /// <summary>Yönetici süresi dolmadan bitirdiyse.</summary>
    public DateTimeOffset? ClosedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }

    public PollStatus StatusAt(DateTimeOffset now) =>
        CancelledAt is not null ? PollStatus.Cancelled
        : PublishedAt is null ? PollStatus.Draft
        : ClosedAt is not null || EndsAt <= now ? PollStatus.Ended
        : PollStatus.Open;

    /// <summary>Oylamanın bittiği ya da iptal edildiği an; taslakta ve açık ankette null.</summary>
    public DateTimeOffset? FinishedAt(DateTimeOffset now) => StatusAt(now) switch
    {
        PollStatus.Cancelled => CancelledAt,
        PollStatus.Ended => ClosedAt ?? EndsAt,
        _ => null,
    };
}

public sealed class PollOption : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid PollId { get; set; }
    public string Text { get; set; } = string.Empty;
    public int SortOrder { get; set; }
}

/// <summary>
/// Bölümün oyu; değişince aynı kayıt güncellenir. Bölüm–seçenek eşleşmesi, dairenin kendi sakinleri dışında
/// kimseye (yönetici dahil) gösterilmez.
/// </summary>
public sealed class PollVote : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid PollId { get; set; }
    public Guid OptionId { get; set; }
    public Guid UnitId { get; set; }
}
