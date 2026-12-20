using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Siteteskop.IntegrationTests.Infrastructure;

namespace Siteteskop.IntegrationTests;

/// <summary>Genel bakış için aylık özetler ve sakinin kendi carisi.</summary>
[Collection(ApiCollection.Name)]
public sealed class DashboardTests(ApiFixture api)
{
    // Sunucunun "bugün"ü Türkiye saatine (UTC+3) göredir; testler de aynı ayı kullanmalı.
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
    private static readonly DateOnly ThisMonth = new(Today.Year, Today.Month, 1);
    private static readonly DateOnly LastMonth = ThisMonth.AddMonths(-1);

    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd");
    private static decimal D(JsonElement e, string name) => e.GetProperty(name).GetDecimal();

    private static async Task<Guid> AccrueAsync(HttpClient c, decimal amount, DateOnly accrualDate, string title)
    {
        var res = await c.PostAsJsonAsync("/api/accruals", new
        {
            kind = "Other", title, accrualDate = Iso(accrualDate), dueDate = Iso(accrualDate.AddDays(9)),
            method = "Equal", basis = "Total", amount,
        }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.ReadJsonAsync())[0].Id();
    }

    private static Task<JsonElement> PayAsync(HttpClient c, Guid unitId, decimal amount, DateOnly date) =>
        c.PostOkAsync("/api/payments", new { unitId, paymentDate = Iso(date), amount, method = "Cash" });

    private async Task<(HttpClient Client, Guid UserId)> ResidentAsync(HttpClient admin, Guid siteId, string role, Guid? unitId)
    {
        var email = $"res-{Guid.NewGuid():N}@test.local";
        const string password = "Parola1234";
        var m = await admin.PostOkAsync("/api/members", new { email, role, fullName = $"Sakin {role}", password });
        var userId = m.Id("userId");
        if (unitId is { } u)
            await admin.PostOkAsync("/api/residents", new { unitId = u, userId, type = role });
        return (await api.LoginAsync(email, password, siteId), userId);
    }

    [Fact]
    public async Task Monthly_ledger_totals_are_net_of_reversals_and_cover_every_month()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var unitId = await TestData.CreateUnitAsync(admin, blockId, "1");

        await AccrueAsync(admin, 1000m, LastMonth, "Geçen ay");
        await AccrueAsync(admin, 400m, ThisMonth, "Bu ay");
        var wrong = await AccrueAsync(admin, 250m, ThisMonth, "Hatalı");
        await admin.PostOkAsync($"/api/accruals/{wrong}/reverse", new { reason = "Hatalı tutar" });

        await PayAsync(admin, unitId, 600m, Today);
        var mistaken = await PayAsync(admin, unitId, 100m, Today);
        await admin.PostOkAsync($"/api/payments/{mistaken.GetProperty("payment").Id()}/reverse", new { reason = "Yanlış daire" });

        var months = (await admin.GetFromJsonAsync<JsonElement>("/api/ledger/monthly?months=3", ApiFixture.Json))
            .EnumerateArray().ToList();
        Assert.Equal(3, months.Count);
        Assert.Equal([Iso(ThisMonth.AddMonths(-2)), Iso(LastMonth), Iso(ThisMonth)],
            months.Select(m => m.GetProperty("month").GetString()));
        Assert.Equal(0m, D(months[0], "accrued"));
        Assert.Equal(1000m, D(months[1], "accrued"));
        Assert.Equal(0m, D(months[1], "collected"));
        Assert.Equal(400m, D(months[2], "accrued"));
        Assert.Equal(600m, D(months[2], "collected"));

        // Varsayılan 12 ay; sınır dışı değerler 400.
        Assert.Equal(12, (await admin.GetFromJsonAsync<JsonElement>("/api/ledger/monthly", ApiFixture.Json)).GetArrayLength());
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/ledger/monthly?months=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/ledger/monthly?months=25")).StatusCode);
    }

    [Fact]
    public async Task Monthly_cash_totals_split_income_and_expense_net_of_reversals()
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var accountId = (await admin.GetFromJsonAsync<JsonElement>("/api/cash-accounts", ApiFixture.Json))[0].Id();
        var expenseCat = (await admin.GetFromJsonAsync<JsonElement>("/api/cash-categories?kind=Expense", ApiFixture.Json))[0].Id();
        var incomeCat = (await admin.GetFromJsonAsync<JsonElement>("/api/cash-categories?kind=Income", ApiFixture.Json))[0].Id();

        object Entry(string kind, Guid categoryId, decimal amount, DateOnly date) =>
            new { kind, date = Iso(date), accountId, categoryId, amount, description = "Test" };

        await admin.PostOkAsync("/api/cash-entries", Entry("Income", incomeCat, 50m, LastMonth));
        await admin.PostOkAsync("/api/cash-entries", Entry("Expense", expenseCat, 300m, ThisMonth));
        var wrong = await admin.PostOkAsync("/api/cash-entries", Entry("Expense", expenseCat, 80m, ThisMonth));
        await admin.PostOkAsync($"/api/cash-entries/{wrong.Id()}/reverse", new { reason = "Mükerrer" });

        var months = (await admin.GetFromJsonAsync<JsonElement>("/api/cash-entries/monthly?months=6", ApiFixture.Json))
            .EnumerateArray().ToList();
        Assert.Equal(6, months.Count);
        Assert.Equal(Iso(ThisMonth), months[^1].GetProperty("month").GetString());
        Assert.Equal(50m, D(months[^2], "income"));
        Assert.Equal(0m, D(months[^2], "expense"));
        Assert.Equal(0m, D(months[^1], "income"));
        Assert.Equal(300m, D(months[^1], "expense"));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/cash-entries/monthly?months=30")).StatusCode);
    }

    [Fact]
    public async Task Residents_see_only_the_units_they_currently_live_in()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var unit1 = await TestData.CreateUnitAsync(admin, blockId, "1");
        var unit2 = await TestData.CreateUnitAsync(admin, blockId, "2");
        await AccrueAsync(admin, 2000m, LastMonth, "Onarım"); // her bölüme 1000

        var (owner, _) = await ResidentAsync(admin, siteId, "Owner", unit1);
        var (tenant, _) = await ResidentAsync(admin, siteId, "Tenant", unit2);
        var (noUnit, _) = await ResidentAsync(admin, siteId, "Owner", null);

        var mine = (await owner.GetFromJsonAsync<JsonElement>("/api/ledger/mine", ApiFixture.Json)).EnumerateArray().ToList();
        var item = Assert.Single(mine);
        Assert.Equal(unit1, item.GetProperty("unit").GetProperty("unitId").GetGuid());
        Assert.Equal("Owner", item.GetProperty("relation").GetString());
        Assert.Equal(1000m, D(item.GetProperty("unit"), "balance"));
        Assert.Equal("Onarım", Assert.Single(item.GetProperty("openItems").EnumerateArray().ToList()).GetProperty("title").GetString());

        var tenantMine = Assert.Single((await tenant.GetFromJsonAsync<JsonElement>("/api/ledger/mine", ApiFixture.Json)).EnumerateArray().ToList());
        Assert.Equal(unit2, tenantMine.GetProperty("unit").GetProperty("unitId").GetGuid());
        Assert.Equal("Tenant", tenantMine.GetProperty("relation").GetString());

        Assert.Equal(0, (await noUnit.GetFromJsonAsync<JsonElement>("/api/ledger/mine", ApiFixture.Json)).GetArrayLength());

        // Sakinler ve personel site geneli mali özetleri göremez.
        var staff = await TestData.CreateMemberAsync(api, siteId, "Staff");
        foreach (var c in new[] { owner, staff })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/ledger/monthly")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/cash-entries/monthly")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync($"/api/ledger/units/{unit1}")).StatusCode);
        }
    }

    [Fact]
    public async Task Mine_and_monthly_are_isolated_between_sites()
    {
        var (siteA, blockA) = await TestData.CreateSiteWithBlockAsync(api);
        var adminA = await api.LoginAsAdminAsync(siteA);
        await TestData.CreateUnitAsync(adminA, blockA, "1");
        await AccrueAsync(adminA, 1000m, LastMonth, "A sitesi");

        var (siteB, _) = await TestData.CreateSiteWithBlockAsync(api);
        var adminB = await api.LoginAsAdminAsync(siteB);
        var (residentB, _) = await ResidentAsync(adminB, siteB, "Owner", null);
        var managerB = await TestData.CreateMemberAsync(api, siteB, "SiteManager");

        // B sitesinin üyeleri A sitesini seçemez.
        residentB.UseSite(siteA);
        Assert.Equal(HttpStatusCode.Forbidden, (await residentB.GetAsync("/api/ledger/mine")).StatusCode);
        managerB.UseSite(siteA);
        Assert.Equal(HttpStatusCode.Forbidden, (await managerB.GetAsync("/api/ledger/monthly")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await managerB.GetAsync("/api/cash-entries/monthly")).StatusCode);

        // Kendi sitelerinde A'nın tutarları görünmez.
        managerB.UseSite(siteB);
        var months = (await managerB.GetFromJsonAsync<JsonElement>("/api/ledger/monthly?months=2", ApiFixture.Json)).EnumerateArray();
        Assert.All(months, m => Assert.Equal(0m, D(m, "accrued")));
    }
}
