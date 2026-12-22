using System.Net.Http.Json;

namespace Siteteskop.IntegrationTests.Infrastructure;

/// <summary>Testlerde ortak senaryo kurulumu.</summary>
public static class TestData
{
    /// <summary>Yeni bir site + bir blok oluşturur (SuperAdmin ile).</summary>
    public static async Task<(Guid SiteId, Guid BlockId)> CreateSiteWithBlockAsync(ApiFixture api, string? name = null)
    {
        var admin = await api.LoginAsAdminAsync();
        var site = await admin.PostOkAsync("/api/sites", new
        {
            name = name ?? $"Site {Guid.NewGuid():N}"[..20],
            managementType = "Complex",
        });
        var siteId = site.Id();

        admin.UseSite(siteId);
        var block = await admin.PostOkAsync("/api/blocks", new { name = "A Blok" });
        return (siteId, block.Id());
    }

    /// <summary>Aktif siteye belirtilen rolde yeni bir kullanıcı ekler ve o kullanıcıyla giriş yapar.</summary>
    public static async Task<HttpClient> CreateMemberAsync(ApiFixture api, Guid siteId, string role)
    {
        var admin = await api.LoginAsAdminAsync(siteId);
        var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@test.local";
        const string password = "Parola1234";
        await admin.PostOkAsync("/api/members", new { email, role, fullName = $"Test {role}", password });
        return await api.LoginAsync(email, password, siteId);
    }

    /// <summary><see cref="CreateMemberAsync"/> gibi; kullanıcı kimliğini de döner.</summary>
    public static async Task<(HttpClient Client, Guid UserId)> CreateMemberWithIdAsync(
        ApiFixture api, Guid siteId, string role, string? fullName = null)
    {
        var admin = await api.LoginAsAdminAsync(siteId);
        var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@test.local";
        const string password = "Parola1234";
        var m = await admin.PostOkAsync("/api/members", new { email, role, fullName = fullName ?? $"Test {role}", password });
        return (await api.LoginAsync(email, password, siteId), m.Id("userId"));
    }

    public static async Task<Guid> CreateUnitAsync(HttpClient client, Guid blockId, string number, int floor = 1)
    {
        var unit = await client.PostOkAsync("/api/units", new
        {
            blockId, number, floor, type = "Apartment", grossArea = 100m, netArea = 90m,
        });
        return unit.Id();
    }

    public static Task<HttpResponseMessage> PutUnitAsync(HttpClient client, Guid unitId, Guid blockId, string number) =>
        client.PutAsJsonAsync($"/api/units/{unitId}", new { blockId, number, floor = 1, type = "Apartment" }, ApiFixture.Json);
}
