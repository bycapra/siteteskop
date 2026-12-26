using Siteteskop.Shared.Domain;

namespace Siteteskop.Modules.Governance.Domain;

public enum AssemblyKind
{
    /// <summary>Olağan</summary>
    Ordinary = 1,
    /// <summary>Olağanüstü</summary>
    Extraordinary = 2,
}

public enum AssemblyStatus
{
    /// <summary>Taslak</summary>
    Draft,
    /// <summary>Çağrı yapıldı</summary>
    Called,
    /// <summary>Toplantı açık (düzeltmeye açılan toplantı da bu durumdadır)</summary>
    Open,
    /// <summary>Tamamlandı</summary>
    Completed,
    /// <summary>İptal</summary>
    Cancelled,
}

/// <summary>Bir gündem maddesinin kabulü için gereken çoğunluk (Kat Mülkiyeti Kanunu).</summary>
public enum DecisionType
{
    /// <summary>Karar gerektirmeyen madde (açılış, bilgilendirme)</summary>
    Info = 1,
    /// <summary>Olağan: katılan oyların yarısından fazlası (md. 30)</summary>
    Ordinary = 2,
    /// <summary>Bütün maliklerin sayıca ve arsa payınca yarısından fazlası (md. 34, 41, 42)</summary>
    Majority = 3,
    /// <summary>Bütün maliklerin sayıca en az beşte dördü (md. 28)</summary>
    FourFifths = 4,
    /// <summary>Bütün malikler (md. 24, 45)</summary>
    Unanimous = 5,
}

public enum AttendanceKind
{
    /// <summary>Kendisi</summary>
    InPerson = 1,
    /// <summary>Vekille</summary>
    ByProxy = 2,
}

public enum VoteChoice
{
    /// <summary>Kabul</summary>
    Yes = 1,
    /// <summary>Ret</summary>
    No = 2,
    /// <summary>Çekimser</summary>
    Abstain = 3,
    /// <summary>Oya katılamaz: karar doğrudan kendisini ilgilendiriyor (md. 31)</summary>
    Excluded = 4,
}

public enum AssemblyResult
{
    /// <summary>Kabul edildi</summary>
    Accepted = 1,
    /// <summary>Reddedildi</summary>
    Rejected = 2,
}

public enum AssemblyEventKind
{
    Called = 1,
    Started = 2,
    Adjourned = 3,
    Completed = 4,
    Reopened = 5,
    Cancelled = 6,
}

/// <summary>Kat malikleri kurulu toplantısı. Oylar salonda verilir; uygulama hesabı ve evrakı yürütür.</summary>
public sealed class Assembly : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public AssemblyKind Kind { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public DateTimeOffset FirstAt { get; set; }

    /// <summary>İlk toplantıda yeter sayı bulunmazsa yapılacak ikinci toplantı.</summary>
    public DateTimeOffset SecondAt { get; set; }

    /// <summary>Boşsa ikinci toplantı da <see cref="Location"/> adresindedir.</summary>
    public string? SecondLocation { get; set; }
    public AssemblyStatus Status { get; set; }

    /// <summary>1: ilk toplantı, 2: ikinci toplantı.</summary>
    public int Round { get; set; } = 1;

    /// <summary>Divan başkanı</summary>
    public string? ChairName { get; set; }

    /// <summary>Kâtip</summary>
    public string? ClerkName { get; set; }
    public DateTimeOffset? CalledAt { get; set; }

    /// <summary>İlk tamamlanma; düzeltmeye açılınca silinmez.</summary>
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
}

public sealed class AssemblyAgendaItem : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid AssemblyId { get; set; }
    public int SortOrder { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DecisionType DecisionType { get; set; }

    /// <summary>Tutanağa yazılan karar metni.</summary>
    public string? DecisionText { get; set; }
    public AssemblyResult? Result { get; set; }

    /// <summary>Uygulamanın önerdiğinden farklı sonuç seçildiyse nedeni.</summary>
    public string? ResultNote { get; set; }

    /// <summary>Oylar kaydedildiyse zamanı. Katılım sonradan değişirse boşalır; oylar kalır ama yeniden kaydedilmelidir.</summary>
    public DateTimeOffset? SavedAt { get; set; }
}

/// <summary>Toplantının malik listesindeki kişi ya da ortak malikler. Toplantı başlayınca değişmez.</summary>
public sealed class AssemblyOwner : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid AssemblyId { get; set; }

    /// <summary>Boşsa malik bilinmiyor.</summary>
    public string? Name { get; set; }

    /// <summary>Sakin kaydından gelen malikler (ortaklarda birden çok). Elle yazılan ya da bilinmeyen malikte boştur.</summary>
    public List<Guid> UserIds { get; set; } = [];
}

/// <summary>Bölümün toplantı listesindeki kopyası.</summary>
public sealed class AssemblyUnit : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid AssemblyId { get; set; }
    public Guid OwnerId { get; set; }
    public Guid UnitId { get; set; }
    public int SortOrder { get; set; }
    public string BlockName { get; set; } = string.Empty;
    public string UnitNumber { get; set; } = string.Empty;
    public int? LandShareNumerator { get; set; }
    public int? LandShareDenominator { get; set; }

    /// <summary>Maliki sakin kaydından değil, elle girildi.</summary>
    public bool IsManual { get; set; }
}

public sealed class AssemblyAttendance : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid AssemblyId { get; set; }
    public int Round { get; set; }
    public Guid OwnerId { get; set; }
    public AttendanceKind Kind { get; set; }

    /// <summary>Vekil listedeki bir malikse.</summary>
    public Guid? ProxyOwnerId { get; set; }

    /// <summary>Vekil listede değilse adı.</summary>
    public string? ProxyName { get; set; }
}

public sealed class AssemblyVote : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid AssemblyId { get; set; }
    public Guid AgendaItemId { get; set; }
    public Guid OwnerId { get; set; }
    public VoteChoice Choice { get; set; }

    /// <summary>Karşı oy nedeni (md. 32)</summary>
    public string? Reason { get; set; }
}

/// <summary>Toplantının geçmişi; düzeltmeye açma ve iptal gerekçesi burada durur.</summary>
public sealed class AssemblyEvent : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid AssemblyId { get; set; }
    public AssemblyEventKind Kind { get; set; }
    public string? Note { get; set; }
    public string? ByName { get; set; }
}
