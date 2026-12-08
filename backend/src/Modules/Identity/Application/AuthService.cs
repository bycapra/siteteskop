using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Identity.Domain;
using Siteteskop.Modules.Identity.Infrastructure;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;

namespace Siteteskop.Modules.Identity.Application;

public sealed class AuthService(
    AppDbContext db,
    UserManager<AppUser> users,
    JwtTokenService tokens,
    ISiteDirectory sites,
    TimeProvider clock)
{
    private const string InvalidCredentials = "E-posta veya şifre hatalı.";

    public async Task<AuthResponse> LoginAsync(LoginRequest request, string? ip, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null)
            throw new UnauthorizedException(InvalidCredentials);

        if (await users.IsLockedOutAsync(user))
            throw new UnauthorizedException("Çok fazla hatalı deneme. Lütfen daha sonra tekrar deneyin.");

        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            await users.AccessFailedAsync(user);
            throw new UnauthorizedException(InvalidCredentials);
        }

        if (!user.IsActive)
            throw new UnauthorizedException("Hesabınız pasif durumda.");

        await users.ResetAccessFailedCountAsync(user);
        user.LastLoginAt = clock.GetUtcNow();
        await users.UpdateAsync(user);

        return await IssueTokensAsync(user, ip, ct);
    }

    /// <summary>
    /// Refresh token'ı döndürür (rotation). İptal edilmiş bir token tekrar kullanılırsa
    /// çalınmış olabileceği varsayılır ve kullanıcının tüm oturumları kapatılır.
    /// </summary>
    public async Task<AuthResponse> RefreshAsync(RefreshRequest request, string? ip, CancellationToken ct)
    {
        var hash = JwtTokenService.Hash(request.RefreshToken);
        var stored = await db.Set<RefreshToken>().FirstOrDefaultAsync(t => t.TokenHash == hash, ct)
            ?? throw new UnauthorizedException("Oturum geçersiz.");

        var now = clock.GetUtcNow();

        if (stored.RevokedAt is not null)
        {
            await RevokeAllAsync(stored.UserId, ct);
            throw new UnauthorizedException("Oturum geçersiz. Lütfen tekrar giriş yapın.");
        }

        if (stored.ExpiresAt <= now)
            throw new UnauthorizedException("Oturum süresi doldu. Lütfen tekrar giriş yapın.");

        var user = await users.FindByIdAsync(stored.UserId.ToString());
        if (user is null || !user.IsActive)
            throw new UnauthorizedException("Oturum geçersiz.");

        var response = await IssueTokensAsync(user, ip, ct, replacing: stored);
        return response;
    }

    public async Task LogoutAsync(RefreshRequest request, CancellationToken ct)
    {
        var hash = JwtTokenService.Hash(request.RefreshToken);
        var stored = await db.Set<RefreshToken>().FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is { RevokedAt: null })
        {
            stored.RevokedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task<MeResponse> GetMeAsync(Guid userId, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new UnauthorizedException();
        var roles = await users.GetRolesAsync(user);

        var memberships = await db.Set<SiteMembership>()
            .AsNoTracking()
            .Where(m => m.UserId == userId)
            .Select(m => new { m.SiteId, m.Role })
            .ToListAsync(ct);

        var names = await sites.GetNamesAsync(memberships.Select(m => m.SiteId), ct);

        return new MeResponse(
            user.Id,
            user.Email ?? string.Empty,
            user.FullName,
            user.PhoneNumber,
            roles.Contains(SystemRoles.SuperAdmin),
            memberships
                .Where(m => names.ContainsKey(m.SiteId)) // silinmiş siteleri gösterme
                .Select(m => new MembershipSummary(m.SiteId, names[m.SiteId], m.Role))
                .OrderBy(m => m.SiteName)
                .ToList());
    }

    private async Task<AuthResponse> IssueTokensAsync(
        AppUser user, string? ip, CancellationToken ct, RefreshToken? replacing = null)
    {
        var roles = await users.GetRolesAsync(user);
        var (access, accessExpires) = tokens.CreateAccessToken(user, roles);
        var (refresh, refreshHash, refreshExpires) = tokens.CreateRefreshToken();
        var now = clock.GetUtcNow();

        if (replacing is not null)
        {
            replacing.RevokedAt = now;
            replacing.ReplacedByTokenHash = refreshHash;
        }

        db.Set<RefreshToken>().Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshHash,
            CreatedAt = now,
            ExpiresAt = refreshExpires,
            CreatedByIp = ip,
        });
        await db.SaveChangesAsync(ct);

        return new AuthResponse(access, accessExpires, refresh, refreshExpires);
    }

    private async Task RevokeAllAsync(Guid userId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await db.Set<RefreshToken>()
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
    }
}
