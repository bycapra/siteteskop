using Microsoft.EntityFrameworkCore;
using Siteteskop.Shared.Persistence;

namespace Siteteskop.Api.Infrastructure;

public static class DatabaseInitializer
{
    /// <summary>
    /// <c>Database:MigrateOnStartup</c> açıksa bekleyen migration'ları uygular,
    /// ardından tüm <see cref="IDataSeeder"/>'ları sırayla çalıştırır.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var logger = services.GetRequiredService<ILogger<AppDbContext>>();

        if (app.Configuration.GetValue("Database:MigrateOnStartup", false))
        {
            var db = services.GetRequiredService<AppDbContext>();
            var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
            if (pending.Count > 0)
            {
                logger.LogInformation("Migration uygulanıyor: {Migrations}", string.Join(", ", pending));
                await db.Database.MigrateAsync();
            }
        }

        if (app.Configuration.GetValue("Database:SeedOnStartup", true))
        {
            foreach (var seeder in services.GetServices<IDataSeeder>().OrderBy(s => s.Order))
                await seeder.SeedAsync(CancellationToken.None);
        }
    }
}
