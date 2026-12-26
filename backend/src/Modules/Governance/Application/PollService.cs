using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Siteteskop.Modules.Governance.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Governance.Application;

/// <summary>
/// Anketler. Oy hakkı güncel sakin kaydından gelir; seçenek sayıları anket bitmeden kimseye dönmez, çünkü oy
/// değiştirilebildiği için ara sonuç kimin ne seçtiğini ele verebilir.
/// </summary>
public sealed class PollService(
    AppDbContext db, ITenantContext tenant, ICurrentUser user, ISiteResidency residency, TimeProvider clock)
{
    private const int LockClass = 0x504F4C; // "POL"

    private bool SeesAll => tenant.IsSuperAdmin || tenant.Role is SiteRole.SiteManager or SiteRole.Accountant;
    private Guid UserId => user.UserId ?? throw new UnauthorizedException();

    // ------------------------------------------------------------------ okuma

    public async Task<PagedResult<PollListItem>> ListAsync(PollListQuery query, CancellationToken ct)
    {
        var page = new PageQuery(query.Page, query.PageSize);
        var now = clock.GetUtcNow();
        var residents = await residency.ListCurrentAsync(ct: ct);
        var q = Visible(Mine(residents));
        q = query.Status switch
        {
            PollStatus.Draft => q.Where(p => p.PublishedAt == null && p.CancelledAt == null),
            PollStatus.Open => WhereOpen(q, now),
            PollStatus.Ended => q.Where(p => p.PublishedAt != null && p.CancelledAt == null && (p.ClosedAt != null || p.EndsAt <= now)),
            PollStatus.Cancelled => q.Where(p => p.CancelledAt != null),
            _ => q,
        };

        var total = await q.CountAsync(ct);
        var polls = await q
            .OrderByDescending(p => p.PublishedAt != null && p.CancelledAt == null && p.ClosedAt == null && p.EndsAt > now)
            .ThenByDescending(p => p.PublishedAt ?? p.CreatedAt).ThenBy(p => p.Id)
            .Skip(page.Skip).Take(page.SafePageSize).ToListAsync(ct);
        var voted = await VotedUnitsAsync([.. polls.Select(p => p.Id)], ct);
        var past = await residency.ListAtAsync([.. polls.Select(p => p.FinishedAt(now)).OfType<DateTimeOffset>()], ct);

        var items = polls.Select(p =>
        {
            var units = voted[p.Id].ToHashSet();
            var status = p.StatusAt(now);
            return new PollListItem(p.Id, p.Question, p.Audience, status, p.EndsAt, p.PublishedAt, units.Count,
                EligibleUnits(p, p.FinishedAt(now) is { } at ? past[at] : residents, units), status == PollStatus.Open && Awaiting(p, Mine(residents), units));
        }).ToList();
        return new PagedResult<PollListItem>(items, total, page.SafePage, page.SafePageSize);
    }

    /// <summary>Kullanıcının en az bir bölümü adına oy bekleyen açık anket sayısı (menü rozeti).</summary>
    public async Task<int> PendingCountAsync(CancellationToken ct)
    {
        var mine = await residency.ListCurrentAsync(UserId, ct);
        if (mine.Count == 0) return 0;
        var polls = await WhereOpen(Visible(mine), clock.GetUtcNow()).ToListAsync(ct);
        var voted = await VotedUnitsAsync([.. polls.Select(p => p.Id)], ct);
        return polls.Count(p => Awaiting(p, mine, voted[p.Id].ToHashSet()));
    }

    public async Task<PollDto> GetAsync(Guid id, CancellationToken ct)
    {
        var residents = await residency.ListCurrentAsync(ct: ct);
        var mine = Mine(residents);
        var poll = await FindVisibleAsync(id, mine, ct);
        var options = await db.Set<PollOption>().AsNoTracking().Where(o => o.PollId == id).OrderBy(o => o.SortOrder).ToListAsync(ct);
        var votes = await db.Set<PollVote>().AsNoTracking().Where(v => v.PollId == id)
            .ToDictionaryAsync(v => v.UnitId, ct);

        var now = clock.GetUtcNow();
        var status = poll.StatusAt(now);
        var ended = status == PollStatus.Ended;
        var finishedAt = poll.FinishedAt(now);
        var eligible = finishedAt is { } at ? (await residency.ListAtAsync([at], ct))[at] : residents;
        return new PollDto(poll.Id, poll.Question, poll.Description, poll.Audience, status, poll.EndsAt, poll.PublishedAt,
            ended ? finishedAt : null,
            votes.Count, EligibleUnits(poll, eligible, votes.Keys),
            [.. options.Select(o =>
            {
                if (!ended) return new PollOptionDto(o.Id, o.Text, null, null);
                var count = votes.Values.Count(v => v.OptionId == o.Id);
                return new PollOptionDto(o.Id, o.Text, count,
                    votes.Count == 0 ? 0 : Math.Round(count * 100m / votes.Count, 1, MidpointRounding.AwayFromZero));
            })],
            // Aynı kişinin bir bölümde iki güncel kaydı olabilir (ör. dairesini satın alan kiracı); bölüm bir kez gösterilir.
            [.. mine.Where(r => HasVote(poll, r)).GroupBy(r => r.UnitId)
                .OrderBy(g => g.First().BlockName).ThenBy(g => g.First().UnitNumber.Length).ThenBy(g => g.First().UnitNumber)
                .Select(g =>
                {
                    var vote = votes.GetValueOrDefault(g.Key);
                    return new MyPollUnitDto(g.Key, g.First().BlockName, g.First().UnitNumber, vote is not null,
                        vote is not null && SeesChoice(vote, g) ? vote.OptionId : null);
                })]);
    }

    // ------------------------------------------------------------------ yönetim

    public async Task<PollDto> CreateAsync(PollRequest request, CancellationToken ct)
    {
        var poll = new Poll();
        Apply(poll, request);
        db.Add(poll);
        AddOptions(poll, request);
        await db.SaveChangesAsync(ct);
        return await GetAsync(poll.Id, ct);
    }

    public Task<PollDto> UpdateAsync(Guid id, PollRequest request, CancellationToken ct) => ChangeAsync(id, async (poll, status, _) =>
    {
        if (status != PollStatus.Draft) throw new ConflictException("Yayınlanan anket düzenlenemez.");
        Apply(poll, request);
        await RemoveOptionsAsync(id, ct);
        AddOptions(poll, request);
    }, ct);

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        await using var tx = await LockAsync(ct);
        var poll = await FindAsync(id, ct);
        if (poll.StatusAt(clock.GetUtcNow()) != PollStatus.Draft)
            throw new ConflictException("Yayınlanan anket silinemez; iptal edebilirsiniz.");
        await RemoveOptionsAsync(id, ct);
        db.Remove(poll);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public Task<PollDto> PublishAsync(Guid id, CancellationToken ct) => ChangeAsync(id, (poll, status, now) =>
    {
        if (status != PollStatus.Draft) throw new ConflictException("Anket zaten yayınlanmış.");
        if (poll.EndsAt <= now) throw new AppValidationException("endsAt", "Bitiş zamanı ileride olmalıdır.");
        poll.PublishedAt = now;
        return Task.CompletedTask;
    }, ct);

    public Task<PollDto> ExtendAsync(Guid id, PollEndRequest request, CancellationToken ct) => ChangeAsync(id, (poll, status, _) =>
    {
        EnsureOpen(status);
        if (request.EndsAt <= poll.EndsAt)
            throw new AppValidationException("endsAt", "Yeni bitiş mevcut bitişten sonra olmalıdır.");
        poll.EndsAt = request.EndsAt.ToUniversalTime();
        return Task.CompletedTask;
    }, ct);

    public Task<PollDto> CloseAsync(Guid id, CancellationToken ct) => ChangeAsync(id, (poll, status, now) =>
    {
        EnsureOpen(status);
        poll.ClosedAt = now;
        return Task.CompletedTask;
    }, ct);

    public Task<PollDto> CancelAsync(Guid id, CancellationToken ct) => ChangeAsync(id, (poll, status, now) =>
    {
        if (status == PollStatus.Draft) throw new ConflictException("Taslak anket iptal edilmez; silebilirsiniz.");
        EnsureOpen(status);
        poll.CancelledAt = now;
        return Task.CompletedTask;
    }, ct);

    // ------------------------------------------------------------------ oy

    /// <summary>Bölüm adına oy verir ya da var olan oyu değiştirir; aynı bölümde son seçim geçerlidir.</summary>
    public async Task<PollDto> VoteAsync(Guid id, Guid unitId, PollVoteRequest request, CancellationToken ct)
    {
        await using (var tx = await LockAsync(ct))
        {
            var mine = await residency.ListCurrentAsync(UserId, ct);
            var poll = await FindVisibleAsync(id, mine, ct);
            if (!mine.Any(r => r.UnitId == unitId && HasVote(poll, r)))
                throw new ForbiddenException("Bu daire adına oy veremezsiniz.");
            EnsureOpen(poll.StatusAt(clock.GetUtcNow()));
            if (!await db.Set<PollOption>().AnyAsync(o => o.Id == request.OptionId && o.PollId == id, ct))
                throw new AppValidationException("optionId", "Geçerli bir seçenek seçin.");

            var vote = await db.Set<PollVote>().FirstOrDefaultAsync(v => v.PollId == id && v.UnitId == unitId, ct);
            if (vote is null)
                db.Add(new PollVote { PollId = id, UnitId = unitId, OptionId = request.OptionId });
            else
                vote.OptionId = request.OptionId;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        return await GetAsync(id, ct);
    }

    // ------------------------------------------------------------------ yardımcılar

    private static bool HasVote(Poll poll, CurrentResidentInfo r) => r.IsOwner || poll.Audience == PollAudience.Residents;

    /// <summary>
    /// Bölümün seçimini oyu veren ve o sırada zaten bölüme bağlı olan görür. Sonradan bağlanan (yeni taşınan ya da
    /// kendini daireye ekleyen yönetici) önceki seçimi göremez.
    /// </summary>
    private bool SeesChoice(PollVote vote, IEnumerable<CurrentResidentInfo> records) =>
        (vote.UpdatedBy ?? vote.CreatedBy) == UserId || records.Any(r => r.RecordedAt <= (vote.UpdatedAt ?? vote.CreatedAt));

    private static bool Awaiting(Poll poll, IEnumerable<CurrentResidentInfo> mine, IReadOnlySet<Guid> voted) =>
        mine.Any(r => HasVote(poll, r) && !voted.Contains(r.UnitId));

    /// <summary>
    /// Oy verdikten sonra taşınanların bölümü de sayılır; katılım hiçbir zaman toplamı aşmaz. Biten ya da iptal edilen
    /// ankette <paramref name="residents"/> bittiği andaki kayıtlardır; sonraki taşınmalar toplamı değiştirmez.
    /// </summary>
    private static int EligibleUnits(Poll poll, IEnumerable<CurrentResidentInfo> residents, IEnumerable<Guid> voted) =>
        residents.Where(r => HasVote(poll, r)).Select(r => r.UnitId).Union(voted).Count();

    private List<CurrentResidentInfo> Mine(IEnumerable<CurrentResidentInfo> residents)
    {
        var id = UserId;
        return [.. residents.Where(r => r.UserId == id)];
    }

    /// <summary>Görünürlüğün tek kaynağı: yönetim hepsini, diğerleri yalnız oy hakkı olan yayınlanmış anketi görür.</summary>
    private IQueryable<Poll> Visible(IReadOnlyCollection<CurrentResidentInfo> mine)
    {
        var q = db.Set<Poll>().AsNoTracking();
        if (SeesAll) return q;
        var resident = mine.Count > 0;
        var owner = mine.Any(r => r.IsOwner);
        return q.Where(p => p.PublishedAt != null
                            && ((p.Audience == PollAudience.Residents && resident) || (p.Audience == PollAudience.Owners && owner)));
    }

    private static IQueryable<Poll> WhereOpen(IQueryable<Poll> q, DateTimeOffset now) =>
        q.Where(p => p.PublishedAt != null && p.CancelledAt == null && p.ClosedAt == null && p.EndsAt > now);

    private async Task<Poll> FindVisibleAsync(Guid id, IReadOnlyCollection<CurrentResidentInfo> mine, CancellationToken ct) =>
        await Visible(mine).FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw NotFound();

    /// <summary>Yönetim uçları içindir (SiteManagement); görünürlük ayrıca süzülmez.</summary>
    private async Task<Poll> FindAsync(Guid id, CancellationToken ct) =>
        await db.Set<Poll>().FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw NotFound();

    private static NotFoundException NotFound() => new("Anket bulunamadı.");

    private static void EnsureOpen(PollStatus status)
    {
        if (status != PollStatus.Open) throw new ConflictException("Anket oylamaya açık değil.");
    }

    private async Task<ILookup<Guid, Guid>> VotedUnitsAsync(IReadOnlyCollection<Guid> pollIds, CancellationToken ct) =>
        (await db.Set<PollVote>().AsNoTracking().Where(v => pollIds.Contains(v.PollId))
            .Select(v => new { v.PollId, v.UnitId }).ToListAsync(ct)).ToLookup(v => v.PollId, v => v.UnitId);

    private async Task<PollDto> ChangeAsync(Guid id, Func<Poll, PollStatus, DateTimeOffset, Task> change, CancellationToken ct)
    {
        await using (var tx = await LockAsync(ct))
        {
            var poll = await FindAsync(id, ct);
            var now = clock.GetUtcNow();
            await change(poll, poll.StatusAt(now), now);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        return await GetAsync(id, ct);
    }

    private static void Apply(Poll poll, PollRequest request)
    {
        poll.Question = request.Question!.Trim();
        poll.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        poll.Audience = request.Audience;
        poll.EndsAt = request.EndsAt.ToUniversalTime();
    }

    private void AddOptions(Poll poll, PollRequest request)
    {
        for (var i = 0; i < request.Options!.Count; i++)
            db.Add(new PollOption { PollId = poll.Id, Text = request.Options[i]!.Trim(), SortOrder = i });
    }

    private async Task RemoveOptionsAsync(Guid pollId, CancellationToken ct) =>
        db.RemoveRange(await db.Set<PollOption>().Where(o => o.PollId == pollId).ToListAsync(ct));

    /// <summary>Oy, yayın ve bitirme aynı kilidi kullanır: biten ankete geç oy girmez, bölümün tek oyu kalır.</summary>
    private async Task<IDbContextTransaction> LockAsync(CancellationToken ct)
    {
        var site = tenant.SiteId ?? throw new ForbiddenException("Önce bir site seçin.");
        var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({LockClass}, {site.GetHashCode()})", ct);
            return tx;
        }
        catch
        {
            await tx.DisposeAsync();
            throw;
        }
    }
}
