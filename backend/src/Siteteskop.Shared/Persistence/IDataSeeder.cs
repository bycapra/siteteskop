namespace Siteteskop.Shared.Persistence;

/// <summary>Uygulama açılışında (migration sonrası) çalışan başlangıç verisi yükleyici.</summary>
public interface IDataSeeder
{
    /// <summary>Küçük olan önce çalışır.</summary>
    int Order => 0;

    Task SeedAsync(CancellationToken ct);
}
