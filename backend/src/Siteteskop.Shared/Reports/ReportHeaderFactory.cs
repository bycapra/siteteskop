using Siteteskop.Shared.Errors;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Security;

namespace Siteteskop.Shared.Reports;

/// <summary>Aktif sitenin bilgisiyle belge başlığı kurar.</summary>
public interface IReportHeaderFactory
{
    /// <summary>Başlık + aktif site adı/adresi + oluşturma zamanı (Türkiye saati) ve oluşturan kişi.</summary>
    Task<ReportHeader> CreateAsync(string title, string periodText, CancellationToken ct);

    /// <summary>Aktif sitenin adı (dosya adı için).</summary>
    Task<string> SiteNameAsync(CancellationToken ct);
}

public sealed class ReportHeaderFactory(ITenantContext tenant, ISiteDirectory sites, ICurrentUser user, TimeProvider clock)
    : IReportHeaderFactory
{
    private SiteHeaderInfo? _site;

    public async Task<ReportHeader> CreateAsync(string title, string periodText, CancellationToken ct)
    {
        var site = await SiteAsync(ct);
        var place = string.Join("/", new[] { site.District, site.City }.Where(p => !string.IsNullOrWhiteSpace(p)));
        var address = string.Join(", ", new[] { site.Address, place }.Where(p => !string.IsNullOrWhiteSpace(p)));
        var now = clock.GetUtcNow().ToOffset(TimeSpan.FromHours(3));
        return new ReportHeader(site.Name, address.Length > 0 ? address : null, title, periodText, now, user.FullName);
    }

    public async Task<string> SiteNameAsync(CancellationToken ct) => (await SiteAsync(ct)).Name;

    private async Task<SiteHeaderInfo> SiteAsync(CancellationToken ct)
    {
        if (_site is not null) return _site;
        if (tenant.SiteId is not { } siteId) throw new ForbiddenException("Önce bir site seçmelisiniz.");
        return _site = await sites.GetHeaderAsync(siteId, ct) ?? throw new NotFoundException("Site bulunamadı.");
    }
}
