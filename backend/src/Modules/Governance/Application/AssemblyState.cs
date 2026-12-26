using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Governance.Domain;
using Siteteskop.Shared.Persistence;

namespace Siteteskop.Modules.Governance.Application;

/// <summary>Bir toplantının bütün kayıtları ve hesabı; ekran yanıtı ve belgeler aynı veriden üretilir.</summary>
public sealed class AssemblyState(
    Assembly assembly, IReadOnlyList<AssemblyAgendaItem> agenda, AssemblyRoster roster,
    IReadOnlyList<AssemblyAttendance> attendance, IReadOnlyList<AssemblyVote> votes, IReadOnlyList<AssemblyEvent> events)
{
    private readonly Dictionary<Guid, AssemblyOwner> _owners = roster.Owners.ToDictionary(o => o.Id);
    private readonly ILookup<Guid, AssemblyUnit> _units = roster.Units.OrderBy(u => u.SortOrder).ToLookup(u => u.OwnerId);
    private readonly ILookup<Guid, AssemblyVote> _votes = votes.ToLookup(v => v.AgendaItemId);

    public Assembly Assembly { get; } = assembly;
    public IReadOnlyList<AssemblyAgendaItem> Agenda { get; } = agenda;
    public AssemblyRoster Roster { get; } = roster;
    public IReadOnlyList<AssemblyEvent> Events { get; } = events;
    public AssemblyMath Math { get; } = new(roster.Units.GroupBy(u => u.OwnerId).Select(g =>
        new MathOwner(g.Key, roster.Owners.First(o => o.Id == g.Key).Name, g.Count(), Share(g))));

    /// <summary>Malikler, ilk bölümlerinin sırasıyla.</summary>
    public IEnumerable<AssemblyOwner> OwnersInOrder => _units.Select(g => _owners[g.Key]);

    public AssemblyOwner Owner(Guid id) => _owners[id];
    public IEnumerable<AssemblyUnit> UnitsOf(Guid ownerId) => _units[ownerId];
    public LandShare? ShareOf(Guid ownerId) => Share(_units[ownerId]);
    public IReadOnlyList<AssemblyVote> VotesOn(Guid itemId) => [.. _votes[itemId]];
    public IReadOnlyList<AssemblyAttendance> AttendanceIn(int round) => [.. attendance.Where(a => a.Round == round)];
    public IEnumerable<AssemblyAttendance> CurrentAttendance => AttendanceIn(Assembly.Round);

    public IReadOnlyList<string> UnitsMissingShare =>
        [.. Roster.Units.Where(u => Share([u]) is null).OrderBy(u => u.SortOrder).Select(u => $"{u.BlockName} / {u.UnitNumber}")];

    public QuorumState Quorum(int round) => round == 2
        ? QuorumState.NotRequired
        : Math.HasFirstQuorum(AttendanceIn(1).Select(a => a.OwnerId)) switch
        {
            true => QuorumState.Met,
            false => QuorumState.NotMet,
            null => QuorumState.Unknown,
        };

    public AssemblyTally Tally(IEnumerable<(Guid OwnerId, VoteChoice Choice)> cast)
    {
        var sums = cast.ToLookup(v => v.Choice, v => Math.VotesOf(v.OwnerId));
        return new AssemblyTally(sums[VoteChoice.Yes].Sum(), sums[VoteChoice.No].Sum(), sums[VoteChoice.Abstain].Sum(), sums[VoteChoice.Excluded].Sum());
    }

    /// <summary>Kanundaki çoğunluğa göre önerilen sonuç; karar gerektirmeyen maddede ya da arsa payı eksikse boş.</summary>
    public AssemblyResult? Suggest(DecisionType type, IReadOnlyCollection<(Guid OwnerId, VoteChoice Choice)> cast) =>
        Math.Suggest(type, cast.Select(v => v.OwnerId), cast.Where(v => v.Choice == VoteChoice.Yes).Select(v => v.OwnerId)) switch
        {
            true => AssemblyResult.Accepted,
            false => AssemblyResult.Rejected,
            null => null,
        };

    public static async Task<AssemblyState> LoadAsync(AppDbContext db, Assembly assembly, CancellationToken ct)
    {
        var id = assembly.Id;
        return new AssemblyState(assembly,
            await db.Set<AssemblyAgendaItem>().Where(x => x.AssemblyId == id).OrderBy(x => x.SortOrder).ToListAsync(ct),
            await LoadRosterAsync(db, id, ct),
            await db.Set<AssemblyAttendance>().Where(x => x.AssemblyId == id).ToListAsync(ct),
            await db.Set<AssemblyVote>().Where(x => x.AssemblyId == id).ToListAsync(ct),
            await db.Set<AssemblyEvent>().Where(x => x.AssemblyId == id).OrderBy(x => x.CreatedAt).ToListAsync(ct));
    }

    public static async Task<AssemblyRoster> LoadRosterAsync(AppDbContext db, Guid assemblyId, CancellationToken ct) => new(
        await db.Set<AssemblyOwner>().Where(x => x.AssemblyId == assemblyId).ToListAsync(ct),
        await db.Set<AssemblyUnit>().Where(x => x.AssemblyId == assemblyId).OrderBy(x => x.SortOrder).ToListAsync(ct));

    private static LandShare? Share(IEnumerable<AssemblyUnit> units)
    {
        var sum = LandShare.Zero;
        foreach (var u in units)
        {
            if (u is not { LandShareNumerator: { } n, LandShareDenominator: { } d }) return null;
            sum += new LandShare(n, d);
        }
        return sum;
    }
}
