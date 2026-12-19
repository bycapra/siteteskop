using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Siteteskop.IntegrationTests.Infrastructure;

namespace Siteteskop.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class TreasuryTests(ApiFixture api)
{
    private const string ValidIban = "TR330006100519786457841326";

    private async Task<(Guid SiteId, Guid UnitId, HttpClient Admin)> SiteAsync()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var unitId = await TestData.CreateUnitAsync(admin, blockId, "1");
        return (siteId, unitId, admin);
    }

    private static async Task<List<JsonElement>> AccountsAsync(HttpClient c) =>
        (await c.GetFromJsonAsync<JsonElement>("/api/cash-accounts", ApiFixture.Json)).EnumerateArray().ToList();

    private static async Task<JsonElement> AccountAsync(HttpClient c, Guid id) =>
        await c.GetFromJsonAsync<JsonElement>($"/api/cash-accounts/{id}", ApiFixture.Json);

    private static async Task<Guid> CategoryAsync(HttpClient c, string kind, string? name = null)
    {
        var list = await c.GetFromJsonAsync<JsonElement>($"/api/cash-categories?kind={kind}", ApiFixture.Json);
        return list.EnumerateArray().First(x => name == null || x.GetProperty("name").GetString() == name).Id();
    }

    private static object Entry(string kind, Guid accountId, Guid categoryId, decimal amount, string date = "2026-03-01") =>
        new { kind, date, accountId, categoryId, amount, description = "Test kaydı", counterparty = "ABC Ltd.", documentNo = "F-1" };

    private static decimal D(JsonElement e, string name) => e.GetProperty(name).GetDecimal();

    [Fact]
    public async Task Default_cash_account_and_categories_are_created_on_first_use()
    {
        var (_, _, admin) = await SiteAsync();

        var accounts = await AccountsAsync(admin);
        var kasa = Assert.Single(accounts);
        Assert.Equal("Kasa", kasa.GetProperty("name").GetString());
        Assert.True(kasa.GetProperty("isDefault").GetBoolean());
        Assert.Equal(0m, D(kasa, "balance"));

        // İkinci çağrı tekrar oluşturmaz
        Assert.Single(await AccountsAsync(admin));

        var expense = await admin.GetFromJsonAsync<JsonElement>("/api/cash-categories?kind=Expense", ApiFixture.Json);
        Assert.Contains(expense.EnumerateArray(), c => c.GetProperty("name").GetString() == "Elektrik");
        var income = await admin.GetFromJsonAsync<JsonElement>("/api/cash-categories?kind=Income", ApiFixture.Json);
        Assert.Contains(income.EnumerateArray(), c => c.GetProperty("name").GetString() == "Mevduat faizi");
    }

    [Fact]
    public async Task Balances_combine_payments_income_and_expenses()
    {
        var (_, unitId, admin) = await SiteAsync();

        // Hesap verilmeyen tahsilat varsayılan Kasa'ya girer
        var pay = await admin.PostOkAsync("/api/payments", new { unitId, paymentDate = "2026-03-01", amount = 1000m, method = "Cash" });
        Assert.Equal("Kasa", pay.GetProperty("payment").GetProperty("accountName").GetString());
        var kasaId = pay.GetProperty("payment").Id("accountId");

        var bank = await admin.PostOkAsync("/api/cash-accounts", new { name = "Ziraat", type = "Bank", bankName = "Ziraat Bankası", iban = "TR33 0006 1005 1978 6457 8413 26" });
        Assert.Equal(ValidIban, bank.GetProperty("iban").GetString());
        await admin.PostOkAsync("/api/payments", new { unitId, paymentDate = "2026-03-02", amount = 500m, method = "BankTransfer", accountId = bank.Id() });

        var electricity = await CategoryAsync(admin, "Expense", "Elektrik");
        var interest = await CategoryAsync(admin, "Income", "Mevduat faizi");
        var expense = await admin.PostOkAsync("/api/cash-entries", Entry("Expense", kasaId, electricity, 300m));
        Assert.Equal("Elektrik", expense.GetProperty("categoryName").GetString());
        await admin.PostOkAsync("/api/cash-entries", Entry("Income", bank.Id(), interest, 25.5m));

        var kasa = await AccountAsync(admin, kasaId);
        Assert.Equal(700m, D(kasa, "balance"));
        Assert.Equal(1000m, D(kasa, "paymentsTotal"));
        Assert.Equal(300m, D(kasa, "expenseTotal"));
        Assert.Equal(525.5m, D(await AccountAsync(admin, bank.Id()), "balance"));

        // Gider iptali: ters kayıt bakiyeyi geri getirir, tekrar iptal edilemez
        var reversal = await admin.PostOkAsync($"/api/cash-entries/{expense.Id()}/reverse", new { reason = "Yanlış hesap" });
        Assert.Equal(-300m, D(reversal, "amount"));
        Assert.Equal("Reversal", reversal.GetProperty("status").GetString());
        Assert.Equal(1000m, D(await AccountAsync(admin, kasaId), "balance"));
        var again = await admin.PostAsJsonAsync($"/api/cash-entries/{expense.Id()}/reverse", new { reason = "x" }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        var list = await admin.GetFromJsonAsync<JsonElement>("/api/cash-entries", ApiFixture.Json);
        Assert.Equal(3, list.GetProperty("totalCount").GetInt32());
        Assert.Equal(25.5m, D(list.GetProperty("totals"), "income"));
        Assert.Equal(0m, D(list.GetProperty("totals"), "expense"));

        var bankPayments = await admin.GetFromJsonAsync<JsonElement>($"/api/payments?accountId={bank.Id()}", ApiFixture.Json);
        Assert.Equal(1, bankPayments.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Invalid_entries_are_rejected()
    {
        var (_, unitId, admin) = await SiteAsync();
        var kasaId = (await AccountsAsync(admin))[0].Id();
        var electricity = await CategoryAsync(admin, "Expense", "Elektrik");
        var interest = await CategoryAsync(admin, "Income", "Mevduat faizi");

        async Task<JsonElement> Bad(object body, HttpStatusCode code = HttpStatusCode.BadRequest)
        {
            var res = await admin.PostAsJsonAsync("/api/cash-entries", body, ApiFixture.Json);
            Assert.Equal(code, res.StatusCode);
            return await res.ReadJsonAsync();
        }

        var wrongKind = await Bad(Entry("Expense", kasaId, interest, 10m));
        Assert.True(wrongKind.GetProperty("errors").TryGetProperty("categoryId", out _));
        var future = await Bad(Entry("Expense", kasaId, electricity, 10m, DateTime.UtcNow.AddDays(3).ToString("yyyy-MM-dd")));
        Assert.True(future.GetProperty("errors").TryGetProperty("date", out _));
        await Bad(Entry("Expense", kasaId, electricity, 0m));
        await Bad(new { kind = "Expense", date = "2026-03-01", accountId = kasaId, categoryId = electricity, amount = 10m, description = "" });

        // Pasif hesap ve kategori kullanılamaz
        var old = await admin.PostOkAsync("/api/cash-accounts", new { name = "Eski kasa", type = "Cash", isActive = false });
        var inactiveAccount = await Bad(Entry("Expense", old.Id(), electricity, 10m));
        Assert.True(inactiveAccount.GetProperty("errors").TryGetProperty("accountId", out _));
        var payToInactive = await admin.PostAsJsonAsync("/api/payments",
            new { unitId, paymentDate = "2026-03-01", amount = 10m, method = "Cash", accountId = old.Id() }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, payToInactive.StatusCode);

        var category = await admin.PostOkAsync("/api/cash-categories", new { kind = "Expense", name = "Eski", isActive = false });
        await Bad(Entry("Expense", kasaId, category.Id(), 10m));
    }

    [Fact]
    public async Task Account_rules_default_uniqueness_and_deletion()
    {
        var (_, _, admin) = await SiteAsync();
        var kasa = (await AccountsAsync(admin))[0];

        var dup = await admin.PostAsJsonAsync("/api/cash-accounts", new { name = "kasa", type = "Cash" }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        var badIban = await admin.PostAsJsonAsync("/api/cash-accounts", new { name = "B", type = "Bank", iban = "TR000000000000000000000000" }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, badIban.StatusCode);

        // Varsayılan pasife alınamaz / silinemez / varsayılanlıktan çıkarılamaz
        var deactivate = await admin.PutAsJsonAsync($"/api/cash-accounts/{kasa.Id()}", new { name = "Kasa", type = "Cash", isActive = false }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, deactivate.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/cash-accounts/{kasa.Id()}")).StatusCode);

        // Yeni varsayılan: eskisi düşer
        var bank = await admin.PostOkAsync("/api/cash-accounts", new { name = "Banka", type = "Bank", isDefault = true });
        var accounts = await AccountsAsync(admin);
        Assert.Single(accounts, a => a.GetProperty("isDefault").GetBoolean());
        Assert.True(accounts.Single(a => a.Id() == bank.Id()).GetProperty("isDefault").GetBoolean());

        // Kullanılmamış hesap silinir; hareketi olan silinemez
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/cash-accounts/{kasa.Id()}")).StatusCode);
        var other = await admin.PostOkAsync("/api/cash-accounts", new { name = "Kasa 2", type = "Cash" });
        await admin.PostOkAsync("/api/cash-entries", Entry("Income", other.Id(), await CategoryAsync(admin, "Income"), 5m));
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/cash-accounts/{other.Id()}")).StatusCode);
    }

    [Fact]
    public async Task Category_rules()
    {
        var (_, _, admin) = await SiteAsync();
        var kasaId = (await AccountsAsync(admin))[0].Id();

        var created = await admin.PostOkAsync("/api/cash-categories", new { kind = "Expense", name = "Havuz" });
        var dup = await admin.PostAsJsonAsync("/api/cash-categories", new { kind = "Expense", name = "havuz" }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);

        await admin.PostOkAsync("/api/cash-entries", Entry("Expense", kasaId, created.Id(), 10m));
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/cash-categories/{created.Id()}")).StatusCode);
        var kindChange = await admin.PutAsJsonAsync($"/api/cash-categories/{created.Id()}", new { kind = "Income", name = "Havuz" }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, kindChange.StatusCode);

        var unused = await admin.PostOkAsync("/api/cash-categories", new { kind = "Income", name = "Bağış" });
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/cash-categories/{unused.Id()}")).StatusCode);
    }

    [Fact]
    public async Task Only_finance_roles_can_use_treasury()
    {
        var (siteId, _, _) = await SiteAsync();
        var owner = await TestData.CreateMemberAsync(api, siteId, "Owner");
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/cash-accounts")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/cash-entries")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/cash-categories")).StatusCode);

        var staff = await TestData.CreateMemberAsync(api, siteId, "Staff");
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync("/api/cash-accounts")).StatusCode);

        var accountant = await TestData.CreateMemberAsync(api, siteId, "Accountant");
        var accounts = await AccountsAsync(accountant);
        await accountant.PostOkAsync("/api/cash-entries", Entry("Expense", accounts[0].Id(), await CategoryAsync(accountant, "Expense"), 10m));
    }

    [Fact]
    public async Task Treasury_data_is_isolated_between_sites()
    {
        var (_, _, adminA) = await SiteAsync();
        var accountA = (await AccountsAsync(adminA))[0].Id();
        var categoryA = await CategoryAsync(adminA, "Expense");
        var entryA = await adminA.PostOkAsync("/api/cash-entries", Entry("Expense", accountA, categoryA, 10m));

        var (siteB, unitB, _) = await SiteAsync();
        var managerB = await TestData.CreateMemberAsync(api, siteB, "SiteManager");
        var accountB = (await AccountsAsync(managerB)).Single();
        Assert.NotEqual(accountA, accountB.Id());

        Assert.Equal(HttpStatusCode.NotFound, (await managerB.GetAsync($"/api/cash-accounts/{accountA}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await managerB.GetAsync($"/api/cash-entries/{entryA.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await managerB.PutAsJsonAsync($"/api/cash-accounts/{accountA}", new { name = "X", type = "Cash" }, ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await managerB.DeleteAsync($"/api/cash-categories/{categoryA}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await managerB.PostAsJsonAsync($"/api/cash-entries/{entryA.Id()}/reverse", new { reason = "x" }, ApiFixture.Json)).StatusCode);

        // A'nın hesabı / kategorisi B'de kullanılamaz
        var categoryB = await CategoryAsync(managerB, "Expense");
        var foreignAccount = await managerB.PostAsJsonAsync("/api/cash-entries", Entry("Expense", accountA, categoryB, 10m), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, foreignAccount.StatusCode);
        var foreignCategory = await managerB.PostAsJsonAsync("/api/cash-entries", Entry("Expense", accountB.Id(), categoryA, 10m), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, foreignCategory.StatusCode);
        var foreignPayment = await managerB.PostAsJsonAsync("/api/payments",
            new { unitId = unitB, paymentDate = "2026-03-01", amount = 10m, method = "Cash", accountId = accountA }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, foreignPayment.StatusCode);

        var listB = await managerB.GetFromJsonAsync<JsonElement>("/api/cash-entries", ApiFixture.Json);
        Assert.Equal(0, listB.GetProperty("totalCount").GetInt32());
    }
}
