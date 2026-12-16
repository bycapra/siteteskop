using Siteteskop.Shared.Domain;

namespace Siteteskop.Modules.Sites.Domain;

public enum ManagementType
{
    /// <summary>Apartman</summary>
    Apartment = 1,
    /// <summary>Site (çok bloklu yerleşke)</summary>
    Complex = 2,
    /// <summary>İş merkezi / plaza</summary>
    BusinessCenter = 3,
    /// <summary>Karma (konut + ticari)</summary>
    Mixed = 4,
}

public enum UnitType
{
    Apartment = 1, // Daire
    Shop = 2,      // Dükkan
    Office = 3,    // Ofis
    Storage = 4,   // Depo
    Parking = 5,   // Otopark
    Other = 99,
}

/// <summary>Kullanıcının bağımsız bölümle ilişkisi.</summary>
public enum ResidencyType
{
    /// <summary>Kat maliki</summary>
    Owner = 1,
    /// <summary>Kiracı</summary>
    Tenant = 2,
}

/// <summary>Yönetilen site/apartman. Çoklu site yapısında tenant'ın kendisidir.</summary>
public class Site : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public ManagementType ManagementType { get; set; } = ManagementType.Complex;

    public string? Address { get; set; }
    public string? City { get; set; }
    public string? District { get; set; }

    public string? TaxOffice { get; set; }
    public string? TaxNumber { get; set; }
    public string? Iban { get; set; }

    public string? Phone { get; set; }
    public string? Email { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<Block> Blocks { get; set; } = [];
}

public class Block : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int? FloorCount { get; set; }
    public string? Description { get; set; }

    public ICollection<Unit> Units { get; set; } = [];
}

/// <summary>Bağımsız bölüm: daire, dükkan, ofis vb.</summary>
public class Unit : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid BlockId { get; set; }
    public Block Block { get; set; } = null!;

    /// <summary>Kapı/daire numarası (ör. "12", "101", "D-3").</summary>
    public string Number { get; set; } = string.Empty;
    public int Floor { get; set; }
    public UnitType Type { get; set; } = UnitType.Apartment;

    public decimal? GrossArea { get; set; }
    public decimal? NetArea { get; set; }

    /// <summary>Arsa payı (pay/payda), ör. 24/1200.</summary>
    public int? LandShareNumerator { get; set; }
    public int? LandShareDenominator { get; set; }

    /// <summary>Oda sayısı, ör. "3+1".</summary>
    public string? RoomCount { get; set; }
    public string? Notes { get; set; }
}

/// <summary>
/// Bir kullanıcının bağımsız bölümde malik veya kiracı olarak oturması.
/// <see cref="MoveOutDate"/> boşsa kayıt günceldir (halen oturuyor).
/// </summary>
public class UnitResident : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid UnitId { get; set; }
    public Unit Unit { get; set; } = null!;

    public Guid UserId { get; set; }
    public ResidencyType Type { get; set; } = ResidencyType.Owner;

    public DateOnly? MoveInDate { get; set; }
    public DateOnly? MoveOutDate { get; set; }
}
