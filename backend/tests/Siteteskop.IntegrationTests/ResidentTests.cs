using System.Net;
using System.Net.Http.Json;
using Siteteskop.IntegrationTests.Infrastructure;

namespace Siteteskop.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class ResidentTests(ApiFixture api)
{
    private static async Task<Guid> AddMemberUserAsync(HttpClient admin, string role = "Owner")
    {
        var m = await admin.PostOkAsync("/api/members", new
        {
            email = $"res-{Guid.NewGuid():N}@test.local", role, fullName = "Sakin Kişi", password = "Parola1234",
        });
        return m.Id("userId");
    }

    [Fact]
    public async Task Member_can_be_linked_to_unit_and_listed_with_block_and_unit()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var unitId = await TestData.CreateUnitAsync(admin, blockId, "12");
        var userId = await AddMemberUserAsync(admin);

        var created = await admin.PostOkAsync("/api/residents",
            new { unitId, userId, type = "Tenant", moveInDate = "2026-01-15" });
        Assert.Equal("A Blok", created.GetProperty("blockName").GetString());
        Assert.Equal("12", created.GetProperty("unitNumber").GetString());
        Assert.Equal("Tenant", created.GetProperty("type").GetString());
        Assert.Equal("2026-01-15", created.GetProperty("moveInDate").GetString());

        var list = await (await admin.GetAsync($"/api/residents?unitId={unitId}")).ReadJsonAsync();
        Assert.Single(list.EnumerateArray());

        // Aynı kullanıcı aynı bölümde ikinci güncel kayıt olamaz
        var dup = await admin.PostAsJsonAsync("/api/residents", new { unitId, userId, type = "Owner" }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);

        // Taşınınca (çıkış tarihi) güncel listeden düşer, geçmişte kalır
        var id = created.Id();
        var put = await admin.PutAsJsonAsync($"/api/residents/{id}",
            new { type = "Tenant", moveInDate = "2026-01-15", moveOutDate = "2026-06-30" }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Empty((await (await admin.GetAsync("/api/residents")).ReadJsonAsync()).EnumerateArray());
        Assert.Single((await (await admin.GetAsync("/api/residents?includePast=true")).ReadJsonAsync()).EnumerateArray());
    }

    [Fact]
    public async Task Removing_a_member_closes_their_current_residencies_and_keeps_history()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var unit1 = await TestData.CreateUnitAsync(admin, blockId, "1");
        var unit2 = await TestData.CreateUnitAsync(admin, blockId, "2");
        var member = await admin.PostOkAsync("/api/members", new
        {
            email = $"res-{Guid.NewGuid():N}@test.local", role = "Owner", fullName = "Giden Sakin", password = "Parola1234",
        });
        var userId = member.Id("userId");

        await admin.PostOkAsync("/api/residents", new { unitId = unit1, userId, type = "Owner", moveInDate = "2025-01-01" });
        var past = await admin.PostOkAsync("/api/residents",
            new { unitId = unit2, userId, type = "Tenant", moveInDate = "2024-01-01", moveOutDate = "2024-12-31" });

        var del = await admin.DeleteAsync($"/api/members/{member.Id("membershipId")}");
        Assert.Equal(HttpStatusCode.NoContent, del.StatusCode);

        Assert.Empty((await (await admin.GetAsync($"/api/residents?userId={userId}")).ReadJsonAsync()).EnumerateArray());
        var history = (await (await admin.GetAsync($"/api/residents?userId={userId}&includePast=true")).ReadJsonAsync())
            .EnumerateArray().ToList();
        Assert.Equal(2, history.Count);
        Assert.All(history, r => Assert.NotEqual(System.Text.Json.JsonValueKind.Null, r.GetProperty("moveOutDate").ValueKind));
        // Önceden kapanmış kaydın tarihi değişmez
        Assert.Equal("2024-12-31", history.Single(r => r.Id() == past.Id()).GetProperty("moveOutDate").GetString());

        // Üye olmayan kullanıcının kaydı yeniden güncel yapılamaz
        var closed = history.Single(r => r.Id() != past.Id());
        var reopen = await admin.PutAsJsonAsync($"/api/residents/{closed.Id()}",
            new { type = "Owner", moveInDate = "2025-01-01", moveOutDate = (string?)null }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, reopen.StatusCode);
    }

    [Fact]
    public async Task Bulk_removing_members_closes_residencies_only_in_that_site()
    {
        var (siteA, blockA) = await TestData.CreateSiteWithBlockAsync(api);
        var (siteB, blockB) = await TestData.CreateSiteWithBlockAsync(api);
        var adminA = await api.LoginAsAdminAsync(siteA);
        var adminB = await api.LoginAsAdminAsync(siteB);
        var unitA = await TestData.CreateUnitAsync(adminA, blockA, "1");
        var unitB = await TestData.CreateUnitAsync(adminB, blockB, "1");

        var email = $"res-{Guid.NewGuid():N}@test.local";
        var inA = await adminA.PostOkAsync("/api/members", new { email, role = "Owner", fullName = "İki Siteli", password = "Parola1234" });
        var inB = await adminB.PostOkAsync("/api/members", new { email, role = "Tenant" });
        var userId = inA.Id("userId");
        await adminA.PostOkAsync("/api/residents", new { unitId = unitA, userId, type = "Owner" });
        await adminB.PostOkAsync("/api/residents", new { unitId = unitB, userId, type = "Tenant" });

        var bulk = await adminA.PostAsJsonAsync("/api/members/bulk-delete", new { ids = new[] { inA.Id("membershipId") } }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.OK, bulk.StatusCode);

        Assert.Empty((await (await adminA.GetAsync($"/api/residents?userId={userId}")).ReadJsonAsync()).EnumerateArray());
        Assert.Single((await (await adminB.GetAsync($"/api/residents?userId={userId}")).ReadJsonAsync()).EnumerateArray());
        Assert.Equal(userId, inB.Id("userId"));
    }

    [Fact]
    public async Task User_who_is_not_a_site_member_cannot_be_linked()
    {
        var (siteA, blockA) = await TestData.CreateSiteWithBlockAsync(api);
        var (siteB, _) = await TestData.CreateSiteWithBlockAsync(api);
        var adminA = await api.LoginAsAdminAsync(siteA);
        var adminB = await api.LoginAsAdminAsync(siteB);
        var unitA = await TestData.CreateUnitAsync(adminA, blockA, "1");
        var userOfB = await AddMemberUserAsync(adminB);

        var res = await adminA.PostAsJsonAsync("/api/residents", new { unitId = unitA, userId = userOfB, type = "Owner" }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Move_out_before_move_in_is_rejected()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var unitId = await TestData.CreateUnitAsync(admin, blockId, "1");
        var userId = await AddMemberUserAsync(admin);

        var res = await admin.PostAsJsonAsync("/api/residents",
            new { unitId, userId, type = "Owner", moveInDate = "2026-05-01", moveOutDate = "2026-01-01" }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Only_managers_write_and_staff_read_and_other_sites_are_isolated()
    {
        var (siteA, blockA) = await TestData.CreateSiteWithBlockAsync(api);
        var (siteB, blockB) = await TestData.CreateSiteWithBlockAsync(api);
        var adminA = await api.LoginAsAdminAsync(siteA);
        var adminB = await api.LoginAsAdminAsync(siteB);
        var unitA = await TestData.CreateUnitAsync(adminA, blockA, "1");
        var unitB = await TestData.CreateUnitAsync(adminB, blockB, "1");
        var userA = await AddMemberUserAsync(adminA);
        var userB = await AddMemberUserAsync(adminB);
        var residentB = (await adminB.PostOkAsync("/api/residents", new { unitId = unitB, userId = userB, type = "Owner" })).Id();

        var staffA = await TestData.CreateMemberAsync(api, siteA, "Staff");
        var ownerA = await TestData.CreateMemberAsync(api, siteA, "Owner");
        var managerA = await TestData.CreateMemberAsync(api, siteA, "SiteManager");

        Assert.Equal(HttpStatusCode.OK, (await staffA.GetAsync("/api/residents")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ownerA.GetAsync("/api/residents")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await staffA.PostAsJsonAsync("/api/residents", new { unitId = unitA, userId = userA, type = "Owner" }, ApiFixture.Json)).StatusCode);

        // Site A yöneticisi B'nin kaydına dokunamaz
        Assert.Equal(HttpStatusCode.NotFound, (await managerA.DeleteAsync($"/api/residents/{residentB}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await managerA.PutAsJsonAsync($"/api/residents/{residentB}", new { type = "Tenant" }, ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await managerA.PostAsJsonAsync("/api/residents/bulk-delete", new { ids = new[] { residentB } }, ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await managerA.PostAsJsonAsync("/api/residents", new { unitId = unitB, userId = userA, type = "Owner" }, ApiFixture.Json)).StatusCode);
        Assert.Empty((await (await managerA.GetAsync("/api/residents")).ReadJsonAsync()).EnumerateArray());
        Assert.Single((await (await adminB.GetAsync("/api/residents")).ReadJsonAsync()).EnumerateArray());
    }

    [Fact]
    public async Task Deleting_unit_removes_its_residents()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var unitId = await TestData.CreateUnitAsync(admin, blockId, "1");
        var userId = await AddMemberUserAsync(admin);
        await admin.PostOkAsync("/api/residents", new { unitId, userId, type = "Owner" });

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/units/{unitId}")).StatusCode);
        Assert.Empty((await (await admin.GetAsync("/api/residents")).ReadJsonAsync()).EnumerateArray());
    }
}

[Collection(ApiCollection.Name)]
public sealed class BulkDeleteTests(ApiFixture api)
{
    private static object Ids(params Guid[] ids) => new { ids };

    [Fact]
    public async Task Bulk_delete_units_removes_them_with_residents_and_is_all_or_nothing()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var u1 = await TestData.CreateUnitAsync(admin, blockId, "1");
        var u2 = await TestData.CreateUnitAsync(admin, blockId, "2");
        var u3 = await TestData.CreateUnitAsync(admin, blockId, "3");
        var member = await admin.PostOkAsync("/api/members", new { email = $"b-{Guid.NewGuid():N}@test.local", role = "Owner", fullName = "X", password = "Parola1234" });
        await admin.PostOkAsync("/api/residents", new { unitId = u1, userId = member.Id("userId"), type = "Owner" });

        // Listede olmayan bir id varsa hiçbiri silinmez
        var bad = await admin.PostAsJsonAsync("/api/units/bulk-delete", Ids(u1, Guid.NewGuid()), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.NotFound, bad.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/units/{u1}")).StatusCode);

        var ok = await admin.PostAsJsonAsync("/api/units/bulk-delete", Ids(u1, u2), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(2, (await ok.ReadJsonAsync()).GetProperty("deletedCount").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/units/{u2}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/units/{u3}")).StatusCode);
        Assert.Empty((await (await admin.GetAsync("/api/residents")).ReadJsonAsync()).EnumerateArray());

        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/units/bulk-delete", Ids(), ApiFixture.Json)).StatusCode);
    }

    [Fact]
    public async Task Bulk_delete_blocks_refuses_when_any_block_has_units()
    {
        var (siteId, blockA) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var blockB = (await admin.PostOkAsync("/api/blocks", new { name = "B Blok" })).Id();
        var blockC = (await admin.PostOkAsync("/api/blocks", new { name = "C Blok" })).Id();
        await TestData.CreateUnitAsync(admin, blockA, "1");

        var res = await admin.PostAsJsonAsync("/api/blocks/bulk-delete", Ids(blockA, blockB), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/blocks/{blockB}")).StatusCode);

        var ok = await admin.PostAsJsonAsync("/api/blocks/bulk-delete", Ids(blockB, blockC), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/blocks/{blockB}")).StatusCode);
    }

    [Fact]
    public async Task Bulk_remove_members_protects_self()
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var managerEmail = $"mgr-{Guid.NewGuid():N}@test.local";
        var mgr = await admin.PostOkAsync("/api/members", new { email = managerEmail, role = "SiteManager", fullName = "Yönetici", password = "Parola1234" });
        var o1 = await admin.PostOkAsync("/api/members", new { email = $"o1-{Guid.NewGuid():N}@test.local", role = "Owner", fullName = "O1", password = "Parola1234" });
        var o2 = await admin.PostOkAsync("/api/members", new { email = $"o2-{Guid.NewGuid():N}@test.local", role = "Owner", fullName = "O2", password = "Parola1234" });
        var manager = await api.LoginAsync(managerEmail, "Parola1234", siteId);

        // Yönetici kendi üyeliğini toplu silemez
        var self = await manager.PostAsJsonAsync("/api/members/bulk-delete", Ids(mgr.Id("membershipId"), o1.Id("membershipId")), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, self.StatusCode);

        // Seçimde kendisi yoksa diğer üyeler toplu çıkarılabilir
        var ok = await manager.PostAsJsonAsync("/api/members/bulk-delete", Ids(o1.Id("membershipId"), o2.Id("membershipId")), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(2, (await ok.ReadJsonAsync()).GetProperty("deletedCount").GetInt32());

        var left = await (await admin.GetAsync("/api/members")).ReadJsonAsync();
        Assert.Single(left.EnumerateArray());
    }

    [Fact]
    public async Task Bulk_delete_requires_manager_and_respects_tenant_isolation()
    {
        var (siteA, blockA) = await TestData.CreateSiteWithBlockAsync(api);
        var (siteB, blockB) = await TestData.CreateSiteWithBlockAsync(api);
        var adminB = await api.LoginAsAdminAsync(siteB);
        var unitB = await TestData.CreateUnitAsync(adminB, blockB, "1");
        var adminA = await api.LoginAsAdminAsync(siteA);
        var unitA = await TestData.CreateUnitAsync(adminA, blockA, "1");

        var staffA = await TestData.CreateMemberAsync(api, siteA, "Staff");
        var managerA = await TestData.CreateMemberAsync(api, siteA, "SiteManager");

        foreach (var path in new[] { "units", "blocks", "members", "residents" })
            Assert.Equal(HttpStatusCode.Forbidden,
                (await staffA.PostAsJsonAsync($"/api/{path}/bulk-delete", Ids(unitA), ApiFixture.Json)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound,
            (await managerA.PostAsJsonAsync("/api/units/bulk-delete", Ids(unitA, unitB), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await adminB.GetAsync($"/api/units/{unitB}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await adminA.GetAsync($"/api/units/{unitA}")).StatusCode);
    }
}
