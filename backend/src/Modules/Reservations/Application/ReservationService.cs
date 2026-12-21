using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Siteteskop.Modules.Reservations.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Reservations.Application;

public sealed class ReservationService(AppDbContext db, ITenantContext tenant, ICurrentUser user, TimeProvider clock)
{
    private const int CalendarDays = 30;
    private bool Manager => tenant.IsSuperAdmin || tenant.Role == SiteRole.SiteManager;
    private Guid UserId => user.UserId ?? throw new UnauthorizedException();
    private DateTime Now => clock.GetUtcNow().ToOffset(TimeSpan.FromHours(3)).DateTime;

    // Alan saatlerinin değiştirilmesi ve rezervasyon yazımı aynı kilidi kullanır.
    private async Task<IDbContextTransaction> LockAsync(CancellationToken ct)
    {
        var site = tenant.SiteId ?? throw new ForbiddenException();
        var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(8243, {site.GetHashCode()})", ct);
            return tx;
        }
        catch
        {
            await tx.DisposeAsync();
            throw;
        }
    }

    public async Task<CalendarDto> CalendarAsync(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(Now);
        var areas = await db.Set<CommonArea>().Where(a => Manager || a.IsActive).OrderBy(a => a.Name)
            .Select(a => new AreaDto(a.Id, a.Name, a.Opens, a.Closes, a.IsActive)).ToListAsync(ct);
        return new(today, today.AddDays(CalendarDays - 1), areas);
    }

    public async Task<AreaDto> SaveAreaAsync(Guid? id, AreaInput input, CancellationToken ct)
    {
        await using var tx = await LockAsync(ct);
        var name = input.Name.Trim();
        var area = id.HasValue
            ? await db.Set<CommonArea>().SingleOrDefaultAsync(a => a.Id == id, ct) ?? throw new NotFoundException()
            : new CommonArea { Name = name };
        if (await db.Set<CommonArea>().AnyAsync(a => a.Id != area.Id && a.Name == name, ct))
            throw new ConflictException("Bu adla bir ortak alan zaten var.");

        var now = Now;
        var today = DateOnly.FromDateTime(now);
        if (id.HasValue && await db.Set<Reservation>().AnyAsync(r => r.AreaId == area.Id
            && (r.Date > today || (r.Date == today && r.Hour >= now.Hour))
            && (!input.IsActive || r.Hour < input.Opens || r.Hour >= input.Closes), ct))
            throw new ConflictException("Devam eden veya yaklaşan bir rezervasyon bu değişikliği engelliyor.");

        area.Name = name;
        area.Opens = input.Opens;
        area.Closes = input.Closes;
        area.IsActive = input.IsActive;
        if (!id.HasValue) db.Add(area);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(area.Id, name, area.Opens, area.Closes, area.IsActive);
    }

    private async Task<CommonArea> ActiveAreaAsync(Guid id, DateOnly date, DateTime now, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(now);
        if (date < today || date >= today.AddDays(CalendarDays))
            throw new AppValidationException("date", "Bugün dahil önümüzdeki 30 gün içinde bir tarih seçin.");
        return await db.Set<CommonArea>().SingleOrDefaultAsync(a => a.Id == id && a.IsActive, ct)
            ?? throw new NotFoundException("Aktif ortak alan bulunamadı.");
    }

    public async Task<List<SlotDto>> DayAsync(Guid areaId, DateOnly date, CancellationToken ct)
    {
        var now = Now;
        var area = await ActiveAreaAsync(areaId, date, now, ct);
        var manager = Manager;
        var uid = UserId;
        var taken = await db.Set<Reservation>().Where(r => r.AreaId == areaId && r.Date == date)
            .Select(r => new SlotDto(r.Hour, true, r.UserId == uid, manager || r.UserId == uid ? r.Id : null,
                manager ? db.Users.Where(u => u.Id == r.UserId).Select(u => u.FullName).FirstOrDefault() : null))
            .ToDictionaryAsync(s => s.Hour, ct);
        var start = date == DateOnly.FromDateTime(now) ? Math.Max(area.Opens, now.Hour + 1) : area.Opens;
        var slots = new List<SlotDto>();
        for (var h = start; h < area.Closes; h++)
            slots.Add(taken.GetValueOrDefault(h) ?? new SlotDto(h, false, false, null, null));
        return slots;
    }

    public async Task<BookingDto> BookAsync(ReservationInput input, CancellationToken ct)
    {
        await using var tx = await LockAsync(ct);
        var now = Now;
        var area = await ActiveAreaAsync(input.AreaId, input.Date, now, ct);
        if (input.Hour < area.Opens || input.Hour >= area.Closes ||
            (input.Date == DateOnly.FromDateTime(now) && input.Hour <= now.Hour))
            throw new AppValidationException("hour", "Kullanım saatleri içinde başlamamış bir saat seçin.");
        if (await db.Set<Reservation>().AnyAsync(r => r.AreaId == area.Id && r.Date == input.Date && r.Hour == input.Hour, ct))
            throw new ConflictException("Bu saat doldu. Lütfen başka bir saat seçin.");

        var booking = new Reservation { AreaId = area.Id, Date = input.Date, Hour = input.Hour, UserId = UserId };
        db.Add(booking);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(booking.Id, area.Name, booking.Date, booking.Hour);
    }

    public async Task<PagedResult<BookingDto>> MineAsync(PageQuery page, CancellationToken ct)
    {
        var now = Now;
        var today = DateOnly.FromDateTime(now);
        var uid = UserId;
        var q = from r in db.Set<Reservation>()
                join a in db.Set<CommonArea>() on r.AreaId equals a.Id
                where r.UserId == uid && (r.Date > today || (r.Date == today && r.Hour > now.Hour))
                orderby r.Date, r.Hour, r.Id
                select new BookingDto(r.Id, a.Name, r.Date, r.Hour);
        var count = await q.CountAsync(ct);
        var rows = await q.Skip(page.Skip).Take(page.SafePageSize).ToListAsync(ct);
        return new(rows, count, page.SafePage, page.SafePageSize);
    }

    public async Task CancelAsync(Guid id, CancellationToken ct)
    {
        await using var tx = await LockAsync(ct);
        var booking = await db.Set<Reservation>().SingleOrDefaultAsync(r => r.Id == id, ct);
        if (booking is null || (!Manager && booking.UserId != UserId)) throw new NotFoundException();
        if (booking.Date.ToDateTime(new TimeOnly(booking.Hour, 0)) <= Now)
            throw new ConflictException("Başlamış rezervasyon iptal edilemez.");
        db.Remove(booking);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
