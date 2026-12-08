using System.Net;
using System.Net.Http.Json;
using Siteteskop.IntegrationTests.Infrastructure;

namespace Siteteskop.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class SiteStructureTests(ApiFixture api)
{
    [Fact]
    public async Task Bulk_create_floor_based_numbers_and_detects_conflicts()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var manager = await TestData.CreateMemberAsync(api, siteId, "SiteManager");

        var result = await manager.PostOkAsync($"/api/blocks/{blockId}/units/bulk",
            new { fromFloor = -1, toFloor = 2, unitsPerFloor = 2, numbering = "FloorBased" });

        var numbers = result.GetProperty("units").EnumerateArray().Select(u => u.GetProperty("number").GetString()).ToList();
        Assert.Equal(["B1-1", "B1-2", "Z1", "Z2", "101", "102", "201", "202"], numbers);

        var conflict = await manager.PostAsJsonAsync($"/api/blocks/{blockId}/units/bulk",
            new { fromFloor = 1, toFloor = 1, unitsPerFloor = 3, numbering = "FloorBased" });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
    }

    [Fact]
    public async Task Bulk_create_sequential_continues_after_existing_numbers()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        await TestData.CreateUnitAsync(admin, blockId, "7");

        var result = await admin.PostOkAsync($"/api/blocks/{blockId}/units/bulk",
            new { fromFloor = 1, toFloor = 1, unitsPerFloor = 3 });

        var numbers = result.GetProperty("units").EnumerateArray().Select(u => u.GetProperty("number").GetString());
        Assert.Equal(["8", "9", "10"], numbers);
    }

    [Fact]
    public async Task Unit_number_is_unique_within_block_case_insensitive()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        await TestData.CreateUnitAsync(admin, blockId, "D-1");

        var res = await admin.PostAsJsonAsync("/api/units", new { blockId, number = "d-1", floor = 1, type = "Apartment" });
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task Validation_errors_use_camelCase_keys()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);

        var res = await admin.PostAsJsonAsync("/api/units",
            new { blockId, number = "", floor = 500, type = "Apartment", landShareNumerator = 5 });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);

        var errors = (await res.ReadJsonAsync()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("number", out _));
        Assert.True(errors.TryGetProperty("floor", out _));
        Assert.True(errors.TryGetProperty("landShare", out _));
    }

    [Fact]
    public async Task Summary_reports_land_share_consistency()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);

        foreach (var (no, share) in new[] { ("1", 300), ("2", 300), ("3", 400) })
            await admin.PostOkAsync("/api/units", new
            {
                blockId, number = no, floor = 1, type = "Apartment",
                landShareNumerator = share, landShareDenominator = 1000,
            });

        var summary = await (await admin.GetAsync("/api/units/summary")).ReadJsonAsync();
        var land = summary.GetProperty("landShare");
        Assert.Equal(3, summary.GetProperty("totalUnits").GetInt32());
        Assert.True(land.GetProperty("isConsistent").GetBoolean());
        Assert.Equal(1m, land.GetProperty("total").GetDecimal());

        await TestData.CreateUnitAsync(admin, blockId, "4");
        summary = await (await admin.GetAsync("/api/units/summary")).ReadJsonAsync();
        Assert.False(summary.GetProperty("landShare").GetProperty("isConsistent").GetBoolean());
    }

    [Fact]
    public async Task Staff_can_read_but_not_modify()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var staff = await TestData.CreateMemberAsync(api, siteId, "Staff");

        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync("/api/units")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await staff.PostAsJsonAsync("/api/units", new { blockId, number = "1", floor = 1, type = "Apartment" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.DeleteAsync($"/api/blocks/{blockId}")).StatusCode);
    }

    [Fact]
    public async Task Resident_cannot_list_units()
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        var owner = await TestData.CreateMemberAsync(api, siteId, "Owner");

        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/units")).StatusCode);
    }

    [Fact]
    public async Task Deleted_unit_disappears_and_number_can_be_reused()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var unitId = await TestData.CreateUnitAsync(admin, blockId, "5");

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/units/{unitId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/units/{unitId}")).StatusCode);

        await TestData.CreateUnitAsync(admin, blockId, "5"); // soft-delete sonrası aynı numara tekrar kullanılabilir
    }

    [Fact]
    public async Task Block_with_units_and_site_with_blocks_cannot_be_deleted()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        await TestData.CreateUnitAsync(admin, blockId, "1");

        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/blocks/{blockId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/sites/{siteId}")).StatusCode);
    }

    [Fact]
    public async Task Deleted_site_is_hidden_from_lists()
    {
        var admin = await api.LoginAsAdminAsync();
        var site = await admin.PostOkAsync("/api/sites", new { name = "Silinecek Site", managementType = "Apartment" });

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/sites/{site.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/sites/{site.Id()}")).StatusCode);

        var list = await (await admin.GetAsync("/api/sites")).ReadJsonAsync();
        Assert.DoesNotContain(list.EnumerateArray(), s => s.Id() == site.Id());
    }

    [Fact]
    public async Task Last_site_manager_cannot_be_demoted_by_themselves_or_others()
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        var manager = await TestData.CreateMemberAsync(api, siteId, "SiteManager");
        var members = await (await manager.GetAsync("/api/members")).ReadJsonAsync();
        var membershipId = members[0].Id("membershipId");

        var res = await manager.PutAsJsonAsync($"/api/members/{membershipId}", new { role = "Staff" }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }
}
