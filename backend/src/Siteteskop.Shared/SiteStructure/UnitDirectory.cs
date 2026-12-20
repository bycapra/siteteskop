namespace Siteteskop.Shared.SiteStructure;

/// <summary>Diğer modüllerin ihtiyaç duyduğu bağımsız bölüm bilgisi (tip adı Sites modülündeki enum'un adıdır).</summary>
public sealed record UnitInfo(
    Guid Id,
    Guid BlockId,
    string BlockName,
    string Number,
    int Floor,
    string Type,
    decimal? GrossArea,
    decimal? NetArea,
    int? LandShareNumerator,
    int? LandShareDenominator);

/// <summary>Aktif sitenin bağımsız bölümleri. Sites modülü tarafından uygulanır; site filtresi uygulanır.</summary>
public interface IUnitDirectory
{
    /// <summary>
    /// Bölümleri blok, kat ve numaraya göre sıralı döner. <paramref name="ids"/> verilirse yalnızca onlar
    /// (silinmiş bölümler dahil değildir).
    /// </summary>
    Task<IReadOnlyList<UnitInfo>> ListAsync(IReadOnlyCollection<Guid>? ids = null, CancellationToken ct = default);

    /// <summary>Geçerli bölüm tiplerinin adları (ör. Apartment, Shop).</summary>
    IReadOnlyList<string> UnitTypes { get; }

    /// <summary>Aktif sitenin blokları (ada göre sıralı; silinmişler hariç).</summary>
    Task<IReadOnlyList<BlockInfo>> ListBlocksAsync(CancellationToken ct = default);
}

/// <summary>Diğer modüllerin ihtiyaç duyduğu blok bilgisi.</summary>
public sealed record BlockInfo(Guid Id, string Name);

/// <summary>
/// Bağımsız bölüm silinmeden önce çağrılır; bölüme bağlı kayıt tutan modüller (ör. tahakkuk) uygular
/// ve silmeye izin vermiyorsa <see cref="Errors.ConflictException"/> fırlatır.
/// </summary>
public interface IUnitDeletionGuard
{
    Task EnsureCanDeleteAsync(IReadOnlyCollection<Guid> unitIds, CancellationToken ct = default);
}
