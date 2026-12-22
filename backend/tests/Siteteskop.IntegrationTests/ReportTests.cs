using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Siteteskop.IntegrationTests.Infrastructure;

namespace Siteteskop.IntegrationTests;

/// <summary>Raporlar: borçlu listesi, ekstre, tahsilat dökümü, gelir-gider tablosu (PDF/Excel).</summary>
[Collection(ApiCollection.Name)]
public sealed class ReportTests(ApiFixture api)
{
    // Sunucunun "bugün"ü Türkiye saatine (UTC+3) göredir.
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
    private const string Xlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd");
    private static decimal D(JsonElement e, string name) => e.GetProperty(name).GetDecimal();

    private static async Task<Guid> AccrueAsync(HttpClient c, decimal amount, DateOnly accrualDate, string title, Guid? unitId = null)
    {
        var res = await c.PostAsJsonAsync("/api/accruals", new
        {
            kind = "Other", title, accrualDate = Iso(accrualDate), dueDate = Iso(accrualDate.AddDays(9)),
            method = "Equal", basis = "Total", amount,
        }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.ReadJsonAsync())[0].Id();
    }

    private static Task<JsonElement> PayAsync(HttpClient c, Guid unitId, decimal amount, DateOnly date, Guid? accountId = null) =>
        c.PostOkAsync("/api/payments", new { unitId, paymentDate = Iso(date), amount, method = "Cash", accountId });

    private async Task<(HttpClient Client, Guid UserId)> ResidentAsync(
        HttpClient admin, Guid siteId, string role, Guid? unitId, string? fullName = null, DateOnly? moveInDate = null)
    {
        var email = $"res-{Guid.NewGuid():N}@test.local";
        const string password = "Parola1234";
        var m = await admin.PostOkAsync("/api/members", new { email, role, fullName = fullName ?? $"Sakin {role}", password });
        var userId = m.Id("userId");
        if (unitId is { } u)
            await admin.PostOkAsync("/api/residents", new
            {
                unitId = u, userId, type = role, moveInDate = moveInDate is { } d ? Iso(d) : null,
            });
        return (await api.LoginAsync(email, password, siteId), userId);
    }

    /// <summary>Excel'deki tablo: başlığı <paramref name="firstHeader"/> ile başlayan satırın altındaki, boş satıra kadar olan satırlar.</summary>
    private static List<List<XLCellValue>> ReadTable(byte[] xlsx, string firstHeader)
    {
        using var wb = new XLWorkbook(new MemoryStream(xlsx));
        var ws = wb.Worksheets.First();
        var header = ws.CellsUsed().First(c => c.GetString() == firstHeader);
        var col = header.Address.ColumnNumber;
        var width = 0;
        while (!ws.Cell(header.Address.RowNumber, col + width).IsEmpty()) width++;

        var rows = new List<List<XLCellValue>>();
        for (var r = header.Address.RowNumber + 1; !ws.Cell(r, col).IsEmpty(); r++)
            rows.Add(Enumerable.Range(0, width).Select(i => ws.Cell(r, col + i).Value).ToList());
        return rows;
    }

    /// <summary>Excel'de "etiket | değer" satırının değeri.</summary>
    private static string KeyValue(byte[] xlsx, string label)
    {
        using var wb = new XLWorkbook(new MemoryStream(xlsx));
        var cell = wb.Worksheets.First().CellsUsed().First(c => c.GetString() == label);
        return cell.CellRight().GetString();
    }

    private static decimal Num(XLCellValue v) => (decimal)v.GetNumber();

    private static async Task<byte[]> GetFileAsync(HttpClient c, string url, string contentType)
    {
        var res = await c.GetAsync(url);
        Assert.True(res.StatusCode == HttpStatusCode.OK, $"{url} → {(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        Assert.Equal(contentType, res.Content.Headers.ContentType?.MediaType);
        return await res.Content.ReadAsByteArrayAsync();
    }

    private static void AssertPdf(byte[] bytes) => Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));

    // ---------- Borçlu listesi ----------

    [Fact]
    public async Task Debtors_xlsx_matches_ledger_screen()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api, $"Rapor Ğüşİ Sitesi {Guid.NewGuid():N}"[..24]);
        var admin = await api.LoginAsAdminAsync(siteId);
        var u1 = await TestData.CreateUnitAsync(admin, blockId, "1");
        var u2 = await TestData.CreateUnitAsync(admin, blockId, "2");
        await TestData.CreateUnitAsync(admin, blockId, "3");
        await AccrueAsync(admin, 1000m, Today.AddDays(-40), "Aidat");
        await PayAsync(admin, u1, 400m, Today);
        await ResidentAsync(admin, siteId, "Owner", u2, "Sakin Owner");

        var res = await admin.GetAsync("/api/reports/debtors?format=xlsx");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(Xlsx, res.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("borclu-listesi-rapor-gusi-sitesi-", res.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.StartsWith("borclu-listesi-rapor-gusi-sitesi-", res.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var bytes = await res.Content.ReadAsByteArrayAsync();

        var screen = (await (await admin.GetAsync("/api/ledger/units?onlyDebtors=true&sort=debt")).ReadJsonAsync())
            .GetProperty("items").EnumerateArray().ToList();
        var rows = ReadTable(bytes, "Blok");
        var data = rows.Where(r => !r[0].ToString().StartsWith("Toplam")).ToList();
        Assert.Equal(2, screen.Count);
        Assert.Equal(screen.Count, data.Count);
        for (var i = 0; i < screen.Count; i++)
        {
            Assert.Equal(screen[i].GetProperty("unitNumber").GetString(), data[i][1].ToString());
            Assert.Equal(D(screen[i], "balance") + D(screen[i], "lateFeeDue"), Num(data[i][6]), 2);
        }
        var owner = data.Single(r => r[1].ToString() == "2");
        Assert.Contains("Sakin Owner (malik)", owner[2].ToString());
        var total = rows.Single(r => r[0].ToString().StartsWith("Toplam"));
        Assert.Equal(data.Sum(r => Num(r[6])), Num(total[6]), 2);
    }

    [Fact]
    public async Task Debtors_pdf_is_default_and_works_with_no_debtors()
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        AssertPdf(await GetFileAsync(admin, "/api/reports/debtors", "application/pdf"));
    }

    [Fact]
    public async Task Reports_reject_bad_format()
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var res = await admin.GetAsync("/api/reports/debtors?format=docx");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.True((await res.ReadJsonAsync()).GetProperty("errors").TryGetProperty("format", out _));
    }

    [Fact]
    public async Task Debtors_require_finance_role()
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        foreach (var role in new[] { "Staff", "Owner", "Tenant" })
        {
            var c = await TestData.CreateMemberAsync(api, siteId, role);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/reports/debtors")).StatusCode);
        }
        var accountant = await TestData.CreateMemberAsync(api, siteId, "Accountant");
        Assert.Equal(HttpStatusCode.OK, (await accountant.GetAsync("/api/reports/debtors")).StatusCode);
    }

    [Fact]
    public async Task Debtors_isolated_per_site()
    {
        var (siteA, _) = await TestData.CreateSiteWithBlockAsync(api);
        var (siteB, _) = await TestData.CreateSiteWithBlockAsync(api);
        var accountant = await TestData.CreateMemberAsync(api, siteA, "Accountant");
        accountant.UseSite(siteB);
        Assert.Equal(HttpStatusCode.Forbidden, (await accountant.GetAsync("/api/reports/debtors")).StatusCode);
    }
    [Fact]
    public async Task Debtors_with_block_of_other_site_is_404()
    {
        var (siteA, _) = await TestData.CreateSiteWithBlockAsync(api);
        var (_, blockB) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteA);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/reports/debtors?blockId={blockB}")).StatusCode);
    }
    // ---------- Bölüm hesap ekstresi ----------

    private async Task<(Guid SiteId, HttpClient Admin, Guid UnitId)> SingleUnitSiteAsync()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        return (siteId, admin, await TestData.CreateUnitAsync(admin, blockId, "1"));
    }

    private static string Money(decimal v) => v.ToString("N2", System.Globalization.CultureInfo.GetCultureInfo("tr-TR")) + " ₺";
    private static string Tr(DateOnly d) => d.ToString("dd.MM.yyyy");

    [Fact]
    public async Task Statement_opening_plus_period_equals_closing()
    {
        var (_, admin, unitId) = await SingleUnitSiteAsync();
        var from = Today.AddDays(-30);
        await AccrueAsync(admin, 500m, Today.AddDays(-100), "Eski aidat");
        await PayAsync(admin, unitId, 200m, Today.AddDays(-95));
        await AccrueAsync(admin, 300m, Today.AddDays(-20), "Yeni aidat");
        await PayAsync(admin, unitId, 100m, Today.AddDays(-10));
        var wrong = await PayAsync(admin, unitId, 50m, Today.AddDays(-5));
        await admin.PostOkAsync($"/api/payments/{wrong.GetProperty("payment").Id()}/reverse", new { reason = "Hatalı" });

        var bytes = await GetFileAsync(admin,
            $"/api/reports/unit-statement/{unitId}?from={Iso(from)}&to={Iso(Today)}&format=xlsx", Xlsx);
        var screen = await (await admin.GetAsync($"/api/ledger/units/{unitId}")).ReadJsonAsync();

        Assert.Equal(Money(300m), KeyValue(bytes, "Devreden bakiye"));
        var moves = ReadTable(bytes, "Tarih");
        Assert.NotEmpty(moves);
        Assert.All(moves, m => Assert.True(DateOnly.FromDateTime(m[0].GetDateTime()) >= from));
        Assert.Contains(moves, m => m[1].ToString().StartsWith("İptal:"));
        Assert.Equal(D(screen.GetProperty("unit"), "balance"), Num(moves[^1][4]), 2);
        Assert.Equal(Money(D(screen.GetProperty("unit"), "balance")), KeyValue(bytes, "Dönem sonu bakiye"));
        Assert.Equal(screen.GetProperty("openItems").GetArrayLength(), ReadTable(bytes, "Kalem").Count);
    }

    [Fact]
    public async Task Statement_validates_period()
    {
        var (_, admin, unitId) = await SingleUnitSiteAsync();
        var url = $"/api/reports/unit-statement/{unitId}";
        async Task Bad(string query, string field)
        {
            var res = await admin.GetAsync(url + query);
            Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
            Assert.True((await res.ReadJsonAsync()).GetProperty("errors").TryGetProperty(field, out _), query);
        }
        await Bad($"?to={Iso(Today)}", "from");
        await Bad($"?from={Iso(Today)}", "to");
        await Bad($"?from={Iso(Today)}&to={Iso(Today.AddDays(-1))}", "to");
        await Bad($"?from={Iso(Today)}&to={Iso(Today.AddDays(1))}", "to");
        await Bad($"?from={Iso(Today.AddYears(-5).AddDays(-1))}&to={Iso(Today)}", "from");
        Assert.Equal(HttpStatusCode.OK,
            (await admin.GetAsync($"{url}?from={Iso(Today.AddYears(-5))}&to={Iso(Today)}")).StatusCode);
    }

    [Fact]
    public async Task Statement_of_other_site_unit_is_404()
    {
        var (_, _, otherUnit) = await SingleUnitSiteAsync();
        var (siteA, _) = await TestData.CreateSiteWithBlockAsync(api);
        var accountant = await TestData.CreateMemberAsync(api, siteA, "Accountant");
        var res = await accountant.GetAsync($"/api/reports/unit-statement/{otherUnit}?from={Iso(Today.AddDays(-30))}&to={Iso(Today)}");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task Statement_of_unit_without_movements_renders()
    {
        var (_, admin, unitId) = await SingleUnitSiteAsync();
        AssertPdf(await GetFileAsync(admin,
            $"/api/reports/unit-statement/{unitId}?from={Iso(Today.AddDays(-30))}&to={Iso(Today)}", "application/pdf"));
    }

    [Fact]
    public async Task My_statement_starts_at_move_in()
    {
        var (siteId, admin, unitId) = await SingleUnitSiteAsync();
        await AccrueAsync(admin, 400m, Today.AddDays(-50), "Eski sakin dönemi");
        await PayAsync(admin, unitId, 100m, Today.AddDays(-45));
        var (tenant, _) = await ResidentAsync(admin, siteId, "Tenant", unitId, moveInDate: Today.AddDays(-10));
        await AccrueAsync(admin, 200m, Today.AddDays(-5), "Yeni dönem");

        var bytes = await GetFileAsync(tenant,
            $"/api/reports/my-statement/{unitId}?from={Iso(Today.AddDays(-60))}&to={Iso(Today)}&format=xlsx", Xlsx);

        Assert.Equal(Money(300m), KeyValue(bytes, "Devreden bakiye"));
        var moves = ReadTable(bytes, "Tarih");
        Assert.Single(moves);
        Assert.Equal("Yeni dönem", moves[0][1].ToString());
        using var wb = new XLWorkbook(new MemoryStream(bytes));
        Assert.Contains(wb.Worksheets.First().CellsUsed(), c => c.GetString().StartsWith(Tr(Today.AddDays(-10)) + " – "));
    }

    [Fact]
    public async Task My_statement_hides_co_residents_names()
    {
        var (siteId, admin, unitId) = await SingleUnitSiteAsync();
        var (owner, _) = await ResidentAsync(admin, siteId, "Owner", unitId, fullName: "Malik Ayşe");
        var (tenant, _) = await ResidentAsync(admin, siteId, "Tenant", unitId, fullName: "Kiracı Mehmet");
        var period = $"?from={Iso(Today.AddDays(-30))}&to={Iso(Today)}&format=xlsx";

        var mine = await GetFileAsync(tenant, $"/api/reports/my-statement/{unitId}{period}", Xlsx);
        Assert.Equal("Kiracı Mehmet (kiracı)", KeyValue(mine, "Sakin(ler)"));
        var ownerFile = await GetFileAsync(owner, $"/api/reports/my-statement/{unitId}{period}", Xlsx);
        Assert.Equal("Malik Ayşe (malik)", KeyValue(ownerFile, "Sakin(ler)"));

        var finance = await GetFileAsync(admin, $"/api/reports/unit-statement/{unitId}{period}", Xlsx);
        Assert.Equal("Malik Ayşe (malik), Kiracı Mehmet (kiracı)", KeyValue(finance, "Sakin(ler)"));
        using var wb = new XLWorkbook(new MemoryStream(finance));
        Assert.Equal(0, wb.Worksheets.First().SheetView.SplitRow); // iki tablolu belgede satır dondurulmaz
    }

    [Fact]
    public async Task My_statement_only_for_own_current_unit()
    {
        var (siteId, blockId) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var mine = await TestData.CreateUnitAsync(admin, blockId, "1");
        var other = await TestData.CreateUnitAsync(admin, blockId, "2");
        var (owner, _) = await ResidentAsync(admin, siteId, "Owner", mine);
        var period = $"?from={Iso(Today.AddDays(-30))}&to={Iso(Today)}";

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/reports/my-statement/{mine}{period}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/reports/my-statement/{other}{period}")).StatusCode);

        var (moved, movedId) = await ResidentAsync(admin, siteId, "Tenant", null);
        await admin.PostOkAsync("/api/residents", new
        {
            unitId = other, userId = movedId, type = "Tenant",
            moveInDate = Iso(Today.AddDays(-60)), moveOutDate = Iso(Today.AddDays(-1)),
        });
        Assert.Equal(HttpStatusCode.NotFound, (await moved.GetAsync($"/api/reports/my-statement/{other}{period}")).StatusCode);

        var staff = await TestData.CreateMemberAsync(api, siteId, "Staff");
        Assert.Equal(HttpStatusCode.NotFound, (await staff.GetAsync($"/api/reports/my-statement/{mine}{period}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync($"/api/reports/unit-statement/{mine}{period}")).StatusCode);
    }

    [Fact]
    public async Task My_statement_rejects_period_before_move_in()
    {
        var (siteId, admin, unitId) = await SingleUnitSiteAsync();
        var (tenant, _) = await ResidentAsync(admin, siteId, "Tenant", unitId, moveInDate: Today.AddDays(-5));
        var res = await tenant.GetAsync(
            $"/api/reports/my-statement/{unitId}?from={Iso(Today.AddDays(-30))}&to={Iso(Today.AddDays(-6))}");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var errors = (await res.ReadJsonAsync()).GetProperty("errors");
        Assert.Equal("Seçilen dönemde bu bölümde oturmuyordunuz.", errors.GetProperty("from")[0].GetString());
    }
    // ---------- Tahsilat dökümü ----------

    [Fact]
    public async Task Collections_list_net_total_and_marks_reversals()
    {
        var (_, admin, unitId) = await SingleUnitSiteAsync();
        var from = Today.AddDays(-20);
        await AccrueAsync(admin, 1000m, Today.AddDays(-30), "Aidat");
        await PayAsync(admin, unitId, 10m, Today.AddDays(-25));
        await PayAsync(admin, unitId, 100m, Today.AddDays(-15));
        var wrong = await PayAsync(admin, unitId, 250m, Today.AddDays(-10));
        await PayAsync(admin, unitId, 75m, Today.AddDays(-5));
        await admin.PostOkAsync($"/api/payments/{wrong.GetProperty("payment").Id()}/reverse", new { reason = "Hatalı" });

        var bytes = await GetFileAsync(admin, $"/api/reports/collections?from={Iso(from)}&to={Iso(Today)}&format=xlsx", Xlsx);
        var rows = ReadTable(bytes, "Makbuz no");
        var data = rows.Where(r => !r[0].ToString().StartsWith("Toplam")).ToList();
        Assert.Equal(4, data.Count);
        Assert.Contains(data, r => r[6].ToString() == "İptal edildi" && Num(r[7]) == 250m);
        Assert.Contains(data, r => r[6].ToString() == "İptal kaydı" && Num(r[7]) == -250m);
        Assert.Equal(2, data.Count(r => r[6].ToString() == "Geçerli"));
        var dates = data.Select(r => r[1].GetDateTime()).ToList();
        Assert.Equal(dates.Order().ToList(), dates);   // eskiden yeniye

        var screen = (await (await admin.GetAsync($"/api/payments?from={Iso(from)}&to={Iso(Today)}&pageSize=200")).ReadJsonAsync())
            .GetProperty("items").EnumerateArray().Sum(p => D(p, "amount"));
        var total = rows.Single(r => r[0].ToString().StartsWith("Toplam"));
        Assert.Equal(175m, Num(total[7]));
        Assert.Equal(screen, Num(total[7]));
    }

    [Fact]
    public async Task Collections_filter_by_account()
    {
        var (_, admin, unitId) = await SingleUnitSiteAsync();
        await AccrueAsync(admin, 1000m, Today.AddDays(-30), "Aidat");
        await PayAsync(admin, unitId, 100m, Today.AddDays(-2));
        var bank = await admin.PostOkAsync("/api/cash-accounts", new { name = "Banka", type = "Bank" });
        await PayAsync(admin, unitId, 60m, Today.AddDays(-1), bank.Id());

        var bytes = await GetFileAsync(admin,
            $"/api/reports/collections?from={Iso(Today.AddDays(-10))}&to={Iso(Today)}&accountId={bank.Id()}&format=xlsx", Xlsx);
        var data = ReadTable(bytes, "Makbuz no").Where(r => !r[0].ToString().StartsWith("Toplam")).ToList();
        Assert.Single(data);
        Assert.Equal(60m, Num(data[0][7]));
        Assert.Equal("Banka", data[0][5].ToString());
    }

    [Fact]
    public async Task Collections_name_the_account_even_without_rows_and_reject_unknown_account()
    {
        var (_, admin, _) = await SingleUnitSiteAsync();
        var bank = (await admin.PostOkAsync("/api/cash-accounts", new { name = "Banka", type = "Bank" })).Id();
        var period = $"from={Iso(Today.AddDays(-10))}&to={Iso(Today)}";

        var bytes = await GetFileAsync(admin, $"/api/reports/collections?{period}&accountId={bank}&format=xlsx", Xlsx);
        Assert.Equal("Banka", KeyValue(bytes, "Hesap"));

        var (_, otherAdmin, _) = await SingleUnitSiteAsync();
        var foreign = (await otherAdmin.PostOkAsync("/api/cash-accounts", new { name = "Yabancı", type = "Bank" })).Id();
        Assert.Equal(HttpStatusCode.NotFound,
            (await admin.GetAsync($"/api/reports/collections?{period}&accountId={foreign}")).StatusCode);
    }

    [Fact]
    public async Task Collections_require_finance_and_valid_period()
    {
        var (siteId, admin, _) = await SingleUnitSiteAsync();
        var owner = await TestData.CreateMemberAsync(api, siteId, "Owner");
        var period = $"?from={Iso(Today.AddDays(-10))}&to={Iso(Today)}";
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/reports/collections" + period)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.GetAsync($"/api/reports/collections?from={Iso(Today)}&to={Iso(Today.AddDays(-1))}")).StatusCode);
        AssertPdf(await GetFileAsync(admin, "/api/reports/collections" + period, "application/pdf"));
    }
    // ---------- Gelir-gider tablosu ----------

    private static async Task<Guid> CategoryAsync(HttpClient c, string kind, string name) =>
        (await c.PostOkAsync("/api/cash-categories", new { kind, name })).Id();

    private static async Task<Guid> DefaultAccountAsync(HttpClient c) =>
        (await (await c.GetAsync("/api/cash-accounts")).ReadJsonAsync()).EnumerateArray()
            .First(a => a.GetProperty("isDefault").GetBoolean()).Id();

    private static Task<JsonElement> EntryAsync(HttpClient c, string kind, Guid accountId, Guid categoryId, decimal amount, DateOnly date) =>
        c.PostOkAsync("/api/cash-entries", new
        {
            kind, date = Iso(date), accountId, categoryId, amount, description = $"{kind} {amount}",
        });

    [Fact]
    public async Task Income_expense_matches_cash_entries_and_collections()
    {
        var (_, admin, unitId) = await SingleUnitSiteAsync();
        var from = Today.AddDays(-20);
        var kasa = await DefaultAccountAsync(admin);
        var rent = await CategoryAsync(admin, "Income", "Rapor Kira");
        var cleaning = await CategoryAsync(admin, "Expense", "Rapor Temizlik");
        var power = await CategoryAsync(admin, "Expense", "Rapor Elektrik");

        await AccrueAsync(admin, 1000m, Today.AddDays(-30), "Aidat");
        await PayAsync(admin, unitId, 999m, Today.AddDays(-25));   // dönem dışı
        await PayAsync(admin, unitId, 600m, Today.AddDays(-10));
        var wrong = await PayAsync(admin, unitId, 100m, Today.AddDays(-5));
        await admin.PostOkAsync($"/api/payments/{wrong.GetProperty("payment").Id()}/reverse", new { reason = "Hatalı" });
        await EntryAsync(admin, "Income", kasa, rent, 200m, Today.AddDays(-8));
        await EntryAsync(admin, "Expense", kasa, cleaning, 150m, Today.AddDays(-7));
        await EntryAsync(admin, "Expense", kasa, power, 80m, Today.AddDays(-6));
        var bad = await EntryAsync(admin, "Expense", kasa, power, 40m, Today.AddDays(-4));
        await admin.PostOkAsync($"/api/cash-entries/{bad.Id()}/reverse", new { reason = "Hatalı" });

        var bytes = await GetFileAsync(admin, $"/api/reports/income-expense?from={Iso(from)}&to={Iso(Today)}&format=xlsx", Xlsx);
        var income = ReadTable(bytes, "Gelir");
        var expense = ReadTable(bytes, "Gider");
        decimal Row(List<List<XLCellValue>> t, string name) => Num(t.Single(r => r[0].ToString() == name)[1]);

        Assert.Equal(600m, Row(income, "Aidat ve tahakkuk tahsilatları"));
        Assert.Equal(200m, Row(income, "Rapor Kira"));
        Assert.Equal(800m, Row(income, "Toplam gelir"));
        Assert.Equal(150m, Row(expense, "Rapor Temizlik"));
        Assert.Equal(80m, Row(expense, "Rapor Elektrik"));
        Assert.Equal(230m, Row(expense, "Toplam gider"));
        Assert.Equal(3, income.Count);    // tahsilat + hareketli kategori + toplam; hareketsiz hazır kategoriler yazılmaz
        Assert.Equal(3, expense.Count);
        Assert.Equal(Money(570m), KeyValue(bytes, "Net sonuç"));

        var totals = (await (await admin.GetAsync($"/api/cash-entries?from={Iso(from)}&to={Iso(Today)}")).ReadJsonAsync())
            .GetProperty("totals");
        Assert.Equal(230m, D(totals, "expense"));
        Assert.Equal(200m, D(totals, "income"));
    }

    [Fact]
    public async Task Income_expense_pdf_renders()
    {
        var (_, admin, _) = await SingleUnitSiteAsync();
        AssertPdf(await GetFileAsync(admin,
            $"/api/reports/income-expense?from={Iso(Today.AddDays(-30))}&to={Iso(Today)}", "application/pdf"));
    }

    [Fact]
    public async Task Income_expense_filter_by_account()
    {
        var (_, admin, unitId) = await SingleUnitSiteAsync();
        var kasa = await DefaultAccountAsync(admin);
        var bank = (await admin.PostOkAsync("/api/cash-accounts", new { name = "Banka", type = "Bank" })).Id();
        var cleaning = await CategoryAsync(admin, "Expense", "Rapor Temizlik");
        await AccrueAsync(admin, 1000m, Today.AddDays(-30), "Aidat");
        await PayAsync(admin, unitId, 300m, Today.AddDays(-3), kasa);
        await PayAsync(admin, unitId, 70m, Today.AddDays(-2), bank);
        await EntryAsync(admin, "Expense", kasa, cleaning, 50m, Today.AddDays(-2));
        await EntryAsync(admin, "Expense", bank, cleaning, 20m, Today.AddDays(-1));

        var bytes = await GetFileAsync(admin,
            $"/api/reports/income-expense?from={Iso(Today.AddDays(-10))}&to={Iso(Today)}&accountId={bank}&format=xlsx", Xlsx);
        decimal Row(List<List<XLCellValue>> t, string name) => Num(t.Single(r => r[0].ToString() == name)[1]);
        Assert.Equal(70m, Row(ReadTable(bytes, "Gelir"), "Aidat ve tahakkuk tahsilatları"));
        Assert.Equal(20m, Row(ReadTable(bytes, "Gider"), "Rapor Temizlik"));
        Assert.Equal("Banka", KeyValue(bytes, "Hesap"));
    }

    [Fact]
    public async Task Income_expense_requires_finance_and_isolated()
    {
        var (siteId, _, _) = await SingleUnitSiteAsync();
        var (otherSite, _) = await TestData.CreateSiteWithBlockAsync(api);
        var period = $"?from={Iso(Today.AddDays(-10))}&to={Iso(Today)}";
        var staff = await TestData.CreateMemberAsync(api, siteId, "Staff");
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync("/api/reports/income-expense" + period)).StatusCode);
        var accountant = await TestData.CreateMemberAsync(api, siteId, "Accountant");
        Assert.Equal(HttpStatusCode.OK, (await accountant.GetAsync("/api/reports/income-expense" + period)).StatusCode);
        accountant.UseSite(otherSite);
        Assert.Equal(HttpStatusCode.Forbidden, (await accountant.GetAsync("/api/reports/income-expense" + period)).StatusCode);
    }
}
