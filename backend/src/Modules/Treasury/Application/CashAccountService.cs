using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Treasury.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Finance;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.Validation;

namespace Siteteskop.Modules.Treasury.Application;

/// <summary>Kasa ve banka hesapları; bakiye = tahsilatlar + gelirler - giderler.</summary>
public sealed class CashAccountService(AppDbContext db, ITenantContext tenant, IEnumerable<ICashMovementSource> sources)
{
    public async Task<IReadOnlyList<CashAccountDto>> ListAsync(CancellationToken ct)
    {
        await TreasuryDefaults.EnsureAsync(db, RequireSite(), ct);
        var accounts = await db.Set<CashAccount>().AsNoTracking().ToListAsync(ct);
        return await ToDtosAsync(accounts, ct);
    }

    public async Task<CashAccountDto> GetAsync(Guid id, CancellationToken ct)
    {
        var account = await db.Set<CashAccount>().AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new NotFoundException("Hesap bulunamadı.");
        return (await ToDtosAsync([account], ct)).Single();
    }

    public async Task<CashAccountDto> CreateAsync(CashAccountRequest request, CancellationToken ct)
    {
        await TreasuryDefaults.EnsureAsync(db, RequireSite(), ct);
        await EnsureUniqueNameAsync(request.Name, null, ct);

        // Varsayılan değişimi iki kayıt gerektirir (benzersiz indeks); ikisi birlikte olmalı.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var account = new CashAccount();
        Apply(account, request);
        if (request.IsDefault) await ClearDefaultAsync(ct);
        account.IsDefault = request.IsDefault;
        db.Add(account);
        await SaveAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(account.Id, ct);
    }

    public async Task<CashAccountDto> UpdateAsync(Guid id, CashAccountRequest request, CancellationToken ct)
    {
        var account = await db.Set<CashAccount>().FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new NotFoundException("Hesap bulunamadı.");
        await EnsureUniqueNameAsync(request.Name, id, ct);

        if (account.IsDefault && !request.IsDefault)
            throw new ConflictException("Varsayılan hesap değiştirilemez; önce başka bir hesabı varsayılan yapın.");
        if (account.IsDefault && !request.IsActive)
            throw new ConflictException("Varsayılan hesap pasife alınamaz; önce başka bir hesabı varsayılan yapın.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (request.IsDefault && !account.IsDefault)
        {
            await ClearDefaultAsync(ct);
            account.IsDefault = true;
        }
        Apply(account, request);
        await SaveAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var account = await db.Set<CashAccount>().FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new NotFoundException("Hesap bulunamadı.");
        if (account.IsDefault)
            throw new ConflictException("Varsayılan hesap silinemez.");

        var used = await db.Set<CashEntry>().AnyAsync(e => e.AccountId == id, ct);
        foreach (var source in sources)
            used = used || await source.AnyForAccountAsync(id, ct);
        if (used)
            throw new ConflictException("Hareketi olan hesap silinemez; pasife alabilirsiniz.");

        db.Remove(account);
        await db.SaveChangesAsync(ct);
    }

    private async Task<List<CashAccountDto>> ToDtosAsync(IReadOnlyCollection<CashAccount> accounts, CancellationToken ct)
    {
        var ids = accounts.Select(a => a.Id).ToList();
        var entries = await db.Set<CashEntry>().AsNoTracking()
            .Where(e => ids.Contains(e.AccountId))
            .GroupBy(e => new { e.AccountId, e.Kind })
            .Select(g => new { g.Key.AccountId, g.Key.Kind, Amount = g.Sum(e => e.Amount) })
            .ToListAsync(ct);

        var payments = new Dictionary<Guid, decimal>();
        foreach (var source in sources)
            foreach (var (accountId, amount) in await source.SumByAccountAsync(ct))
                payments[accountId] = payments.GetValueOrDefault(accountId) + amount;

        decimal Sum(Guid id, CashEntryKind kind) => entries.Where(e => e.AccountId == id && e.Kind == kind).Sum(e => e.Amount);

        return accounts
            .OrderByDescending(a => a.IsDefault).ThenByDescending(a => a.IsActive).ThenBy(a => a.Type).ThenBy(a => a.Name)
            .Select(a =>
            {
                var paid = payments.GetValueOrDefault(a.Id);
                var income = Sum(a.Id, CashEntryKind.Income);
                var expense = Sum(a.Id, CashEntryKind.Expense);
                return new CashAccountDto(a.Id, a.Name, a.Type, a.BankName, a.Iban, a.IsActive, a.IsDefault,
                    paid + income - expense, paid, income, expense);
            })
            .ToList();
    }

    private async Task EnsureUniqueNameAsync(string name, Guid? exceptId, CancellationToken ct)
    {
        var n = name.Trim().ToLower();
        if (await db.Set<CashAccount>().AnyAsync(a => a.Name.ToLower() == n && a.Id != exceptId, ct))
            throw new ConflictException("Bu adla bir hesap zaten var.");
    }

    /// <summary>Mevcut varsayılanı kaldırır ve kaydeder (benzersiz indeks yüzünden yeni varsayılandan önce).</summary>
    private async Task ClearDefaultAsync(CancellationToken ct)
    {
        var current = await db.Set<CashAccount>().Where(a => a.IsDefault).ToListAsync(ct);
        if (current.Count == 0) return;
        foreach (var a in current) a.IsDefault = false;
        await db.SaveChangesAsync(ct);
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException("Bu adla bir hesap zaten var.");
        }
    }

    private static void Apply(CashAccount a, CashAccountRequest r)
    {
        a.Name = r.Name.Trim();
        a.Type = r.Type;
        a.BankName = r.Type == CashAccountType.Bank && !string.IsNullOrWhiteSpace(r.BankName) ? r.BankName.Trim() : null;
        a.Iban = r.Type == CashAccountType.Bank ? IbanRules.Normalize(r.Iban) : null;
        a.IsActive = r.IsActive;
    }

    private Guid RequireSite() => tenant.SiteId ?? throw new ForbiddenException("Önce bir site seçin.");
}

/// <summary>Diğer modüller için hesap doğrulama ve adları (<see cref="ICashAccountDirectory"/>).</summary>
internal sealed class CashAccountDirectory(AppDbContext db, ITenantContext tenant) : ICashAccountDirectory
{
    public async Task<CashAccountInfo> ResolveForEntryAsync(Guid? accountId, CancellationToken ct = default)
    {
        if (accountId is null)
        {
            await TreasuryDefaults.EnsureAsync(db, tenant.SiteId ?? throw new ForbiddenException("Önce bir site seçin."), ct);
            var def = await db.Set<CashAccount>().AsNoTracking().FirstOrDefaultAsync(a => a.IsDefault, ct)
                ?? throw new AppValidationException("accountId", "Varsayılan hesap bulunamadı; bir hesap seçin.");
            return new CashAccountInfo(def.Id, def.Name, def.IsActive);
        }

        var account = await db.Set<CashAccount>().AsNoTracking().FirstOrDefaultAsync(a => a.Id == accountId, ct)
            ?? throw new AppValidationException("accountId", "Hesap bulunamadı.");
        if (!account.IsActive)
            throw new AppValidationException("accountId", "Pasif hesaba kayıt yapılamaz.");
        return new CashAccountInfo(account.Id, account.Name, account.IsActive);
    }

    public async Task<IReadOnlyDictionary<Guid, CashAccountInfo>> ListAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
        await db.Set<CashAccount>().AsNoTracking().Where(a => ids.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => new CashAccountInfo(a.Id, a.Name, a.IsActive), ct);
}
