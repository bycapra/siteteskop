namespace Siteteskop.Shared.Finance;

/// <summary>Diğer modüllerin ihtiyaç duyduğu kasa/banka hesabı bilgisi.</summary>
public sealed record CashAccountInfo(Guid Id, string Name, bool IsActive);

/// <summary>
/// Aktif sitenin kasa/banka hesapları. Treasury modülü uygular; site filtresi uygulanır.
/// </summary>
public interface ICashAccountDirectory
{
    /// <summary>
    /// Para girişi yapılacak hesabı doğrular: <paramref name="accountId"/> boşsa sitenin varsayılan hesabı (yoksa "Kasa"
    /// oluşturulur). Hesap yoksa veya pasifse <see cref="Errors.AppValidationException"/> (alan <c>accountId</c>).
    /// </summary>
    Task<CashAccountInfo> ResolveForEntryAsync(Guid? accountId, CancellationToken ct = default);

    /// <summary>Hesap adları (silinmiş hesaplar dahil değildir).</summary>
    Task<IReadOnlyDictionary<Guid, CashAccountInfo>> ListAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default);
}

/// <summary>
/// Kasa/banka hesaplarına başka modüllerden gelen para hareketleri (ör. tahsilatlar). Hareketi olan modül uygular.
/// </summary>
public interface ICashMovementSource
{
    /// <summary>Hesap başına net tutar (giriş artı, iptal eksi).</summary>
    Task<IReadOnlyDictionary<Guid, decimal>> SumByAccountAsync(CancellationToken ct = default);

    Task<bool> AnyForAccountAsync(Guid accountId, CancellationToken ct = default);
}
