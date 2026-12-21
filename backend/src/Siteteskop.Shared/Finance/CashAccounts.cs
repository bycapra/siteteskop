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

    /// <summary>Dönemdeki (iki uç dahil) girişlerin net toplamı (iptaller eksi tutarla düşülür); hesap verilirse yalnız o hesap.</summary>
    Task<decimal> SumCollectedAsync(DateOnly from, DateOnly to, Guid? accountId, CancellationToken ct = default);
}

/// <summary>Diğer modüllerin ihtiyaç duyduğu gider/gelir kaydı bilgisi (ör. arıza talebine bağlanan gider).</summary>
/// <param name="IsExpense">Gider mi (değilse aidat dışı gelir).</param>
/// <param name="IsReversal">İptal (ters) kaydı mı.</param>
/// <param name="IsReversed">İptal edilmiş mi (bir ters kayıt ona bağlı).</param>
public sealed record CashEntryInfo(
    Guid Id,
    bool IsExpense,
    DateOnly Date,
    decimal Amount,
    string Description,
    string CategoryName,
    string AccountName,
    string? Counterparty,
    bool IsReversal,
    bool IsReversed);

/// <summary>Aktif sitenin gider/gelir kayıtları. Treasury modülü uygular; site filtresi uygulanır.</summary>
public interface ICashEntryDirectory
{
    /// <summary>Verilen kayıtlar (bulunamayanlar sözlükte yer almaz).</summary>
    Task<IReadOnlyDictionary<Guid, CashEntryInfo>> ListAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default);
}
