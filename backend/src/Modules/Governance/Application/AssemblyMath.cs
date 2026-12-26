using System.Globalization;
using Siteteskop.Modules.Governance.Domain;

namespace Siteteskop.Modules.Governance.Application;

/// <param name="Share">Bölümlerinden birinin arsa payı eksikse boş.</param>
public sealed record MathOwner(Guid Id, string? Name, int Units, LandShare? Share);

/// <param name="Share">Eksik arsa payı varsa boş.</param>
public sealed record Presence(int Owners, int Votes, LandShare? Share);

/// <param name="OwnerId">Vekâlet veren malik.</param>
public sealed record ProxyGrant(Guid OwnerId, Guid? ProxyOwnerId, string? ProxyName);

/// <summary>Genel kurul hesabı (Kat Mülkiyeti Kanunu md. 28–34, 42, 45). Veritabanı bilmez.</summary>
public sealed class AssemblyMath
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    private readonly Dictionary<Guid, MathOwner> _owners;

    public AssemblyMath(IEnumerable<MathOwner> owners)
    {
        _owners = owners.ToDictionary(o => o.Id);
        TotalVotes = _owners.Values.Sum(o => o.Units);
        TotalShare = Sum(_owners.Values);
    }

    /// <summary>Her bağımsız bölümün bir oyu vardır.</summary>
    public int TotalVotes { get; }

    public int TotalOwners => _owners.Count;

    /// <summary>Bir bölümün bile arsa payı eksikse boş.</summary>
    public LandShare? TotalShare { get; }

    /// <summary>Bölüm sayısı kadar, en çok bütün oyların üçte biri (md. 31; kesir atılır, en az 1).</summary>
    public int VotesOf(Guid ownerId) => Math.Min(_owners[ownerId].Units, Math.Max(1, TotalVotes / 3));

    public Presence Present(IEnumerable<Guid> ownerIds)
    {
        var present = ownerIds.Distinct().Select(id => _owners[id]).ToList();
        return new Presence(present.Count, present.Sum(o => VotesOf(o.Id)), Sum(present));
    }

    /// <summary>
    /// İlk toplantının yeter sayısı: maliklerin sayıca ve arsa payınca yarısından fazlası (md. 30). Kişi sayısı yetip
    /// arsa payı eksikse boş döner (hesaplanamıyor).
    /// </summary>
    public bool? HasFirstQuorum(IEnumerable<Guid> attending) => IsMajorityOfAll(attending);

    /// <summary>Önerilen sonuç: kabul, ret ya da boş (karar gerektirmiyor veya arsa payı eksik).</summary>
    public bool? Suggest(DecisionType type, IEnumerable<Guid> attending, IEnumerable<Guid> yes) => type switch
    {
        DecisionType.Ordinary => Present(yes).Votes * 2 > Present(attending).Votes,
        DecisionType.Majority => IsMajorityOfAll(yes),
        DecisionType.FourFifths => Present(yes).Owners * 5 >= TotalOwners * 4,
        DecisionType.Unanimous => Present(yes).Owners == TotalOwners,
        _ => null,
    };

    /// <summary>
    /// Vekil sınırı (md. 31): bir vekil başkaları adına oyların en çok %5'ini kullanır; 40 ve daha az bölümlü sitede en
    /// çok iki malike vekil olur. Aşılmışsa açıklaması, yoksa boş.
    /// </summary>
    public string? ProxyViolation(IReadOnlyCollection<ProxyGrant> grants)
    {
        var byName = _owners.Values.Where(o => !string.IsNullOrWhiteSpace(o.Name)).ToLookup(o => Normalize(o.Name!));
        foreach (var proxy in grants.GroupBy(g => Key(g, byName)))
        {
            var name = proxy.First() is { ProxyOwnerId: { } id } ? _owners[id].Name : proxy.First().ProxyName!.Trim();
            if (TotalVotes <= 40)
            {
                if (proxy.Count() > 2) return $"{name} en fazla iki malike vekil olabilir.";
            }
            else
            {
                var limit = TotalVotes * 5 / 100;
                var votes = proxy.Sum(g => VotesOf(g.OwnerId));
                if (votes > limit)
                    return $"{name} başkaları adına en fazla {limit} oy kullanabilir (toplam oyun %5'i); şu an {votes} oy.";
            }
        }
        return null;
    }

    private static string Key(ProxyGrant grant, ILookup<string, MathOwner> byName)
    {
        if (grant.ProxyOwnerId is { } id) return id.ToString();
        var name = Normalize(grant.ProxyName!);
        // Adı yazılan vekil listedeki tek bir malikle aynı ada sahipse o maliktir.
        var same = byName[name].Take(2).ToList();
        return same.Count == 1 ? same[0].Id.ToString() : name;
    }

    private static string Normalize(string name) =>
        string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpper(Tr);

    private bool? IsMajorityOfAll(IEnumerable<Guid> ownerIds)
    {
        var present = Present(ownerIds);
        if (present.Owners * 2 <= TotalOwners) return false;
        return TotalShare is { } total ? present.Share!.Value.IsMoreThanHalfOf(total) : null;
    }

    private static LandShare? Sum(IEnumerable<MathOwner> owners)
    {
        var sum = LandShare.Zero;
        foreach (var o in owners)
        {
            if (o.Share is not { } share) return null;
            sum += share;
        }
        return sum;
    }
}
