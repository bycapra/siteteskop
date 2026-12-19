using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Siteteskop.IntegrationTests.Infrastructure;

namespace Siteteskop.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class PaymentTests(ApiFixture api)
{
    /// <summary>Tek bölümlü site: tahakkukun tamamı o bölüme yazılır.</summary>
    private async Task<(Guid SiteId, Guid UnitId, HttpClient Admin)> SingleUnitSiteAsync()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var unitId = await TestData.CreateUnitAsync(admin, blockId, "1");
        return (siteId, unitId, admin);
    }

    private static async Task<Guid> AccrueAsync(HttpClient c, decimal amount, string accrualDate, string dueDate, string title = "Onarım")
    {
        var res = await c.PostAsJsonAsync("/api/accruals", new
        {
            kind = "Other", title, accrualDate, dueDate, method = "Equal", basis = "Total", amount,
        }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.ReadJsonAsync())[0].Id();
    }

    private static object Pay(Guid unitId, decimal amount, string date, bool waive = false) =>
        new { unitId, paymentDate = date, amount, method = "Cash", payerName = "Ali Veli", waiveLateFee = waive };

    private static decimal D(JsonElement e, string name) => e.GetProperty(name).GetDecimal();

    private static async Task<JsonElement> LedgerAsync(HttpClient c, Guid unitId)
    {
        var res = await c.GetAsync($"/api/ledger/units/{unitId}");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return await res.ReadJsonAsync();
    }

    [Fact]
    public async Task Payment_pays_late_fee_first_then_oldest_principal()
    {
        var (_, unitId, admin) = await SingleUnitSiteAsync();
        await AccrueAsync(admin, 1000m, "2026-01-01", "2026-01-10", "Ocak");
        await AccrueAsync(admin, 1000m, "2026-02-01", "2026-02-10", "Şubat");

        // 30 gün gecikme: 1000 × %5 = 50 TL tazminat. Şubat'ın vadesi henüz gelmedi.
        var preview = await admin.PostOkAsync("/api/payments/preview", Pay(unitId, 1100m, "2026-02-09"));
        Assert.Equal(50m, D(preview, "lateFeeDueBefore"));
        Assert.Equal(50m, D(preview, "lateFeeAmount"));
        Assert.Equal(1050m, D(preview, "principalAmount"));
        Assert.Equal(0m, D(preview, "advanceAmount"));
        Assert.Equal(950m, D(preview, "openPrincipalAfter"));
        var allocations = preview.GetProperty("allocations").EnumerateArray().ToList();
        Assert.Equal(["LateFee", "Principal", "Principal"], allocations.Select(a => a.GetProperty("kind").GetString()));
        Assert.Equal(["Ocak", "Ocak", "Şubat"], allocations.Select(a => a.GetProperty("title").GetString()));

        var created = await admin.PostOkAsync("/api/payments", Pay(unitId, 1100m, "2026-02-09"));
        var payment = created.GetProperty("payment");
        Assert.Equal(1, payment.GetProperty("receiptNo").GetInt32());
        Assert.Equal(50m, D(payment, "lateFeeAmount"));
        Assert.Equal("Active", payment.GetProperty("status").GetString());

        // Cari: 2000 tahakkuk + 50 tazminat - 1100 tahsilat = 950 borç
        var ledger = await LedgerAsync(admin, unitId);
        Assert.Equal(950m, D(ledger.GetProperty("unit"), "balance"));
        Assert.Equal(950m, D(ledger.GetProperty("unit"), "openPrincipal"));
        var entries = ledger.GetProperty("entries").EnumerateArray().ToList();
        Assert.Equal(["Accrual", "Accrual", "LateFee", "Payment"], entries.Select(e => e.GetProperty("type").GetString()));
        Assert.Equal(950m, D(entries[^1], "balance"));

        var second = await admin.PostOkAsync("/api/payments", Pay(unitId, 10m, "2026-02-09"));
        Assert.Equal(2, second.GetProperty("payment").GetProperty("receiptNo").GetInt32());
    }

    [Fact]
    public async Task Late_fee_is_prorated_by_remaining_principal_and_can_be_waived()
    {
        var (_, unitId, admin) = await SingleUnitSiteAsync();
        await AccrueAsync(admin, 1000m, "2026-01-01", "2026-01-10");

        // 2026-01-25'te 500 TL: önce 15 günlük tazminat (1000 × %5 × 15/30 = 25), kalan 475 anaparaya.
        var first = await admin.PostOkAsync("/api/payments", Pay(unitId, 500m, "2026-01-25"));
        Assert.Equal(25m, D(first.GetProperty("payment"), "lateFeeAmount"));

        // 2026-02-24'e kadar 525 TL anapara 30 gün daha gecikti: 26,25 TL tazminat; vazgeçilerek tümü anaparaya.
        var preview = await admin.PostOkAsync("/api/payments/preview", Pay(unitId, 525m, "2026-02-24", waive: true));
        Assert.Equal(26.25m, D(preview, "lateFeeDueBefore"));
        Assert.Equal(26.25m, D(preview, "waivedAmount"));
        Assert.Equal(0m, D(preview, "lateFeeAmount"));
        Assert.Equal(525m, D(preview, "principalAmount"));

        await admin.PostOkAsync("/api/payments", Pay(unitId, 525m, "2026-02-24", waive: true));
        var ledger = await LedgerAsync(admin, unitId);
        Assert.Equal(0m, D(ledger.GetProperty("unit"), "balance"));
        Assert.Equal(0m, D(ledger.GetProperty("unit"), "lateFeeDue"));
        Assert.Empty(ledger.GetProperty("openItems").EnumerateArray());
    }

    [Fact]
    public async Task Overpayment_becomes_advance_and_is_applied_to_new_accruals()
    {
        var (_, unitId, admin) = await SingleUnitSiteAsync();
        await AccrueAsync(admin, 1000m, "2026-01-01", "2026-01-10");

        var pay = await admin.PostOkAsync("/api/payments", Pay(unitId, 1500m, "2026-01-05"));
        Assert.Equal(500m, D(pay.GetProperty("payment"), "advanceAmount"));
        Assert.Equal(-500m, D((await LedgerAsync(admin, unitId)).GetProperty("unit"), "balance"));

        await AccrueAsync(admin, 800m, "2026-02-01", "2026-02-10");
        var ledger = await LedgerAsync(admin, unitId);
        Assert.Equal(300m, D(ledger.GetProperty("unit"), "balance"));
        Assert.Equal(300m, D(ledger.GetProperty("unit"), "openPrincipal"));
        Assert.Equal(0m, D(ledger.GetProperty("unit"), "advance"));

        var detail = await admin.GetFromJsonAsync<JsonElement>($"/api/payments/{pay.GetProperty("payment").Id()}", ApiFixture.Json);
        Assert.Equal(1500m, D(detail.GetProperty("payment"), "principalAmount"));
        Assert.Equal(0m, D(detail.GetProperty("payment"), "advanceAmount"));
        Assert.Equal(2, detail.GetProperty("allocations").GetArrayLength());
    }

    [Fact]
    public async Task Reversing_a_payment_reopens_debt_and_cannot_be_repeated()
    {
        var (_, unitId, admin) = await SingleUnitSiteAsync();
        await AccrueAsync(admin, 1000m, "2026-01-01", "2026-01-10");
        var pay = (await admin.PostOkAsync("/api/payments", Pay(unitId, 1000m, "2026-01-10"))).GetProperty("payment").Id();
        Assert.Equal(0m, D((await LedgerAsync(admin, unitId)).GetProperty("unit"), "balance"));

        var noReason = await admin.PostAsJsonAsync($"/api/payments/{pay}/reverse", new { reason = "" }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);

        var reversal = await admin.PostOkAsync($"/api/payments/{pay}/reverse", new { reason = "Karşılıksız çek" });
        Assert.Equal(-1000m, D(reversal.GetProperty("payment"), "amount"));
        Assert.Equal("Reversal", reversal.GetProperty("payment").GetProperty("status").GetString());

        var ledger = await LedgerAsync(admin, unitId);
        Assert.Equal(1000m, D(ledger.GetProperty("unit"), "balance"));
        Assert.True(D(ledger.GetProperty("unit"), "lateFeeDue") > 0); // vade 2026-01-10, bugün çok daha ileri

        var again = await admin.PostAsJsonAsync($"/api/payments/{pay}/reverse", new { reason = "x" }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        var ofReversal = await admin.PostAsJsonAsync($"/api/payments/{reversal.GetProperty("payment").Id()}/reverse", new { reason = "x" }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, ofReversal.StatusCode);

        var list = await admin.GetFromJsonAsync<JsonElement>("/api/payments?status=Reversed", ApiFixture.Json);
        Assert.Equal(1, list.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Reversing_a_paid_accrual_returns_the_money_to_advance()
    {
        var (_, unitId, admin) = await SingleUnitSiteAsync();
        var accrual = await AccrueAsync(admin, 1000m, "2026-01-01", "2026-01-10");
        await admin.PostOkAsync("/api/payments", Pay(unitId, 1000m, "2026-01-05"));

        await admin.PostOkAsync($"/api/accruals/{accrual}/reverse", new { reason = "Yanlış tutar" });
        var ledger = await LedgerAsync(admin, unitId);
        Assert.Equal(-1000m, D(ledger.GetProperty("unit"), "balance"));
        Assert.Equal(1000m, D(ledger.GetProperty("unit"), "advance"));

        // Doğru tutarlı yeni tahakkuk avanstan kapanır, artan avans kalır.
        await AccrueAsync(admin, 900m, "2026-01-01", "2026-01-10");
        ledger = await LedgerAsync(admin, unitId);
        Assert.Equal(-100m, D(ledger.GetProperty("unit"), "balance"));
        Assert.Equal(100m, D(ledger.GetProperty("unit"), "advance"));
    }

    [Fact]
    public async Task Concurrent_payments_get_unique_receipts_and_do_not_double_allocate()
    {
        var (_, unitId, admin) = await SingleUnitSiteAsync();
        await AccrueAsync(admin, 1000m, "2026-01-01", "2026-01-10");

        var results = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => admin.PostAsJsonAsync("/api/payments", Pay(unitId, 300m, "2026-01-05"), ApiFixture.Json)));
        Assert.All(results, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));

        var receipts = new List<int>();
        foreach (var r in results) receipts.Add((await r.ReadJsonAsync()).GetProperty("payment").GetProperty("receiptNo").GetInt32());
        Assert.Equal([1, 2, 3, 4, 5], receipts.Order());

        var unit = (await LedgerAsync(admin, unitId)).GetProperty("unit");
        Assert.Equal(-500m, D(unit, "balance"));
        Assert.Equal(0m, D(unit, "openPrincipal"));
        Assert.Equal(500m, D(unit, "advance"));
    }

    [Fact]
    public async Task Invalid_payments_are_rejected()
    {
        var (_, unitId, admin) = await SingleUnitSiteAsync();

        var future = await admin.PostAsJsonAsync("/api/payments", Pay(unitId, 100m, DateTime.UtcNow.AddDays(3).ToString("yyyy-MM-dd")), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);
        Assert.True((await future.ReadJsonAsync()).GetProperty("errors").TryGetProperty("paymentDate", out _));

        var zero = await admin.PostAsJsonAsync("/api/payments", Pay(unitId, 0m, "2026-01-05"), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, zero.StatusCode);

        var unknown = await admin.PostAsJsonAsync("/api/payments", Pay(Guid.NewGuid(), 10m, "2026-01-05"), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task Unit_with_payment_cannot_be_deleted()
    {
        var (_, unitId, admin) = await SingleUnitSiteAsync();
        await admin.PostOkAsync("/api/payments", Pay(unitId, 100m, "2026-01-05")); // yalnızca avans

        var res = await admin.DeleteAsync($"/api/units/{unitId}");
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task Only_finance_roles_can_use_payments_and_ledger()
    {
        var (siteId, unitId, admin) = await SingleUnitSiteAsync();
        await admin.PostOkAsync("/api/payments", Pay(unitId, 100m, "2026-01-05"));

        var owner = await TestData.CreateMemberAsync(api, siteId, "Owner");
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/payments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/ledger/units")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await owner.PostAsJsonAsync("/api/payments", Pay(unitId, 10m, "2026-01-05"), ApiFixture.Json)).StatusCode);

        var accountant = await TestData.CreateMemberAsync(api, siteId, "Accountant");
        var list = await accountant.GetFromJsonAsync<JsonElement>("/api/ledger/units?onlyDebtors=false", ApiFixture.Json);
        Assert.Equal(1, list.GetProperty("totalCount").GetInt32());
        var summary = await accountant.GetFromJsonAsync<JsonElement>("/api/ledger/summary", ApiFixture.Json);
        Assert.Equal(100m, D(summary, "advance"));
    }

    [Fact]
    public async Task Payments_and_ledgers_are_isolated_between_sites()
    {
        var (_, unitA, adminA) = await SingleUnitSiteAsync();
        var paymentA = (await adminA.PostOkAsync("/api/payments", Pay(unitA, 100m, "2026-01-05"))).GetProperty("payment").Id();

        var (siteB, _, _) = await SingleUnitSiteAsync();
        var managerB = await TestData.CreateMemberAsync(api, siteB, "SiteManager");

        Assert.Equal(HttpStatusCode.NotFound, (await managerB.GetAsync($"/api/payments/{paymentA}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await managerB.GetAsync($"/api/ledger/units/{unitA}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await managerB.PostAsJsonAsync($"/api/payments/{paymentA}/reverse", new { reason = "x" }, ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await managerB.PostAsJsonAsync("/api/payments", Pay(unitA, 10m, "2026-01-05"), ApiFixture.Json)).StatusCode);

        var listB = await managerB.GetFromJsonAsync<JsonElement>("/api/payments", ApiFixture.Json);
        Assert.Equal(0, listB.GetProperty("totalCount").GetInt32());

        // Site seçmeden: finans politikası reddeder
        var noSite = await api.LoginAsAdminAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await noSite.GetAsync("/api/payments")).StatusCode);
    }
}
