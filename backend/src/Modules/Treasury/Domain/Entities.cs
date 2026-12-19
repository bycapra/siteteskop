using Siteteskop.Shared.Domain;

namespace Siteteskop.Modules.Treasury.Domain;

public enum CashAccountType
{
    /// <summary>Kasa (nakit)</summary>
    Cash = 1,
    /// <summary>Banka hesabı</summary>
    Bank = 2,
}

/// <summary>Kasa veya banka hesabı. Hareketi olan hesap silinemez, pasife alınır.</summary>
public class CashAccount : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public string Name { get; set; } = string.Empty;
    public CashAccountType Type { get; set; }
    public string? BankName { get; set; }
    public string? Iban { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Hesap seçilmeden alınan tahsilatların gireceği hesap; sitede tek.</summary>
    public bool IsDefault { get; set; }
}

public enum CashEntryKind
{
    /// <summary>Gider (hesaptan çıkış)</summary>
    Expense = 1,
    /// <summary>Aidat dışı gelir (hesaba giriş)</summary>
    Income = 2,
}

/// <summary>Gelir/gider kategorisi. Kullanılmışsa silinemez, pasife alınır.</summary>
public class CashCategory : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public CashEntryKind Kind { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

/// <summary>
/// Gider veya aidat dışı gelir: bir hesaptan çıkış / hesaba giriş. Değiştirilemez; iptal ters kayıtla
/// (<see cref="ReversalOfId"/>, eksi tutar, aynı tarih) yapılır.
/// </summary>
public class CashEntry : BaseEntity, ITenantEntity, IImmutableEntity
{
    public Guid SiteId { get; set; }
    public CashEntryKind Kind { get; set; }
    public DateOnly Date { get; set; }
    public Guid AccountId { get; set; }
    public Guid CategoryId { get; set; }
    /// <summary>Tutar (iptal kaydında eksi). Yön <see cref="Kind"/>'dan gelir.</summary>
    public decimal Amount { get; set; }
    public string Description { get; set; } = string.Empty;
    /// <summary>Giderde tedarikçi / ödenen, gelirde ödeyen.</summary>
    public string? Counterparty { get; set; }
    /// <summary>Fatura / makbuz / dekont no.</summary>
    public string? DocumentNo { get; set; }

    public Guid? ReversalOfId { get; set; }
    public string? ReversalReason { get; set; }
}
