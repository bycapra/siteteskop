using System.Net;
using System.Net.Http.Json;
using Siteteskop.IntegrationTests.Infrastructure;

namespace Siteteskop.IntegrationTests;

/// <summary>
/// Çoklu site (multi-tenant) izolasyonu: bir sitenin kullanıcısı başka bir sitenin
/// verisini hiçbir yoldan göremez veya değiştiremez.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class TenantIsolationTests(ApiFixture api)
{
    [Fact]
    public async Task Manager_of_site_A_cannot_select_site_B()
    {
        var (siteA, _) = await TestData.CreateSiteWithBlockAsync(api);
        var (siteB, _) = await TestData.CreateSiteWithBlockAsync(api);
        var managerA = await TestData.CreateMemberAsync(api, siteA, "SiteManager");

        managerA.UseSite(siteB);

        Assert.Equal(HttpStatusCode.Forbidden, (await managerA.GetAsync("/api/units")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await managerA.GetAsync("/api/blocks")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await managerA.GetAsync("/api/members")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await managerA.PostAsJsonAsync("/api/blocks", new { name = "Sızma" })).StatusCode);
    }

    [Fact]
    public async Task Records_of_site_B_are_invisible_and_immutable_from_site_A_context()
    {
        var (siteA, blockA) = await TestData.CreateSiteWithBlockAsync(api);
        var (siteB, blockB) = await TestData.CreateSiteWithBlockAsync(api);
        var managerA = await TestData.CreateMemberAsync(api, siteA, "SiteManager");
        var adminB = await api.LoginAsAdminAsync(siteB);
        var unitB = await TestData.CreateUnitAsync(adminB, blockB, "B-1");

        // Site A bağlamında Site B'nin kayıtlarına doğrudan id ile erişim
        Assert.Equal(HttpStatusCode.NotFound, (await managerA.GetAsync($"/api/units/{unitB}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await managerA.GetAsync($"/api/blocks/{blockB}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await TestData.PutUnitAsync(managerA, unitB, blockA, "çalındı")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await managerA.DeleteAsync($"/api/units/{unitB}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await managerA.DeleteAsync($"/api/blocks/{blockB}")).StatusCode);

        // Site B'nin bloğuna birim eklemeye çalışmak
        var res = await managerA.PostAsJsonAsync("/api/units", new { blockId = blockB, number = "X", floor = 1, type = "Apartment" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        res = await managerA.PostAsJsonAsync($"/api/blocks/{blockB}/units/bulk", new { fromFloor = 1, toFloor = 1, unitsPerFloor = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);

        // Site A listelerinde Site B verisi yok
        var units = await (await managerA.GetAsync("/api/units")).ReadJsonAsync();
        Assert.Equal(0, units.GetProperty("totalCount").GetInt32());

        // Site B'nin birimi değişmemiş olmalı
        var stillThere = await (await adminB.GetAsync($"/api/units/{unitB}")).ReadJsonAsync();
        Assert.Equal("B-1", stillThere.GetProperty("number").GetString());
    }

    [Fact]
    public async Task Manager_sees_only_own_sites_and_cannot_access_other_site_details()
    {
        var (siteA, _) = await TestData.CreateSiteWithBlockAsync(api);
        var (siteB, _) = await TestData.CreateSiteWithBlockAsync(api);
        var managerA = await TestData.CreateMemberAsync(api, siteA, "SiteManager");

        var sites = await (await managerA.GetAsync("/api/sites")).ReadJsonAsync();
        var ids = sites.EnumerateArray().Select(s => s.Id()).ToList();
        Assert.Equal([siteA], ids);

        Assert.Equal(HttpStatusCode.NotFound, (await managerA.GetAsync($"/api/sites/{siteB}")).StatusCode);
        var update = await managerA.PutAsJsonAsync($"/api/sites/{siteB}", new { name = "Ele geçirildi", managementType = "Complex" });
        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
    }

    [Fact]
    public async Task Membership_of_other_site_cannot_be_changed()
    {
        var (siteA, _) = await TestData.CreateSiteWithBlockAsync(api);
        var (siteB, _) = await TestData.CreateSiteWithBlockAsync(api);
        var managerA = await TestData.CreateMemberAsync(api, siteA, "SiteManager");
        await TestData.CreateMemberAsync(api, siteB, "Staff");

        var adminB = await api.LoginAsAdminAsync(siteB);
        var membersB = await (await adminB.GetAsync("/api/members")).ReadJsonAsync();
        var memberB = membersB[0].Id("membershipId");

        Assert.Equal(HttpStatusCode.NotFound,
            (await managerA.PutAsJsonAsync($"/api/members/{memberB}", new { role = "SiteManager" }, ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await managerA.DeleteAsync($"/api/members/{memberB}")).StatusCode);
    }

    [Fact]
    public async Task Request_without_selected_site_cannot_reach_site_resources()
    {
        var (siteA, _) = await TestData.CreateSiteWithBlockAsync(api);
        var managerA = await TestData.CreateMemberAsync(api, siteA, "SiteManager");
        managerA.DefaultRequestHeaders.Remove("X-Site-Id");

        Assert.Equal(HttpStatusCode.Forbidden, (await managerA.GetAsync("/api/units")).StatusCode);
    }
}
