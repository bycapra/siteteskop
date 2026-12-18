using Siteteskop.Modules.Dues.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.SiteStructure;

namespace Siteteskop.Modules.Dues.Application;

/// <summary>Tutarın bağımsız bölümlere paylaştırılması (saf hesap, veritabanı yok).</summary>
internal static class Distribution
{
    public sealed record Share(UnitInfo Unit, decimal Weight, decimal Amount);

    public static IReadOnlyList<Share> Calculate(
        IReadOnlyList<UnitInfo> units, DistributionMethod method, AmountBasis basis, decimal amount)
    {
        if (units.Count == 0)
            throw new AppValidationException("unitTypes", "Seçilen kapsamda bağımsız bölüm yok.");

        var weights = units.Select(u => (Unit: u, Weight: WeightOf(u, method))).ToList();
        var missing = weights.Where(w => w.Weight is null or <= 0).Select(w => $"{w.Unit.BlockName} / {w.Unit.Number}").ToList();
        if (missing.Count > 0)
        {
            var sample = string.Join(", ", missing.Take(10)) + (missing.Count > 10 ? $" ve {missing.Count - 10} bölüm daha" : "");
            throw new AppValidationException("method", $"{MissingLabel(method)} eksik olan bölümler var: {sample}.");
        }

        var list = weights.Select(w => (w.Unit, Weight: w.Weight!.Value)).ToList();
        return basis == AmountBasis.PerUnit
            ? list.Select(w => new Share(w.Unit, w.Weight, decimal.Round(amount * w.Weight, 2, MidpointRounding.AwayFromZero))).ToList()
            : SplitTotal(list, amount);
    }

    /// <summary>
    /// En büyük kalan yöntemi: herkese kuruş olarak aşağı yuvarlanmış payı verir, kalan kuruşları kesir kısmı
    /// en büyük olanlara (eşitlikte sıradaki ilk bölüme) birer birer dağıtır. Toplam her zaman tutara eşittir.
    /// </summary>
    private static List<Share> SplitTotal(List<(UnitInfo Unit, decimal Weight)> list, decimal total)
    {
        var totalKurus = (long)(total * 100);
        var sumWeight = list.Sum(w => w.Weight);
        var raw = list.Select((w, i) => (w, i, Exact: totalKurus * (w.Weight / sumWeight))).ToList();
        var floors = raw.Select(r => (long)decimal.Floor(r.Exact)).ToArray();
        var remaining = totalKurus - floors.Sum();

        foreach (var r in raw.OrderByDescending(r => r.Exact - decimal.Floor(r.Exact)).ThenBy(r => r.i).Take((int)remaining))
            floors[r.i]++;

        return raw.Select(r => new Share(r.w.Unit, r.w.Weight, floors[r.i] / 100m)).ToList();
    }

    private static decimal? WeightOf(UnitInfo u, DistributionMethod method) => method switch
    {
        DistributionMethod.Equal => 1m,
        DistributionMethod.GrossArea => u.GrossArea,
        DistributionMethod.NetArea => u.NetArea,
        DistributionMethod.LandShare => u is { LandShareNumerator: > 0, LandShareDenominator: > 0 }
            ? decimal.Round((decimal)u.LandShareNumerator.Value / u.LandShareDenominator.Value, 8)
            : null,
        _ => null,
    };

    private static string MissingLabel(DistributionMethod method) => method switch
    {
        DistributionMethod.GrossArea => "Brüt m² bilgisi",
        DistributionMethod.NetArea => "Net m² bilgisi",
        DistributionMethod.LandShare => "Arsa payı bilgisi",
        _ => "Dağıtım bilgisi",
    };
}
