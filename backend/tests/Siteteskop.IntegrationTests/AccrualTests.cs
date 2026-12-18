using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Siteteskop.IntegrationTests.Infrastructure;

namespace Siteteskop.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class AccrualTests(ApiFixture api)
{
    private static async Task<Guid> UnitAsync(HttpClient c, Guid blockId, string number, string type = "Apartment",
        decimal? gross = 100m, int? shareNum = null, int? shareDen = null) =>
        (await c.PostOkAsync("/api/units", new
        {
            blockId, number, floor = 1, type, grossArea = gross, netArea = gross,
            landShareNumerator = shareNum, landShareDenominator = shareDen,
        })).Id();

    private static object Dues(decimal amount, string method = "Equal", string basis = "Total", int year = 2027, int month = 1,
        int monthCount = 1, string[]? unitTypes = null) => new
    {
        kind = "Dues", periodYear = year, periodMonth = month, monthCount,
        accrualDate = $"{year}-{month:00}-01", dueDate = $"{year}-{month:00}-10",
        method, basis, amount, unitTypes,
    };

    private static List<JsonElement> Lines(JsonElement e) => e.GetProperty("lines").EnumerateArray().ToList();
    private static decimal Amount(JsonElement e, string name = "amount") => e.GetProperty(name).GetDecimal();

    [Fact]
    public async Task Equal_total_is_split_to_the_kurus_and_sums_exactly()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        for (var i = 1; i <= 3; i++) await UnitAsync(admin, blockId, $"{i}");

        var preview = await admin.PostOkAsync("/api/accruals/preview", Dues(100m));
        var amounts = Lines(preview).Select(l => Amount(l)).ToList();
        Assert.Equal([33.34m, 33.33m, 33.33m], amounts);
        Assert.Equal(100m, Amount(preview, "amountPerPeriod"));
        Assert.Equal("Aidat - Ocak 2027", preview.GetProperty("titles")[0].GetString());
    }

    [Fact]
    public async Task Land_share_and_per_square_meter_distributions()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        await UnitAsync(admin, blockId, "1", gross: 80m, shareNum: 1, shareDen: 4);
        await UnitAsync(admin, blockId, "2", gross: 120m, shareNum: 3, shareDen: 4);

        var byShare = await admin.PostOkAsync("/api/accruals/preview", Dues(1000m, method: "LandShare"));
        Assert.Equal([250m, 750m], Lines(byShare).Select(l => Amount(l)).ToList());

        var perM2 = await admin.PostOkAsync("/api/accruals/preview", Dues(12.5m, method: "GrossArea", basis: "PerUnit"));
        Assert.Equal([1000m, 1500m], Lines(perM2).Select(l => Amount(l)).ToList());

        // Arsa payında birim tutar anlamsız
        var bad = await admin.PostAsJsonAsync("/api/accruals/preview", Dues(10m, method: "LandShare", basis: "PerUnit"), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task Missing_distribution_data_and_empty_scope_are_rejected()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        await UnitAsync(admin, blockId, "1", gross: null);
        await UnitAsync(admin, blockId, "2", type: "Shop");

        var noArea = await admin.PostAsJsonAsync("/api/accruals/preview", Dues(500m, method: "GrossArea"), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, noArea.StatusCode);
        Assert.Contains("A Blok / 1", (await noArea.ReadJsonAsync()).GetProperty("errors").GetProperty("method")[0].GetString());

        // Yalnızca dükkanlar: tek bölüm, alanı var
        var shops = await admin.PostOkAsync("/api/accruals/preview", Dues(500m, method: "GrossArea", unitTypes: ["Shop"]));
        Assert.Single(Lines(shops));

        var none = await admin.PostAsJsonAsync("/api/accruals/preview", Dues(500m, unitTypes: ["Parking"]), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, none.StatusCode);
    }

    [Fact]
    public async Task Multi_month_dues_create_one_accrual_per_month_and_block_duplicates_until_reversed()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        await UnitAsync(admin, blockId, "1");
        await UnitAsync(admin, blockId, "2");

        var res = await admin.PostAsJsonAsync("/api/accruals", Dues(1500m, basis: "PerUnit", month: 11, monthCount: 3), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var created = (await res.ReadJsonAsync()).EnumerateArray().ToList();
        Assert.Equal(3, created.Count);
        var titles = created.Select(c => c.GetProperty("title").GetString()).ToHashSet();
        Assert.Equal(["Aidat - Kasım 2027", "Aidat - Aralık 2027", "Aidat - Ocak 2028"], titles);
        var jan = created.Single(c => c.GetProperty("periodMonth").GetInt32() == 1);
        Assert.Equal("2028-01-10", jan.GetProperty("dueDate").GetString());
        Assert.All(created, c => Assert.Equal(3000m, Amount(c, "totalAmount")));

        // Çakışan dönem
        var dup = await admin.PostAsJsonAsync("/api/accruals", Dues(100m, month: 12), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);

        // İptal edilince aynı dönem yeniden tahakkuk edilebilir
        var dec = created.Single(c => c.GetProperty("periodMonth").GetInt32() == 12);
        await admin.PostOkAsync($"/api/accruals/{dec.Id()}/reverse", new { reason = "Tutar hatalı" });
        var again = await admin.PostAsJsonAsync("/api/accruals", Dues(1600m, basis: "PerUnit", month: 12), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    [Fact]
    public async Task Reversal_writes_negative_lines_and_cannot_be_repeated()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var unit = await UnitAsync(admin, blockId, "1");
        await UnitAsync(admin, blockId, "2");

        var extra = (await admin.PostOkAsync("/api/accruals", new
        {
            kind = "Extra", title = "Çatı onarımı", accrualDate = "2027-02-01", dueDate = "2027-03-01",
            method = "Equal", basis = "Total", amount = 10000m,
        })).EnumerateArray().Single();
        Assert.Equal("Çatı onarımı", extra.GetProperty("title").GetString());

        var noReason = await admin.PostAsJsonAsync($"/api/accruals/{extra.Id()}/reverse", new { reason = "" }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);

        var reversal = await admin.PostOkAsync($"/api/accruals/{extra.Id()}/reverse", new { reason = "Karar iptal edildi" });
        Assert.Equal("Reversal", reversal.GetProperty("status").GetString());
        Assert.Equal(-10000m, Amount(reversal, "totalAmount"));

        var detail = await (await admin.GetAsync($"/api/accruals/{reversal.Id()}")).ReadJsonAsync();
        Assert.All(Lines(detail), l => Assert.Equal(-5000m, Amount(l)));

        var original = await (await admin.GetAsync($"/api/accruals/{extra.Id()}")).ReadJsonAsync();
        Assert.Equal("Reversed", original.GetProperty("accrual").GetProperty("status").GetString());

        var twice = await admin.PostAsJsonAsync($"/api/accruals/{extra.Id()}/reverse", new { reason = "x" }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        var ofReversal = await admin.PostAsJsonAsync($"/api/accruals/{reversal.Id()}/reverse", new { reason = "x" }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, ofReversal.StatusCode);

        // Bölüm ekstresi: borç ve iptali; net sıfır
        var unitLines = (await (await admin.GetAsync($"/api/accruals/by-unit/{unit}")).ReadJsonAsync()).EnumerateArray().ToList();
        Assert.Equal(2, unitLines.Count);
        Assert.Equal(0m, unitLines.Sum(l => Amount(l)));

        // Liste filtreleri
        var active = await (await admin.GetAsync("/api/accruals?status=Active")).ReadJsonAsync();
        Assert.Equal(0, active.GetProperty("totalCount").GetInt32());
        var all = await (await admin.GetAsync("/api/accruals")).ReadJsonAsync();
        Assert.Equal(2, all.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Units_with_accruals_cannot_be_deleted()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var charged = await UnitAsync(admin, blockId, "1");
        await admin.PostOkAsync("/api/accruals", Dues(500m));
        var fresh = await UnitAsync(admin, blockId, "2");

        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/units/{charged}")).StatusCode);
        var bulk = await admin.PostAsJsonAsync("/api/units/bulk-delete", new { ids = new[] { charged, fresh } }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, bulk.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/units/{fresh}")).StatusCode);
    }

    [Fact]
    public async Task Only_finance_roles_can_access_and_sites_are_isolated()
    {
        var (siteA, blockA) = await TestData.CreateSiteWithBlockAsync(api);
        var (siteB, blockB) = await TestData.CreateSiteWithBlockAsync(api);
        var adminA = await api.LoginAsAdminAsync(siteA);
        var adminB = await api.LoginAsAdminAsync(siteB);
        var unitA = await UnitAsync(adminA, blockA, "1");
        await UnitAsync(adminB, blockB, "1");

        var accountant = await TestData.CreateMemberAsync(api, siteA, "Accountant");
        var created = (await accountant.PostOkAsync("/api/accruals", Dues(750m))).EnumerateArray().Single();
        Assert.Equal(HttpStatusCode.OK, (await accountant.GetAsync("/api/accruals")).StatusCode);

        foreach (var role in new[] { "Staff", "Owner", "Tenant" })
        {
            var c = await TestData.CreateMemberAsync(api, siteA, role);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/accruals")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsJsonAsync("/api/accruals", Dues(1m), ApiFixture.Json)).StatusCode);
        }

        // B sitesinden A'nın verisine erişilemez
        Assert.Equal(HttpStatusCode.NotFound, (await adminB.GetAsync($"/api/accruals/{created.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await adminB.PostAsJsonAsync($"/api/accruals/{created.Id()}/reverse", new { reason = "x" }, ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await adminB.GetAsync($"/api/accruals/by-unit/{unitA}")).StatusCode);
        Assert.Equal(0, (await (await adminB.GetAsync("/api/accruals")).ReadJsonAsync()).GetProperty("totalCount").GetInt32());
        var foreignBlock = await adminB.PostAsJsonAsync("/api/accruals/preview",
            new { kind = "Extra", title = "x", accrualDate = "2027-01-01", dueDate = "2027-01-01", method = "Equal", basis = "Total", amount = 1m, blockIds = new[] { blockA } },
            ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, foreignBlock.StatusCode);

        // B'nin aynı dönemi A'dakiyle çakışmaz
        var b = await adminB.PostAsJsonAsync("/api/accruals", Dues(750m), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Created, b.StatusCode);
    }
}
