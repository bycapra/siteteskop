using Siteteskop.Shared.Domain;

namespace Siteteskop.Modules.Dues.Domain;

public enum AccrualKind
{
    /// <summary>Dönemsel aidat</summary>
    Dues = 1,
    /// <summary>Ek ödeme (demirbaş, onarım, yakıt farkı vb.)</summary>
    Extra = 2,
    /// <summary>Diğer</summary>
    Other = 99,
}

/// <summary>Tutarın bağımsız bölümlere paylaştırılma ölçütü.</summary>
public enum DistributionMethod
{
    /// <summary>Eşit</summary>
    Equal = 1,
    /// <summary>Brüt m²</summary>
    GrossArea = 2,
    /// <summary>Net m²</summary>
    NetArea = 3,
    /// <summary>Arsa payı</summary>
    LandShare = 4,
}

/// <summary>Girilen tutarın anlamı.</summary>
public enum AmountBasis
{
    /// <summary>Toplam tutar; ölçüte göre paylaştırılır, satırların toplamı kuruşu kuruşuna tutara eşittir.</summary>
    Total = 1,
    /// <summary>Birim tutar: eşit dağıtımda bölüm başına, m² dağıtımında m² başına.</summary>
    PerUnit = 2,
}

/// <summary>
/// Tahakkuk (borçlandırma) kaydı: bir dönem veya tek seferlik ödeme için bağımsız bölümlere yazılan borç.
/// Değiştirilemez; iptal, satırları ters işaretli yeni bir tahakkukla (<see cref="ReversalOfId"/>) yapılır.
/// </summary>
public class Accrual : BaseEntity, ITenantEntity, IImmutableEntity
{
    public Guid SiteId { get; set; }
    public AccrualKind Kind { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>Aidat dönemi (yıl/ay). Tek seferlik ödemelerde boş olabilir.</summary>
    public int? PeriodYear { get; set; }
    public int? PeriodMonth { get; set; }

    public DateOnly AccrualDate { get; set; }
    public DateOnly DueDate { get; set; }

    public DistributionMethod Method { get; set; }
    public AmountBasis Basis { get; set; }
    /// <summary>Kullanıcının girdiği tutar (toplam veya birim tutar, <see cref="Basis"/>'e göre).</summary>
    public decimal InputAmount { get; set; }
    /// <summary>Satırların toplamı (iptal kaydında negatif).</summary>
    public decimal TotalAmount { get; set; }
    public int UnitCount { get; set; }

    /// <summary>Kapsam filtresi: boşsa tüm tipler / tüm bloklar.</summary>
    public List<string> UnitTypes { get; set; } = [];
    public List<Guid> BlockIds { get; set; } = [];

    /// <summary>Bu kayıt bir iptal (ters) kaydıysa iptal ettiği tahakkuk.</summary>
    public Guid? ReversalOfId { get; set; }
    public string? ReversalReason { get; set; }

    public ICollection<AccrualLine> Lines { get; set; } = [];
}

/// <summary>Tahakkukun bir bağımsız bölüme düşen payı. Değiştirilemez.</summary>
public class AccrualLine : BaseEntity, ITenantEntity, IImmutableEntity
{
    public Guid SiteId { get; set; }
    public Guid AccrualId { get; set; }
    public Accrual Accrual { get; set; } = null!;

    public Guid UnitId { get; set; }
    /// <summary>Dağıtım ağırlığı (eşitte 1, m²'de alan, arsa payında pay/payda).</summary>
    public decimal Weight { get; set; }
    public decimal Amount { get; set; }
}
