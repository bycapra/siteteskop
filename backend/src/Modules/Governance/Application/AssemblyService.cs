using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Siteteskop.Modules.Governance.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.SiteStructure;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Governance.Application;

/// <summary>
/// Genel kurul: çağrıdan tutanağa. Oylar salonda verilir ve yönetici girer; hesap <see cref="AssemblyMath"/>,
/// malik listesi <see cref="AssemblyRoster"/> içindedir. Uygulama sonucu önerir, yönetici onaylar.
/// </summary>
public sealed class AssemblyService(
    AppDbContext db, ITenantContext tenant, ICurrentUser user, ISiteResidency residency, ISiteMembershipResolver members,
    IUnitDirectory units, TimeProvider clock)
{
    private const int LockClass = 0x41534D; // "ASM"

    private bool SeesAll => tenant.IsSuperAdmin || tenant.Role is SiteRole.SiteManager or SiteRole.Accountant;
    private Guid SiteId => tenant.SiteId ?? throw new ForbiddenException("Önce bir site seçin.");

    // ------------------------------------------------------------------ okuma

    public async Task<PagedResult<AssemblyListItem>> ListAsync(AssemblyListQuery query, CancellationToken ct)
    {
        var page = new PageQuery(query.Page, query.PageSize);
        var q = await VisibleAsync(ct);
        if (query.Status is { } status) q = q.Where(a => a.Status == status);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(a => a.FirstAt).ThenBy(a => a.Id).Skip(page.Skip).Take(page.SafePageSize)
            .Select(a => new AssemblyListItem(a.Id, a.Kind, a.Title, a.Status, a.Round, a.Round == 2 ? a.SecondAt : a.FirstAt,
                a.Round == 2 ? a.SecondLocation ?? a.Location : a.Location,
                db.Set<AssemblyAgendaItem>().Count(i => i.AssemblyId == a.Id)))
            .ToListAsync(ct);
        return new PagedResult<AssemblyListItem>(items, total, page.SafePage, page.SafePageSize);
    }

    public async Task<AssemblyDto> GetAsync(Guid id, CancellationToken ct)
    {
        var assembly = await (await VisibleAsync(ct)).FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw NotFound();
        if (SeesAll)
        {
            var state = await AssemblyState.LoadAsync(db, assembly, ct);
            var started = assembly.Status is not (AssemblyStatus.Draft or AssemblyStatus.Called);
            var outdated = !started && !state.Roster.SameAs(await BuildRosterAsync(id, state.Roster.ManualEntries(), ct));
            return Map(state, outdated);
        }

        // Yönetim dışındakiler: çağrı ve gündem; toplantı tamamlanınca yalnız karar, sonuç ve oy toplamları.
        if (assembly.Status == AssemblyStatus.Completed)
            return Map(await AssemblyState.LoadAsync(db, assembly, ct), null);
        var agenda = await db.Set<AssemblyAgendaItem>().AsNoTracking().Where(i => i.AssemblyId == id).OrderBy(i => i.SortOrder).ToListAsync(ct);
        return Map(assembly, [.. agenda.Select(i => new AssemblyAgendaDto(i.Id, i.Title, i.Description, i.DecisionType, null, null, null, false, null, null, null))], null);
    }

    /// <summary>Belgeler için bütün kayıtlar; uçlar SiteFinance ister. Çağrısı yapılmamış toplantının belgesi olmaz.</summary>
    public async Task<AssemblyState> GetStateAsync(Guid id, CancellationToken ct)
    {
        var assembly = await FindAsync(id, ct);
        if (assembly.CalledAt is null) throw new ConflictException("Belgeler çağrı yapıldıktan sonra indirilebilir.");
        return await AssemblyState.LoadAsync(db, assembly, ct);
    }

    // ------------------------------------------------------------------ hazırlık

    public async Task<AssemblyDto> CreateAsync(AssemblyRequest request, CancellationToken ct)
    {
        var assembly = new Assembly();
        await using (var tx = await LockAsync(ct))
        {
            // Kaydı olmayan bölümler için son toplantıda yazılan adlar önerilir.
            var last = await db.Set<Assembly>().AsNoTracking().OrderByDescending(a => a.CreatedAt).Select(a => (Guid?)a.Id).FirstOrDefaultAsync(ct);
            var manual = last is { } lastId ? (await AssemblyState.LoadRosterAsync(db, lastId, ct)).ManualEntries().ToList() : [];
            Apply(assembly, request);
            db.Add(assembly);
            AddAgenda(assembly.Id, request);
            AddRoster(await BuildRosterAsync(assembly.Id, manual, ct));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        return await GetAsync(assembly.Id, ct);
    }

    public Task<AssemblyDto> UpdateAsync(Guid id, AssemblyRequest request, CancellationToken ct) => ChangeAsync(id, async assembly =>
    {
        EnsureNotStarted(assembly);
        if (assembly.Status == AssemblyStatus.Called) EnsureAgenda(request.Agenda?.Count ?? 0);
        Apply(assembly, request);
        db.RemoveRange(await db.Set<AssemblyAgendaItem>().Where(i => i.AssemblyId == id).ToListAsync(ct));
        AddAgenda(id, request);
    }, ct);

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        await using var tx = await LockAsync(ct);
        var assembly = await FindAsync(id, ct);
        if (assembly.Status != AssemblyStatus.Draft) throw new ConflictException("Yalnız taslak toplantı silinebilir.");
        db.RemoveRange(await db.Set<AssemblyAgendaItem>().Where(i => i.AssemblyId == id).ToListAsync(ct));
        await RemoveRosterAsync(id, ct);
        db.Remove(assembly);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    /// <summary>Listeyi güncel kayıtlardan yeniden kurar; elle girilen malikler korunur.</summary>
    public Task<AssemblyDto> RefreshOwnersAsync(Guid id, CancellationToken ct) => ChangeAsync(id, async assembly =>
    {
        EnsureNotStarted(assembly);
        var manual = (await AssemblyState.LoadRosterAsync(db, id, ct)).ManualEntries().ToList();
        var roster = await BuildRosterAsync(id, manual, ct);
        await RemoveRosterAsync(id, ct);
        // Tekil indeks (toplantı, bölüm): eski satırlar silinmiş olmadan yenileri yazılamaz.
        await db.SaveChangesAsync(ct);
        AddRoster(roster);
    }, ct);

    public Task<AssemblyDto> SetOwnersAsync(Guid id, AssemblyOwnersRequest request, CancellationToken ct) => ChangeAsync(id, async assembly =>
    {
        if (assembly.Status is AssemblyStatus.Completed or AssemblyStatus.Cancelled) throw new ConflictException("Bu toplantının malik listesi değiştirilemez.");
        var roster = await AssemblyState.LoadRosterAsync(db, id, ct);
        var owners = roster.Owners.ToDictionary(o => o.Id);
        var rows = roster.Units.ToDictionary(u => u.UnitId);
        foreach (var change in request.Units!)
        {
            if (!rows.TryGetValue(change.UnitId, out var row)) throw new AppValidationException("units", "Bölüm bu toplantının listesinde yok.");
            var current = owners[row.OwnerId];
            var name = string.IsNullOrWhiteSpace(change.Name) ? null : change.Name.Trim();

            if (assembly.Status == AssemblyStatus.Open)
            {
                // Liste donmuştur; yalnız maliki bilinmeyen bölümün adı tamamlanabilir.
                if (current.Name is not null || name is null || change.OwnerId is not null)
                    throw new ConflictException("Toplantı başladıktan sonra yalnız maliki bilinmeyen bölüme ad yazılabilir.");
                current.Name = name;
                row.IsManual = true;
                continue;
            }

            if (!row.IsManual && current.UserIds.Count > 0)
                throw new AppValidationException("units", "Bu bölümün maliki sakin kayıtlarından gelir. Sakin kaydını düzeltip listeyi yenileyin.");
            if (change.OwnerId is { } ownerId)
            {
                if (!owners.TryGetValue(ownerId, out var target) || target.Name is null)
                    throw new AppValidationException("units", "Bölümü listedeki adı bilinen bir malike bağlayın.");
                row.OwnerId = target.Id;
                row.IsManual = true;
                continue;
            }

            // Bölüm tek başınaysa malikin adı değişir, başka bölümlerle birlikteyse oradan ayrılır.
            if (current.UserIds.Count > 0 || rows.Values.Count(r => r.OwnerId == current.Id) > 1)
            {
                current = new AssemblyOwner { AssemblyId = id };
                owners.Add(current.Id, current);
                db.Add(current);
                row.OwnerId = current.Id;
            }
            current.Name = name;
            row.IsManual = name is not null;
        }

        var used = rows.Values.Select(r => r.OwnerId).ToHashSet();
        db.RemoveRange(roster.Owners.Where(o => !used.Contains(o.Id)));
    }, ct);

    // ------------------------------------------------------------------ akış

    public Task<AssemblyDto> CallAsync(Guid id, CancellationToken ct) => ChangeAsync(id, async assembly =>
    {
        if (assembly.Status != AssemblyStatus.Draft) throw new ConflictException("Yalnız taslak toplantı için çağrı yapılabilir.");
        EnsureAgenda(await db.Set<AssemblyAgendaItem>().CountAsync(i => i.AssemblyId == id, ct));
        assembly.Status = AssemblyStatus.Called;
        assembly.CalledAt = clock.GetUtcNow();
        AddEvent(id, AssemblyEventKind.Called);
    }, ct);

    public Task<AssemblyDto> StartAsync(Guid id, CancellationToken ct) => ChangeAsync(id, assembly =>
    {
        if (assembly.Status != AssemblyStatus.Called) throw new ConflictException("Toplantı ancak çağrı yapıldıktan sonra başlatılabilir.");
        assembly.Status = AssemblyStatus.Open;
        AddEvent(id, AssemblyEventKind.Started);
        return Task.CompletedTask;
    }, ct);

    /// <summary>İlk toplantıda yeter sayı yoksa ikinci toplantıya geçer. İlk katılım saklanır, ikincisi boş başlar.</summary>
    public Task<AssemblyDto> AdjournAsync(Guid id, CancellationToken ct) => ChangeAsync(id, async assembly =>
    {
        EnsureOpen(assembly);
        var state = await AssemblyState.LoadAsync(db, assembly, ct);
        if (!CanAdjourn(state)) throw new ConflictException(assembly.Round == 2
            ? "Bu zaten ikinci toplantı."
            : assembly.CompletedAt is not null ? "Tamamlanmış toplantı ikinci toplantıya bırakılamaz." : "Yeter sayı var; toplantı ikinciye bırakılamaz.");
        assembly.Round = 2;
        foreach (var item in state.Agenda.Where(i => i.DecisionType != DecisionType.Info))
        {
            db.RemoveRange(state.VotesOn(item.Id));
            item.Result = null;
            item.ResultNote = null;
            item.SavedAt = null;
        }
        AddEvent(id, AssemblyEventKind.Adjourned);
    }, ct);

    public Task<AssemblyDto> CompleteAsync(Guid id, CancellationToken ct) => ChangeAsync(id, async assembly =>
    {
        EnsureOpen(assembly);
        if (await db.Set<AssemblyAgendaItem>().AnyAsync(i => i.AssemblyId == id && i.DecisionType != DecisionType.Info && i.SavedAt == null, ct))
            throw new ConflictException("Önce bütün karar maddelerinin oylarını kaydedin.");
        assembly.Status = AssemblyStatus.Completed;
        assembly.CompletedAt ??= clock.GetUtcNow();
        AddEvent(id, AssemblyEventKind.Completed);
    }, ct);

    public Task<AssemblyDto> ReopenAsync(Guid id, AssemblyReasonRequest request, CancellationToken ct) => ChangeAsync(id, assembly =>
    {
        if (assembly.Status != AssemblyStatus.Completed) throw new ConflictException("Yalnız tamamlanmış toplantı düzeltmeye açılabilir.");
        assembly.Status = AssemblyStatus.Open;
        AddEvent(id, AssemblyEventKind.Reopened, request.Reason);
        return Task.CompletedTask;
    }, ct);

    public Task<AssemblyDto> CancelAsync(Guid id, AssemblyReasonRequest request, CancellationToken ct) => ChangeAsync(id, assembly =>
    {
        if (assembly.Status is AssemblyStatus.Completed or AssemblyStatus.Cancelled || assembly.CompletedAt is not null)
            throw new ConflictException("Tamamlanmış ya da iptal edilmiş toplantı iptal edilemez.");
        assembly.Status = AssemblyStatus.Cancelled;
        assembly.CancelledAt = clock.GetUtcNow();
        AddEvent(id, AssemblyEventKind.Cancelled, request.Reason);
        return Task.CompletedTask;
    }, ct);

    // ------------------------------------------------------------------ toplantı günü

    public Task<AssemblyDto> SetBoardAsync(Guid id, AssemblyBoardRequest request, CancellationToken ct) => ChangeAsync(id, assembly =>
    {
        EnsureOpen(assembly);
        assembly.ChairName = Clean(request.ChairName);
        assembly.ClerkName = Clean(request.ClerkName);
        return Task.CompletedTask;
    }, ct);

    public Task<AssemblyDto> SetAttendanceAsync(Guid id, AssemblyAttendanceRequest request, CancellationToken ct) => ChangeAsync(id, async assembly =>
    {
        EnsureOpen(assembly);
        var state = await AssemblyState.LoadAsync(db, assembly, ct);
        var before = state.CurrentAttendance.ToDictionary(a => a.OwnerId);
        var after = before.ToDictionary(p => p.Key, p => new AttendanceChange(p.Key, p.Value.Kind, p.Value.ProxyOwnerId, p.Value.ProxyName));
        foreach (var change in request.Changes!)
        {
            if (change.Kind is null) after.Remove(change.OwnerId);
            else
            {
                var byProxy = change.Kind == AttendanceKind.ByProxy;
                after[change.OwnerId] = change with { ProxyOwnerId = byProxy ? change.ProxyOwnerId : null, ProxyName = byProxy ? Clean(change.ProxyName) : null };
            }
        }
        ValidateAttendance(state, after);

        var changed = false;
        foreach (var gone in before.Values.Where(a => !after.ContainsKey(a.OwnerId)))
        {
            db.Remove(gone);
            changed = true;
        }
        foreach (var a in after.Values)
        {
            if (!before.TryGetValue(a.OwnerId, out var row))
            {
                db.Add(row = new AssemblyAttendance { AssemblyId = id, Round = assembly.Round, OwnerId = a.OwnerId });
                changed = true;
            }
            row.Kind = a.Kind!.Value;
            row.ProxyOwnerId = a.ProxyOwnerId;
            row.ProxyName = a.ProxyName;
        }
        // Katılan küme değiştiyse kayıtlı sonuçlar geçersizdir. Kendisi mi vekille mi katıldığı hesabı etkilemez.
        if (changed)
            foreach (var item in state.Agenda.Where(i => i.DecisionType != DecisionType.Info)) item.SavedAt = null;
    }, ct);

    /// <summary>Kaydetmeden, işaretlenen oylarla toplamları ve önerilen sonucu verir.</summary>
    public async Task<AssemblyVotePreview> PreviewVotesAsync(Guid id, Guid itemId, AssemblyVotesRequest request, CancellationToken ct)
    {
        var assembly = await FindAsync(id, ct);
        EnsureOpen(assembly);
        var state = await AssemblyState.LoadAsync(db, assembly, ct);
        var cast = CastVotes(state, request);
        return new AssemblyVotePreview(state.Tally(cast), state.Suggest(FindItem(state, itemId).DecisionType, cast));
    }

    public Task<AssemblyDto> SaveVotesAsync(Guid id, Guid itemId, AssemblyVotesRequest request, CancellationToken ct) => ChangeAsync(id, async assembly =>
    {
        EnsureOpen(assembly);
        var state = await AssemblyState.LoadAsync(db, assembly, ct);
        var item = FindItem(state, itemId);
        item.DecisionText = Clean(request.DecisionText);
        item.SavedAt = clock.GetUtcNow();
        if (item.DecisionType == DecisionType.Info) return;

        var cast = CastVotes(state, request);
        if (request.Result is not { } result) throw new AppValidationException("result", "Sonucu seçin.");
        var note = Clean(request.ResultNote);
        if (state.Suggest(item.DecisionType, cast) is { } suggested && suggested != result && note is null)
            throw new AppValidationException("resultNote", "Önerilenden farklı sonuç için neden yazın.");
        item.Result = result;
        item.ResultNote = note;

        var existing = state.VotesOn(itemId).ToDictionary(v => v.OwnerId);
        db.RemoveRange(existing.Values.Where(v => cast.All(c => c.OwnerId != v.OwnerId)));
        foreach (var vote in request.Votes!)
        {
            if (!existing.TryGetValue(vote.OwnerId, out var row))
                db.Add(row = new AssemblyVote { AssemblyId = id, AgendaItemId = itemId, OwnerId = vote.OwnerId });
            row.Choice = vote.Choice;
            row.Reason = vote.Choice == VoteChoice.No ? Clean(vote.Reason) : null;
        }
    }, ct);

    // ------------------------------------------------------------------ yardımcılar

    private static void ValidateAttendance(AssemblyState state, Dictionary<Guid, AttendanceChange> attendance)
    {
        static AppValidationException Invalid(string message) => new("changes", message);

        var known = state.Roster.Owners.ToDictionary(o => o.Id);
        foreach (var a in attendance.Values)
        {
            if (!known.TryGetValue(a.OwnerId, out var owner)) throw Invalid("Malik bu toplantının listesinde yok.");
            if (owner.Name is null) throw Invalid("Önce bölümün malikinin adını yazın.");
            if (a.Kind != AttendanceKind.ByProxy) continue;
            if ((a.ProxyOwnerId is null) == (a.ProxyName is null)) throw Invalid($"{owner.Name} için vekili seçin ya da adını yazın.");
            if (a.ProxyOwnerId is not { } proxyId) continue;
            if (proxyId == a.OwnerId) throw Invalid("Malik kendisine vekil olamaz.");
            if (!attendance.TryGetValue(proxyId, out var proxy) || proxy.Kind != AttendanceKind.InPerson)
                throw Invalid($"{owner.Name} adına oy kullanan vekil toplantıda kendisi bulunmalıdır.");
        }
        var grants = attendance.Values.Where(a => a.Kind == AttendanceKind.ByProxy).Select(a => new ProxyGrant(a.OwnerId, a.ProxyOwnerId, a.ProxyName)).ToList();
        if (state.Math.ProxyViolation(grants) is { } violation) throw Invalid(violation);
    }

    private static List<(Guid OwnerId, VoteChoice Choice)> CastVotes(AssemblyState state, AssemblyVotesRequest request)
    {
        var attending = state.CurrentAttendance.Select(a => a.OwnerId).ToHashSet();
        if (attending.Count == 0) throw new ConflictException("Önce toplantıya katılan malikleri işaretleyin.");
        var cast = (request.Votes ?? []).Select(v => (v.OwnerId, v.Choice)).ToList();
        if (!attending.SetEquals(cast.Select(v => v.OwnerId)))
            throw new ConflictException("Katılım bu arada değişti. Oyları güncel katılımla yeniden gözden geçirin.");
        return cast;
    }

    private static bool CanAdjourn(AssemblyState state) =>
        state.Assembly is { Status: AssemblyStatus.Open, Round: 1, CompletedAt: null } && state.Quorum(1) != QuorumState.Met;

    private static AssemblyAgendaItem FindItem(AssemblyState state, Guid itemId) =>
        state.Agenda.FirstOrDefault(i => i.Id == itemId) ?? throw new NotFoundException("Gündem maddesi bulunamadı.");

    private static void EnsureNotStarted(Assembly assembly)
    {
        if (assembly.Status is not (AssemblyStatus.Draft or AssemblyStatus.Called))
            throw new ConflictException("Başlamış ya da kapanmış toplantı değiştirilemez.");
    }

    private static void EnsureOpen(Assembly assembly)
    {
        if (assembly.Status != AssemblyStatus.Open) throw new ConflictException("Toplantı açık değil.");
    }

    private static void EnsureAgenda(int count)
    {
        if (count == 0) throw new AppValidationException("agenda", "Çağrı için en az bir gündem maddesi gerekir.");
    }

    private static NotFoundException NotFound() => new("Toplantı bulunamadı.");
    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>
    /// Görünürlüğün tek kaynağı: yönetim ve muhasebe hepsini, güncel malikler çağrısı yapılanları, diğer üyeler yalnız
    /// tamamlananları görür.
    /// </summary>
    private async Task<IQueryable<Assembly>> VisibleAsync(CancellationToken ct)
    {
        var q = db.Set<Assembly>().AsNoTracking();
        if (SeesAll) return q;
        var userId = user.UserId ?? throw new UnauthorizedException();
        var isOwner = (await residency.ListCurrentAsync(userId, ct)).Any(r => r.IsOwner);
        return q.Where(a => a.Status == AssemblyStatus.Completed || (isOwner && a.CalledAt != null));
    }

    /// <summary>Yönetim uçları içindir; görünürlük ayrıca süzülmez.</summary>
    private async Task<Assembly> FindAsync(Guid id, CancellationToken ct) =>
        await db.Set<Assembly>().FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw NotFound();

    private async Task<AssemblyRoster> BuildRosterAsync(Guid assemblyId, IEnumerable<ManualOwner> manual, CancellationToken ct)
    {
        var all = await units.ListAsync(ct: ct);
        var names = (await members.ListMembersAsync(SiteId, ct)).ToDictionary(m => m.UserId, m => m.FullName);
        var registered = (await residency.ListCurrentAsync(ct: ct)).Where(r => r.IsOwner && names.ContainsKey(r.UserId))
            .Select(r => new RegisteredOwner(r.UnitId, r.UserId, names[r.UserId]));
        return AssemblyRoster.Build(assemblyId, all, registered, manual);
    }

    private void AddRoster(AssemblyRoster roster)
    {
        db.AddRange(roster.Owners);
        db.AddRange(roster.Units);
    }

    private async Task RemoveRosterAsync(Guid id, CancellationToken ct)
    {
        var roster = await AssemblyState.LoadRosterAsync(db, id, ct);
        db.RemoveRange(roster.Units);
        db.RemoveRange(roster.Owners);
    }

    private void AddAgenda(Guid id, AssemblyRequest request)
    {
        foreach (var (item, i) in (request.Agenda ?? []).Select((item, i) => (item, i)))
            db.Add(new AssemblyAgendaItem
            {
                AssemblyId = id, SortOrder = i, Title = item.Title!.Trim(), Description = Clean(item.Description), DecisionType = item.DecisionType,
            });
    }

    private void AddEvent(Guid id, AssemblyEventKind kind, string? note = null) =>
        db.Add(new AssemblyEvent { AssemblyId = id, Kind = kind, Note = Clean(note), ByName = user.FullName });

    private static void Apply(Assembly assembly, AssemblyRequest request)
    {
        assembly.Kind = request.Kind;
        assembly.Title = request.Title!.Trim();
        assembly.Location = request.Location!.Trim();
        assembly.FirstAt = request.FirstAt.ToUniversalTime();
        assembly.SecondAt = request.SecondAt.ToUniversalTime();
        assembly.SecondLocation = Clean(request.SecondLocation);
    }

    /// <param name="rosterOutdated">Boşsa yönetim bilgisi yanıta girmez.</param>
    private static AssemblyDto Map(AssemblyState s, bool? rosterOutdated)
    {
        var full = rosterOutdated is not null;
        var agenda = s.Agenda.Select(i =>
        {
            var votes = s.VotesOn(i.Id);
            var cast = votes.Select(v => (v.OwnerId, v.Choice)).ToList();
            var saved = i.SavedAt is not null;
            return new AssemblyAgendaDto(i.Id, i.Title, i.Description, i.DecisionType, i.DecisionText, i.Result, cast.Count > 0 ? s.Tally(cast) : null, saved,
                full ? i.ResultNote : null, full && saved ? s.Suggest(i.DecisionType, cast) : null,
                full ? [.. votes.Select(v => new AssemblyVoteDto(v.OwnerId, v.Choice, v.Reason))] : null);
        }).ToList();
        if (!full) return Map(s.Assembly, agenda, null);

        var a = s.Assembly;
        var started = a.Status is AssemblyStatus.Open or AssemblyStatus.Completed || s.AttendanceIn(1).Count > 0;
        return Map(a, agenda, new AssemblyManagementDto(a.ChairName, a.ClerkName, s.Math.TotalOwners, s.Math.TotalVotes,
            s.Math.TotalShare?.ToString(), s.Math.TotalShare?.IsWhole, s.UnitsMissingShare, rosterOutdated!.Value, CanAdjourn(s),
            [.. s.OwnersInOrder.Select(o =>
            {
                var owned = s.UnitsOf(o.Id).ToList();
                return new AssemblyOwnerDto(o.Id, o.Name, o.UserIds.Count > 0, s.Math.VotesOf(o.Id), s.ShareOf(o.Id)?.ToString(),
                    [.. owned.Select(u => new AssemblyUnitDto(u.UnitId, u.BlockName, u.UnitNumber,
                        u.LandShareNumerator is { } n ? $"{n}/{u.LandShareDenominator}" : null, u.IsManual))]);
            })],
            [.. Enumerable.Range(1, started ? a.Round : 0).Select(round =>
            {
                var attendance = s.AttendanceIn(round);
                var present = s.Math.Present(attendance.Select(x => x.OwnerId));
                return new AssemblyRoundDto(round, present.Owners, present.Votes, present.Share?.ToString(), present.Share?.Percent, s.Quorum(round),
                    [.. attendance.Select(x => new AssemblyAttendanceDto(x.OwnerId, x.Kind, x.ProxyOwnerId, x.ProxyName))]);
            })],
            [.. s.Events.Select(e => new AssemblyEventDto(e.Kind, e.Note, e.ByName, e.CreatedAt))]));
    }

    private static AssemblyDto Map(Assembly a, IReadOnlyList<AssemblyAgendaDto> agenda, AssemblyManagementDto? management) =>
        new(a.Id, a.Kind, a.Title, a.Location, a.FirstAt, a.SecondAt, a.SecondLocation, a.Status, a.Round, a.CalledAt, a.CompletedAt, a.CancelledAt,
            agenda, management);

    private async Task<AssemblyDto> ChangeAsync(Guid id, Func<Assembly, Task> change, CancellationToken ct)
    {
        await using (var tx = await LockAsync(ct))
        {
            await change(await FindAsync(id, ct));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        // Yanıt veritabanındaki halden kurulsun; silinen satırlar bağlamda kalmasın.
        db.ChangeTracker.Clear();
        return await GetAsync(id, ct);
    }

    /// <summary>Bütün yazmalar site başına sıralanır; durum her zaman kilit içinde yeniden okunur.</summary>
    private async Task<IDbContextTransaction> LockAsync(CancellationToken ct)
    {
        var site = SiteId;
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
