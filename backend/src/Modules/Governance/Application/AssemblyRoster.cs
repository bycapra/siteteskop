using Siteteskop.Modules.Governance.Domain;
using Siteteskop.Shared.SiteStructure;

namespace Siteteskop.Modules.Governance.Application;

public sealed record RegisteredOwner(Guid UnitId, Guid UserId, string Name);

/// <summary>Elle girilmiş malik; yenilemede ve sonraki toplantıda korunur.</summary>
/// <param name="GroupId">Aynı malike bağlanan bölümlerin ortak anahtarı (eski listedeki malikin kimliği).</param>
/// <param name="UserIds">Bölüm, kaydı olan bir malike bağlandıysa o malikin kullanıcıları.</param>
public sealed record ManualOwner(Guid UnitId, Guid GroupId, string Name, IReadOnlyList<Guid> UserIds);

/// <summary>Toplantının malik listesi. Kurucu saftır; veritabanı bilmez.</summary>
public sealed record AssemblyRoster(IReadOnlyList<AssemblyOwner> Owners, IReadOnlyList<AssemblyUnit> Units)
{
    /// <summary>
    /// Aynı malik kümesine ait bölümler tek malikte toplanır; ortaklar tek satırdır. Kaydı olmayan bölüm elle girilen
    /// malikini alır, o da yoksa bilinmeyen ayrı bir malik sayılır.
    /// </summary>
    public static AssemblyRoster Build(
        Guid assemblyId, IReadOnlyList<UnitInfo> units, IEnumerable<RegisteredOwner> registered, IEnumerable<ManualOwner> manual)
    {
        var registeredByUnit = registered.ToLookup(r => r.UnitId);
        var manualByUnit = manual.ToDictionary(m => m.UnitId);
        var bySet = new Dictionary<string, AssemblyOwner>();
        foreach (var unit in units)
        {
            var people = registeredByUnit[unit.Id].DistinctBy(r => r.UserId).OrderBy(r => r.Name).ThenBy(r => r.UserId).ToList();
            if (people.Count > 0)
                bySet.TryAdd(SetKey(people.Select(p => p.UserId)),
                    New(string.Join(", ", people.Select(p => p.Name)), [.. people.Select(p => p.UserId)]));
        }

        var byGroup = new Dictionary<Guid, AssemblyOwner>();
        var rows = units.Select((unit, i) =>
        {
            var isManual = false;
            AssemblyOwner owner;
            if (registeredByUnit.Contains(unit.Id))
                owner = bySet[SetKey(registeredByUnit[unit.Id].Select(r => r.UserId))];
            else if (manualByUnit.TryGetValue(unit.Id, out var m))
            {
                isManual = true;
                if (m.UserIds.Count == 0 || !bySet.TryGetValue(SetKey(m.UserIds), out owner!))
                {
                    if (!byGroup.TryGetValue(m.GroupId, out owner!)) byGroup[m.GroupId] = owner = New(m.Name, []);
                }
            }
            else owner = New(null, []);

            return (Owner: owner, Unit: new AssemblyUnit
            {
                AssemblyId = assemblyId, OwnerId = owner.Id, UnitId = unit.Id, SortOrder = i, BlockName = unit.BlockName, UnitNumber = unit.Number,
                LandShareNumerator = unit.LandShareNumerator, LandShareDenominator = unit.LandShareDenominator, IsManual = isManual,
            });
        }).ToList();
        return new AssemblyRoster([.. rows.Select(r => r.Owner).Distinct()], [.. rows.Select(r => r.Unit)]);

        AssemblyOwner New(string? name, List<Guid> userIds) => new() { AssemblyId = assemblyId, Name = name, UserIds = userIds };
    }

    public IEnumerable<ManualOwner> ManualEntries()
    {
        var owners = Owners.ToDictionary(o => o.Id);
        return Units.Where(u => u.IsManual && owners[u.OwnerId].Name is not null)
            .Select(u => new ManualOwner(u.UnitId, u.OwnerId, owners[u.OwnerId].Name!, owners[u.OwnerId].UserIds));
    }

    /// <summary>İki liste aynı bölümleri aynı maliklere aynı bilgilerle mi bağlıyor (kimlikler ve sıra dışında).</summary>
    public bool SameAs(AssemblyRoster other) => Signature().SetEquals(other.Signature());

    private HashSet<string> Signature()
    {
        var owners = Owners.ToDictionary(o => o.Id);
        return [.. Units.GroupBy(u => u.OwnerId).Select(g => string.Join('|',
            [owners[g.Key].Name ?? "", SetKey(owners[g.Key].UserIds),
             .. g.OrderBy(u => u.UnitId).Select(u => $"{u.UnitId}/{u.BlockName}/{u.UnitNumber}/{u.LandShareNumerator}/{u.LandShareDenominator}")]))];
    }

    private static string SetKey(IEnumerable<Guid> userIds) => string.Join(',', userIds.Distinct().Order());
}
