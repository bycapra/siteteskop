using Siteteskop.Modules.Governance.Application;
using Siteteskop.Modules.Governance.Domain;

namespace Siteteskop.IntegrationTests;

/// <summary>Genel kurul hesabı (veritabanı gerekmez).</summary>
public sealed class AssemblyMathTests
{
    private static MathOwner Owner(int units = 1, int? n = 1, int d = 10, string? name = null) =>
        new(Guid.NewGuid(), name ?? $"Malik {Guid.NewGuid():N}", units, n is { } x ? new LandShare(x, d) : null);

    private static MathOwner[] Owners(int count, int? n = 1, int d = 10) => [.. Enumerable.Range(0, count).Select(_ => Owner(1, n, d))];
    private static Guid[] Ids(IEnumerable<MathOwner> owners) => [.. owners.Select(o => o.Id)];

    [Theory]
    [InlineData(3, 1, 1)]
    [InlineData(3, 2, 1)]
    [InlineData(2, 2, 1)]
    [InlineData(30, 15, 10)]
    [InlineData(31, 10, 10)]
    [InlineData(31, 11, 10)]
    [InlineData(30, 9, 9)]
    public void Votes_are_capped_at_one_third(int totalUnits, int owned, int votes)
    {
        var big = Owner(owned);
        var math = new AssemblyMath([big, .. Owners(totalUnits - owned)]);
        Assert.Equal(totalUnits, math.TotalVotes);
        Assert.Equal(votes, math.VotesOf(big.Id));
    }

    [Fact]
    public void Exact_half_is_not_quorum()
    {
        // Sayıca tam yarı, arsa payınca fazla
        var byCount = new[] { Owner(1, 4), Owner(1, 3), Owner(1, 2), Owner(1, 1) };
        Assert.False(new AssemblyMath(byCount).HasFirstQuorum(Ids(byCount[..2])));
        // Sayıca fazla, arsa payınca tam yarı
        var byShare = new[] { Owner(1, 5), Owner(1, 2), Owner(1, 3) };
        Assert.False(new AssemblyMath(byShare).HasFirstQuorum(Ids(byShare[1..])));
        // İkisi de fazla
        Assert.True(new AssemblyMath(byShare).HasFirstQuorum(Ids(byShare[..2])));
    }

    [Fact]
    public void Owner_with_many_units_counts_once()
    {
        var big = Owner(6, 6);
        var others = Owners(4);
        var math = new AssemblyMath([big, .. others]);
        Assert.Equal(5, math.TotalOwners);
        Assert.False(math.HasFirstQuorum([big.Id, others[0].Id]));
        Assert.True(math.HasFirstQuorum([big.Id, others[0].Id, others[1].Id]));
        Assert.Equal(new Presence(2, 4, new LandShare(7, 10)), math.Present([big.Id, others[0].Id]));
    }

    [Fact]
    public void Different_denominators_add_exactly()
    {
        var owners = new[] { Owner(1, 1, 3), Owner(1, 1, 6), Owner(1, 1, 2) };
        var math = new AssemblyMath(owners);
        Assert.True(math.TotalShare!.Value.IsWhole);
        Assert.False(math.HasFirstQuorum(Ids(owners[..2])));
        Assert.Equal("3/6", math.Present(Ids(owners[..2])).Share.ToString());
        Assert.Equal("12/1000", (new LandShare(5, 1000) + new LandShare(7, 1000)).ToString());
        Assert.Equal(33.33m, new LandShare(1, 3).Percent);
    }

    [Fact]
    public void Shares_not_summing_to_one_use_their_own_total()
    {
        var owners = Owners(4, 1, 10);
        var math = new AssemblyMath(owners);
        Assert.False(math.TotalShare!.Value.IsWhole);
        Assert.False(math.HasFirstQuorum(Ids(owners[..2])));
        Assert.True(math.HasFirstQuorum(Ids(owners[..3])));
    }

    [Fact]
    public void Missing_share_makes_quorum_unknown()
    {
        MathOwner[] owners = [.. Owners(3), Owner(1, null)];
        var math = new AssemblyMath(owners);
        Assert.Null(math.TotalShare);
        Assert.Null(math.HasFirstQuorum(Ids(owners[..3])));
        // Kişi sayısı yetmiyorsa arsa payına bakmaya gerek yok.
        Assert.False(math.HasFirstQuorum(Ids(owners[..2])));
        Assert.Null(math.Suggest(DecisionType.Majority, Ids(owners), Ids(owners[..3])));
        Assert.False(math.Suggest(DecisionType.Majority, Ids(owners), Ids(owners[..2])));
        Assert.True(math.Suggest(DecisionType.Ordinary, Ids(owners), Ids(owners[..3])));
    }

    [Fact]
    public void Ordinary_needs_more_than_half_of_attending_votes()
    {
        var big = Owner(3, 3);
        var others = Owners(7);
        var math = new AssemblyMath([big, .. others]);
        Guid[] attending = [big.Id, .. Ids(others[..3])];
        Assert.False(math.Suggest(DecisionType.Ordinary, attending, [big.Id])); // 3 / 6
        Assert.True(math.Suggest(DecisionType.Ordinary, attending, [big.Id, others[0].Id])); // 4 / 6
        Assert.False(math.Suggest(DecisionType.Ordinary, [], []));
        Assert.Null(math.Suggest(DecisionType.Info, attending, attending));
    }

    [Fact]
    public void Majority_counts_all_owners()
    {
        var owners = Owners(10);
        var math = new AssemblyMath(owners);
        // Katılan 5 kişinin hepsi kabul etse de bütün maliklerin yarısı aşılmaz.
        Assert.False(math.Suggest(DecisionType.Majority, Ids(owners[..5]), Ids(owners[..5])));
        Assert.True(math.Suggest(DecisionType.Majority, Ids(owners[..6]), Ids(owners[..6])));
        // Sayıca çoğunluk var, arsa payınca tam yarı
        var uneven = new[] { Owner(1, 5), Owner(1, 2), Owner(1, 3) };
        Assert.False(new AssemblyMath(uneven).Suggest(DecisionType.Majority, Ids(uneven), Ids(uneven[1..])));
    }

    [Fact]
    public void Four_fifths_and_unanimity()
    {
        var owners = Owners(10);
        var math = new AssemblyMath(owners);
        Assert.False(math.Suggest(DecisionType.FourFifths, Ids(owners), Ids(owners[..7])));
        Assert.True(math.Suggest(DecisionType.FourFifths, Ids(owners), Ids(owners[..8])));
        Assert.False(math.Suggest(DecisionType.Unanimous, Ids(owners[..9]), Ids(owners[..9])));
        Assert.True(math.Suggest(DecisionType.Unanimous, Ids(owners), Ids(owners)));
    }

    [Fact]
    public void Proxy_limit_at_40_and_41_units()
    {
        static ProxyGrant[] To(string proxy, IEnumerable<MathOwner> owners) => [.. owners.Select(o => new ProxyGrant(o.Id, null, proxy))];

        // 40 bölüm: en çok iki malik, oy sayısı önemsiz
        MathOwner[] small = [Owner(5), Owner(5), .. Owners(30)];
        Assert.Null(new AssemblyMath(small).ProxyViolation(To("Ayşe", small[..2])));
        Assert.Contains("Ayşe", new AssemblyMath(small).ProxyViolation(To("Ayşe", small[..3])));

        // 41 bölüm: toplamın %5'i = 2 oy
        MathOwner[] large = [Owner(3), .. Owners(38)];
        Assert.Null(new AssemblyMath(large).ProxyViolation(To("Ayşe", large[1..3])));
        Assert.NotNull(new AssemblyMath(large).ProxyViolation(To("Ayşe", large[1..4])));
        Assert.NotNull(new AssemblyMath(large).ProxyViolation(To("Ayşe", large[..1])));

        // 60 bölüm: 3 oy
        var sixty = Owners(60);
        Assert.Null(new AssemblyMath(sixty).ProxyViolation(To("Ayşe", sixty[..3])));
        Assert.NotNull(new AssemblyMath(sixty).ProxyViolation(To("Ayşe", sixty[..4])));
    }

    [Fact]
    public void Proxy_names_match_ignoring_case_and_spaces()
    {
        MathOwner[] owners = [Owner(name: "Işık Çelik"), .. Owners(9)];
        var math = new AssemblyMath(owners);
        Assert.NotNull(math.ProxyViolation([new(owners[1].Id, null, "İpek  Işık"), new(owners[2].Id, null, " ipek ışık "), new(owners[3].Id, null, "İPEK IŞIK")]));
        // Adı yazılan vekil listedeki tek malikse aynı kişidir.
        Assert.NotNull(math.ProxyViolation([new(owners[1].Id, owners[0].Id, null), new(owners[2].Id, null, "IŞIK ÇELİK"), new(owners[3].Id, owners[0].Id, null)]));
        Assert.Null(math.ProxyViolation([new(owners[1].Id, null, "A"), new(owners[2].Id, null, "A"), new(owners[3].Id, null, "B")]));
    }
}
