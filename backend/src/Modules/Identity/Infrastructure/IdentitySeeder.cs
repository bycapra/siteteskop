using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.Persistence;

namespace Siteteskop.Modules.Identity.Infrastructure;

/// <summary>
/// Sistem rollerini ve (yapılandırmada tanımlıysa) ilk SuperAdmin kullanıcısını oluşturur.
/// Yapılandırma: <c>Seed:SuperAdmin:Email</c>, <c>Seed:SuperAdmin:Password</c>, <c>Seed:SuperAdmin:FullName</c>.
/// </summary>
internal sealed class IdentitySeeder(
    RoleManager<AppRole> roles,
    UserManager<AppUser> users,
    IConfiguration configuration,
    ILogger<IdentitySeeder> logger) : IDataSeeder
{
    public int Order => -100;

    public async Task SeedAsync(CancellationToken ct)
    {
        if (!await roles.RoleExistsAsync(SystemRoles.SuperAdmin))
            await roles.CreateAsync(new AppRole(SystemRoles.SuperAdmin));

        var email = configuration["Seed:SuperAdmin:Email"];
        var password = configuration["Seed:SuperAdmin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return;

        if ((await users.GetUsersInRoleAsync(SystemRoles.SuperAdmin)).Count > 0)
            return;

        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new AppUser
            {
                UserName = email,
                Email = email,
                FullName = configuration["Seed:SuperAdmin:FullName"] ?? "Sistem Yöneticisi",
                EmailConfirmed = true,
            };
            var created = await users.CreateAsync(user, password);
            if (!created.Succeeded)
            {
                logger.LogError("SuperAdmin oluşturulamadı: {Errors}",
                    string.Join("; ", created.Errors.Select(e => e.Description)));
                return;
            }
        }

        await users.AddToRoleAsync(user, SystemRoles.SuperAdmin);
        logger.LogInformation("SuperAdmin kullanıcısı oluşturuldu: {Email}", email);
    }
}
