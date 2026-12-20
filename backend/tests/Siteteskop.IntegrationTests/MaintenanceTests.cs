using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Siteteskop.IntegrationTests.Infrastructure;

namespace Siteteskop.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class MaintenanceTests(ApiFixture api)
{
    private const string Base = "/api/maintenance-requests";

    private sealed record Scenario(
        Guid SiteId, Guid UnitA, Guid UnitB, HttpClient Admin, HttpClient Staff, Guid StaffId,
        HttpClient ResidentA, Guid ResidentAId, HttpClient ResidentB, Guid Category);

    /// <summary>A1'de oturan malik, A2'de oturan kiracı, bir görevli (Staff) ve SuperAdmin.</summary>
    private async Task<Scenario> ScenarioAsync()
    {
        var (siteId, block) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var unitA = await TestData.CreateUnitAsync(admin, block, "1");
        var unitB = await TestData.CreateUnitAsync(admin, block, "2");
        var (resA, resAId) = await MemberAsync(admin, siteId, "Owner", unitA);
        var (resB, _) = await MemberAsync(admin, siteId, "Tenant", unitB);
        var (staff, staffId) = await MemberAsync(admin, siteId, "Staff", null);
        var category = await CategoryAsync(admin, "Su / tesisat");
        return new Scenario(siteId, unitA, unitB, admin, staff, staffId, resA, resAId, resB, category);
    }

    private async Task<(HttpClient Client, Guid UserId)> MemberAsync(HttpClient admin, Guid siteId, string role, Guid? unitId)
    {
        var email = $"mnt-{Guid.NewGuid():N}@test.local";
        const string password = "Parola1234";
        var m = await admin.PostOkAsync("/api/members", new { email, role, fullName = $"Üye {role}", password });
        var userId = m.Id("userId");
        if (unitId is { } u)
            await admin.PostOkAsync("/api/residents", new { unitId = u, userId, type = role });
        return (await api.LoginAsync(email, password, siteId), userId);
    }

    private static async Task<Guid> CategoryAsync(HttpClient c, string name)
    {
        var list = await c.GetFromJsonAsync<JsonElement>("/api/maintenance-categories", ApiFixture.Json);
        return list.EnumerateArray().First(x => x.GetProperty("name").GetString() == name).Id();
    }

    private static object Req(string title, Guid category, Guid? unitId = null, string priority = "Normal", Guid? reporterUserId = null) =>
        new { title, description = $"{title} açıklaması", categoryId = category, priority, unitId, location = (string?)null, reporterUserId };

    private static Task<HttpResponseMessage> StatusAsync(HttpClient c, Guid id, string status, string? note = null) =>
        c.PostAsJsonAsync($"{Base}/{id}/status", new { status, note }, ApiFixture.Json);

    private static async Task<JsonElement> GetAsync(HttpClient c, Guid id) =>
        await c.GetFromJsonAsync<JsonElement>($"{Base}/{id}", ApiFixture.Json);

    private static async Task<List<JsonElement>> ListAsync(HttpClient c, string query = "") =>
        (await c.GetFromJsonAsync<JsonElement>($"{Base}{query}", ApiFixture.Json)).GetProperty("items").EnumerateArray().ToList();

    private static List<string?> Titles(List<JsonElement> items) => items.Select(i => i.GetProperty("title").GetString()).ToList();

    private static string? Str(JsonElement e, string name) => e.GetProperty(name).ValueKind == JsonValueKind.Null ? null : e.GetProperty(name).GetString();

    private static List<string?> Transitions(JsonElement detail) =>
        detail.GetProperty("actions").GetProperty("transitions").EnumerateArray().Select(x => x.GetString()).ToList();

    private static MultipartFormDataContent Files(Guid? eventId, params (string Name, byte[] Data)[] files)
    {
        var form = new MultipartFormDataContent();
        foreach (var (name, data) in files)
        {
            var part = new ByteArrayContent(data);
            part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(part, "files", name);
        }
        if (eventId is { } ev) form.Add(new StringContent(ev.ToString()), "eventId");
        return form;
    }

    [Fact]
    public async Task Residents_open_for_own_unit_or_common_area_and_see_own_plus_common_requests()
    {
        var s = await ScenarioAsync();
        var mine = await s.ResidentA.PostOkAsync(Base, Req("Mutfakta su kaçağı", s.Category, s.UnitA, "High"));
        Assert.Equal(1, mine.GetProperty("number").GetInt32());
        Assert.Equal("Open", Str(mine, "status"));
        Assert.True(mine.GetProperty("isMine").GetBoolean());
        var common = await s.ResidentA.PostOkAsync(Base, Req("Asansör çalışmıyor", s.Category));
        Assert.Equal(2, common.GetProperty("number").GetInt32());

        // Başkasının dairesi için açılamaz
        var bad = await s.ResidentA.PostAsJsonAsync(Base, Req("Komşu", s.Category, s.UnitB), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Contains("unitId", (await bad.ReadJsonAsync()).GetProperty("errors").EnumerateObject().Select(p => p.Name));

        // Diğer sakin: ortak alan talebini görür, dairedekini görmez; talep sahibinin adı gizli
        var seenByB = await ListAsync(s.ResidentB);
        Assert.Equal(["Asansör çalışmıyor"], Titles(seenByB));
        Assert.Null(Str(seenByB[0], "reporterName"));
        Assert.False(seenByB[0].GetProperty("isMine").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await s.ResidentB.GetAsync($"{Base}/{mine.Id()}")).StatusCode);
        var commonForB = await GetAsync(s.ResidentB, common.Id());
        Assert.Null(Str(commonForB, "reporterName"));
        Assert.Empty(Transitions(commonForB));
        Assert.False(commonForB.GetProperty("actions").GetProperty("canComment").GetBoolean());

        // Yönetim kadrosu hepsini görür, adıyla
        var all = await ListAsync(s.Staff);
        Assert.Equal(2, all.Count);
        Assert.Equal("Üye Owner", Str(all[0], "reporterName"));
        Assert.Equal(["Asansör çalışmıyor"], Titles(await ListAsync(s.Staff, "?scope=Common")));
        Assert.Equal(["Mutfakta su kaçağı"], Titles(await ListAsync(s.Staff, "?search=%231")));
        Assert.Equal(["Mutfakta su kaçağı"], Titles(await ListAsync(s.Staff, "?priority=High")));
    }

    [Fact]
    public async Task Status_flow_with_resident_objection_and_confirmation()
    {
        var s = await ScenarioAsync();
        var id = (await s.ResidentA.PostOkAsync(Base, Req("Priz yanmıyor", s.Category, s.UnitA))).Id();

        // Sakin işleme alamaz
        Assert.Equal(HttpStatusCode.Forbidden, (await StatusAsync(s.ResidentA, id, "InProgress")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await StatusAsync(s.Staff, id, "InProgress")).StatusCode);
        // İşleme alınan talebi sakin artık düzenleyemez
        var edit = await s.ResidentA.PutAsJsonAsync($"{Base}/{id}", Req("Priz", s.Category, s.UnitA), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, edit.StatusCode);

        var resolved = await (await StatusAsync(s.Staff, id, "Resolved", "Sigorta değiştirildi.")).ReadJsonAsync();
        Assert.Equal("Resolved", Str(resolved, "status"));
        Assert.NotEqual(JsonValueKind.Null, resolved.GetProperty("autoCloseAt").ValueKind);
        Assert.Equal(["Open", "Closed"], Transitions(await GetAsync(s.ResidentA, id)));

        // İtiraz gerekçesiz olmaz
        Assert.Equal(HttpStatusCode.BadRequest, (await StatusAsync(s.ResidentA, id, "Open")).StatusCode);
        var reopened = await (await StatusAsync(s.ResidentA, id, "Open", "Hâlâ çalışmıyor.")).ReadJsonAsync();
        Assert.Equal("Open", Str(reopened, "status"));
        Assert.Equal(JsonValueKind.Null, reopened.GetProperty("resolvedAt").ValueKind);

        await StatusAsync(s.Staff, id, "Resolved");
        var closed = await (await StatusAsync(s.ResidentA, id, "Closed")).ReadJsonAsync();
        Assert.Equal("Closed", Str(closed, "status"));
        Assert.NotEqual(JsonValueKind.Null, closed.GetProperty("closedAt").ValueKind);

        // Kapanan talep değişmez
        Assert.Equal(HttpStatusCode.Conflict, (await StatusAsync(s.Admin, id, "InProgress")).StatusCode);
        var events = closed.GetProperty("events").EnumerateArray()
            .Where(e => Str(e, "kind") == "StatusChange").Select(e => Str(e, "toStatus")).ToList();
        Assert.Equal(["InProgress", "Resolved", "Open", "Resolved", "Closed"], events);
        Assert.Equal("Hâlâ çalışmıyor.", closed.GetProperty("events").EnumerateArray().First(e => Str(e, "toStatus") == "Open").GetProperty("body").GetString());
    }

    [Fact]
    public async Task Resolved_request_closes_itself_after_three_days()
    {
        var s = await ScenarioAsync();
        var id = (await s.ResidentA.PostOkAsync(Base, Req("Bahçe sulaması", s.Category))).Id();
        await StatusAsync(s.Staff, id, "Resolved");
        Assert.Equal(1, (await s.ResidentA.GetFromJsonAsync<JsonElement>($"{Base}/summary", ApiFixture.Json)).GetProperty("awaitingMyConfirmation").GetInt32());

        await api.ExecuteSqlAsync("UPDATE maintenance_requests SET resolved_at = now() - interval '4 days' WHERE id = $1", id);

        var detail = await GetAsync(s.ResidentA, id);
        Assert.Equal("Closed", Str(detail, "status"));
        Assert.Empty(Transitions(detail));
        var auto = detail.GetProperty("events").EnumerateArray().Last();
        Assert.True(auto.GetProperty("isAuto").GetBoolean());
        Assert.Equal("Closed", Str(auto, "toStatus"));
        Assert.Equal(HttpStatusCode.Conflict, (await StatusAsync(s.ResidentA, id, "Open", "Devam ediyor")).StatusCode);

        Assert.Equal(["Bahçe sulaması"], Titles(await ListAsync(s.Staff, "?status=Closed")));
        Assert.Empty(await ListAsync(s.Staff, "?status=Resolved"));
        Assert.Empty(await ListAsync(s.Staff, "?activeOnly=true"));
        var summary = await s.ResidentA.GetFromJsonAsync<JsonElement>($"{Base}/summary", ApiFixture.Json);
        Assert.Equal(0, summary.GetProperty("awaitingMyConfirmation").GetInt32());
        Assert.Equal(1, summary.GetProperty("closed").GetInt32());
    }

    [Fact]
    public async Task Cancel_needs_a_reason_and_is_for_management_or_the_reporter_while_open()
    {
        var s = await ScenarioAsync();
        var own = (await s.ResidentA.PostOkAsync(Base, Req("Yanlışlıkla açtım", s.Category, s.UnitA))).Id();
        Assert.Equal(HttpStatusCode.BadRequest, (await StatusAsync(s.ResidentA, own, "Cancelled")).StatusCode);
        var cancelled = await (await StatusAsync(s.ResidentA, own, "Cancelled", "Sorun kendiliğinden düzeldi.")).ReadJsonAsync();
        Assert.Equal("Cancelled", Str(cancelled, "status"));
        Assert.False(cancelled.GetProperty("actions").GetProperty("canComment").GetBoolean());

        var other = (await s.ResidentA.PostOkAsync(Base, Req("Kapı zili", s.Category, s.UnitA))).Id();
        await StatusAsync(s.Staff, other, "InProgress");
        // İşlemdeki talebi sakin geri çekemez; görevli iptal edemez; yönetim eder
        Assert.Equal(HttpStatusCode.Forbidden, (await StatusAsync(s.ResidentA, other, "Cancelled", "Vazgeçtim")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await StatusAsync(s.Staff, other, "Cancelled", "Mükerrer")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await StatusAsync(s.Admin, other, "Cancelled", "Mükerrer kayıt")).StatusCode);
    }

    [Fact]
    public async Task Management_assigns_staff_and_contractor()
    {
        var s = await ScenarioAsync();
        var id = (await s.ResidentA.PostOkAsync(Base, Req("Çatı akıtıyor", s.Category, priority: "Urgent"))).Id();

        var assignees = await s.Staff.GetFromJsonAsync<JsonElement>($"{Base}/assignees", ApiFixture.Json);
        Assert.Contains(assignees.EnumerateArray(), a => a.Id("userId") == s.StaffId);
        Assert.Equal(HttpStatusCode.Forbidden, (await s.ResidentA.GetAsync($"{Base}/assignees")).StatusCode);

        var toResident = await s.Admin.PutAsJsonAsync($"{Base}/{id}/assignment", new { assigneeUserId = s.ResidentAId }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, toResident.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.Staff.PutAsJsonAsync($"{Base}/{id}/assignment", new { assigneeUserId = s.StaffId }, ApiFixture.Json)).StatusCode);

        var res = await s.Admin.PutAsJsonAsync($"{Base}/{id}/assignment", new { assigneeUserId = s.StaffId, contractor = "Usta Ali Çatı" }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var detail = await res.ReadJsonAsync();
        Assert.Equal("Üye Staff", Str(detail, "assigneeName"));
        Assert.Equal("Usta Ali Çatı", Str(detail, "contractor"));
        var ev = detail.GetProperty("events").EnumerateArray().Single(e => Str(e, "kind") == "Assignment");
        Assert.Equal("Üye Staff", Str(ev, "assigneeName"));

        Assert.Equal(["Çatı akıtıyor"], Titles(await ListAsync(s.Staff, "?assignedToMe=true")));
        var summary = await s.Staff.GetFromJsonAsync<JsonElement>($"{Base}/summary", ApiFixture.Json);
        Assert.Equal(1, summary.GetProperty("assignedToMe").GetInt32());
        Assert.Equal(1, summary.GetProperty("urgentActive").GetInt32());
        Assert.Equal(0, summary.GetProperty("unassigned").GetInt32());
    }

    [Fact]
    public async Task Comments_internal_notes_and_attachments_respect_visibility()
    {
        var s = await ScenarioAsync();
        var id = (await s.ResidentA.PostOkAsync(Base, Req("Otopark lambası", s.Category))).Id();
        var photo = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3 };

        var up = await s.ResidentA.PostAsync($"{Base}/{id}/attachments", Files(null, ("../lamba.jpg", photo)));
        Assert.Equal(HttpStatusCode.Created, up.StatusCode);
        var att = (await up.ReadJsonAsync())[0];
        Assert.Equal("lamba.jpg", Str(att, "fileName"));
        Assert.Equal("image/jpeg", Str(att, "contentType"));
        Assert.Equal(HttpStatusCode.BadRequest, (await s.ResidentA.PostAsync($"{Base}/{id}/attachments", Files(null, ("x.exe", [1])))).StatusCode);

        await s.ResidentA.PostOkAsync($"{Base}/{id}/comments", new { body = "Akşamları tamamen karanlık." });
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.ResidentA.PostAsJsonAsync($"{Base}/{id}/comments", new { body = "gizli", isInternal = true }, ApiFixture.Json)).StatusCode);
        var note = await s.Staff.PostOkAsync($"{Base}/{id}/comments", new { body = "Elektrikçi pazartesi gelecek, fiyat 2.000 TL.", isInternal = true });
        var noteFile = await s.Staff.PostAsync($"{Base}/{id}/attachments", Files(note.Id(), ("teklif.pdf", "%PDF-1.4"u8.ToArray())));
        Assert.Equal(HttpStatusCode.Created, noteFile.StatusCode);
        var noteAtt = (await noteFile.ReadJsonAsync())[0];
        // Başkasının mesajına dosya eklenemez
        Assert.Equal(HttpStatusCode.BadRequest, (await s.Admin.PostAsync($"{Base}/{id}/attachments", Files(note.Id(), ("b.pdf", "%PDF"u8.ToArray())))).StatusCode);

        // Talep sahibi iç notu ve ekini görmez
        var forResident = await GetAsync(s.ResidentA, id);
        var kinds = forResident.GetProperty("events").EnumerateArray().Select(e => Str(e, "kind")).ToList();
        Assert.Equal(["Comment"], kinds);
        Assert.Single(forResident.GetProperty("attachments").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await s.ResidentA.GetAsync($"{Base}/{id}/attachments/{noteAtt.Id()}")).StatusCode);
        var forStaff = await GetAsync(s.Staff, id);
        Assert.Equal(["Comment", "InternalNote"], forStaff.GetProperty("events").EnumerateArray().Select(e => Str(e, "kind")).ToList());
        Assert.Single(forStaff.GetProperty("events")[1].GetProperty("attachments").EnumerateArray());
        Assert.Equal(1, (await ListAsync(s.ResidentA))[0].GetProperty("commentCount").GetInt32());
        Assert.Equal(2, (await ListAsync(s.Staff))[0].GetProperty("commentCount").GetInt32());

        // Diğer sakin ortak alan talebini ve ekini görür ama yazamaz, dosya ekleyemez
        var dl = await s.ResidentB.GetAsync($"{Base}/{id}/attachments/{att.Id()}");
        Assert.Equal(HttpStatusCode.OK, dl.StatusCode);
        Assert.Equal(photo, await dl.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.ResidentB.PostAsJsonAsync($"{Base}/{id}/comments", new { body = "Bende de" }, ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await s.ResidentB.PostAsync($"{Base}/{id}/attachments", Files(null, ("a.jpg", photo)))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await s.ResidentB.DeleteAsync($"{Base}/{id}/attachments/{att.Id()}")).StatusCode);

        // Kendi ekini kaldırabilir
        Assert.Equal(HttpStatusCode.NoContent, (await s.ResidentA.DeleteAsync($"{Base}/{id}/attachments/{att.Id()}")).StatusCode);
    }

    [Fact]
    public async Task Expenses_are_linked_by_finance_and_reversed_ones_drop_out_of_cost()
    {
        var s = await ScenarioAsync();
        var id = (await s.ResidentA.PostOkAsync(Base, Req("Hidrofor arızası", s.Category))).Id();
        var other = (await s.ResidentA.PostOkAsync(Base, Req("Başka iş", s.Category))).Id();

        var account = (await s.Admin.GetFromJsonAsync<JsonElement>("/api/cash-accounts", ApiFixture.Json)).EnumerateArray().First().Id();
        Guid Cat(JsonElement list, string name) => list.EnumerateArray().First(c => c.GetProperty("name").GetString() == name).Id();
        var cats = await s.Admin.GetFromJsonAsync<JsonElement>("/api/cash-categories", ApiFixture.Json);
        var date = DateTime.UtcNow.ToString("yyyy-MM-dd");
        var parts = await s.Admin.PostOkAsync("/api/cash-entries", new
        {
            kind = "Expense", date, accountId = account, categoryId = Cat(cats, "Bakım-onarım"), amount = 1250.50m, description = "Hidrofor pompası",
        });
        var labor = await s.Admin.PostOkAsync("/api/cash-entries", new
        {
            kind = "Expense", date, accountId = account, categoryId = Cat(cats, "Bakım-onarım"), amount = 500m, description = "İşçilik",
        });
        var income = await s.Admin.PostOkAsync("/api/cash-entries", new
        {
            kind = "Income", date, accountId = account, categoryId = Cat(cats, "Diğer gelir"), amount = 10m, description = "Gelir",
        });

        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.Staff.PostAsJsonAsync($"{Base}/{id}/expenses", new { cashEntryId = parts.Id() }, ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await s.Admin.PostAsJsonAsync($"{Base}/{id}/expenses", new { cashEntryId = income.Id() }, ApiFixture.Json)).StatusCode);

        await s.Admin.PostOkAsync($"{Base}/{id}/expenses", new { cashEntryId = parts.Id() });
        var linked = await s.Admin.PostOkAsync($"{Base}/{id}/expenses", new { cashEntryId = labor.Id() });
        Assert.Equal(1750.50m, linked.GetProperty("totalCost").GetDecimal());
        Assert.Equal(2, linked.GetProperty("expenses").GetArrayLength());
        Assert.Equal(HttpStatusCode.Conflict,
            (await s.Admin.PostAsJsonAsync($"{Base}/{other}/expenses", new { cashEntryId = parts.Id() }, ApiFixture.Json)).StatusCode);

        // İptal edilen gider maliyete katılmaz
        await s.Admin.PostOkAsync($"/api/cash-entries/{labor.Id()}/reverse", new { reason = "Yanlış tutar" });
        var after = await GetAsync(s.Admin, id);
        Assert.Equal(1250.50m, after.GetProperty("totalCost").GetDecimal());
        Assert.True(after.GetProperty("expenses")[1].GetProperty("isReversed").GetBoolean());

        // Görevli ve sakin maliyeti görmez
        Assert.Equal(JsonValueKind.Null, (await GetAsync(s.Staff, id)).GetProperty("expenses").ValueKind);
        var forResident = await GetAsync(s.ResidentA, id);
        Assert.Equal(JsonValueKind.Null, forResident.GetProperty("totalCost").ValueKind);
        Assert.DoesNotContain(forResident.GetProperty("events").EnumerateArray(), e => Str(e, "kind") == "ExpenseLinked");

        var unlink = await s.Admin.DeleteAsync($"{Base}/{id}/expenses/{parts.Id()}");
        Assert.Equal(HttpStatusCode.OK, unlink.StatusCode);
        Assert.Equal(0m, (await unlink.ReadJsonAsync()).GetProperty("totalCost").GetDecimal());
        // Bağlantısı kaldırılan gider başka talebe bağlanabilir
        await s.Admin.PostOkAsync($"{Base}/{other}/expenses", new { cashEntryId = parts.Id() });
    }

    [Fact]
    public async Task Staff_opens_on_behalf_of_a_resident_who_then_confirms()
    {
        var s = await ScenarioAsync();
        var created = await s.Staff.PostOkAsync(Base, Req("Telefonla bildirildi", s.Category, s.UnitA, reporterUserId: s.ResidentAId));
        var id = created.Id();
        Assert.Equal("Üye Owner", Str(created, "reporterName"));

        var forResident = await GetAsync(s.ResidentA, id);
        Assert.True(forResident.GetProperty("isMine").GetBoolean());
        await StatusAsync(s.Staff, id, "Resolved");
        Assert.Equal(HttpStatusCode.OK, (await StatusAsync(s.ResidentA, id, "Closed")).StatusCode);

        var reporters = await s.Staff.GetFromJsonAsync<JsonElement>($"{Base}/reporters", ApiFixture.Json);
        var a = reporters.EnumerateArray().Single(r => r.Id("userId") == s.ResidentAId);
        Assert.Equal([s.UnitA], a.GetProperty("unitIds").EnumerateArray().Select(x => x.GetGuid()).ToList());
        Assert.Equal(HttpStatusCode.Forbidden, (await s.ResidentA.GetAsync($"{Base}/reporters")).StatusCode);
        var myUnits = await s.ResidentA.GetFromJsonAsync<JsonElement>($"{Base}/unit-options", ApiFixture.Json);
        Assert.Equal([s.UnitA], myUnits.EnumerateArray().Select(x => x.Id()).ToList());
        Assert.Equal(2, (await s.Staff.GetFromJsonAsync<JsonElement>($"{Base}/unit-options", ApiFixture.Json)).GetArrayLength());

        // Sakin başkası adına açamaz
        var forbidden = await s.ResidentB.PostAsJsonAsync(Base, Req("x", s.Category, reporterUserId: s.ResidentAId), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Categories_have_defaults_and_are_managed_by_finance_roles()
    {
        var s = await ScenarioAsync();
        var list = await s.ResidentA.GetFromJsonAsync<JsonElement>("/api/maintenance-categories", ApiFixture.Json);
        Assert.Contains(list.EnumerateArray(), c => c.GetProperty("name").GetString() == "Asansör");

        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.Staff.PostAsJsonAsync("/api/maintenance-categories", new { name = "Havuz" }, ApiFixture.Json)).StatusCode);
        var pool = await s.Admin.PostOkAsync("/api/maintenance-categories", new { name = "Havuz", sortOrder = 5 });
        Assert.Equal(HttpStatusCode.Conflict,
            (await s.Admin.PostAsJsonAsync("/api/maintenance-categories", new { name = "havuz" }, ApiFixture.Json)).StatusCode);

        await s.ResidentA.PostOkAsync(Base, Req("Havuz suyu bulanık", pool.Id()));
        Assert.Equal(HttpStatusCode.Conflict, (await s.Admin.DeleteAsync($"/api/maintenance-categories/{pool.Id()}")).StatusCode);

        // Pasif kategori sakinin listesinde yok ve yeni talepte seçilemez
        await s.Admin.PutAsJsonAsync($"/api/maintenance-categories/{pool.Id()}", new { name = "Havuz", isActive = false }, ApiFixture.Json);
        var forResident = await s.ResidentA.GetFromJsonAsync<JsonElement>("/api/maintenance-categories", ApiFixture.Json);
        Assert.DoesNotContain(forResident.EnumerateArray(), c => c.Id() == pool.Id());
        Assert.Equal(HttpStatusCode.BadRequest,
            (await s.ResidentA.PostAsJsonAsync(Base, Req("Havuz 2", pool.Id()), ApiFixture.Json)).StatusCode);
    }

    [Fact]
    public async Task Unit_with_requests_cannot_be_deleted()
    {
        var s = await ScenarioAsync();
        await s.ResidentA.PostOkAsync(Base, Req("Pencere", s.Category, s.UnitA));
        Assert.Equal(HttpStatusCode.Conflict, (await s.Admin.DeleteAsync($"/api/units/{s.UnitA}")).StatusCode);
    }

    [Fact]
    public async Task Requests_and_categories_are_isolated_between_sites()
    {
        var a = await ScenarioAsync();
        var id = (await a.ResidentA.PostOkAsync(Base, Req("A sitesi talebi", a.Category))).Id();

        var (siteB, _) = await TestData.CreateSiteWithBlockAsync(api);
        var managerB = await TestData.CreateMemberAsync(api, siteB, "SiteManager");
        Assert.Empty(await ListAsync(managerB));
        Assert.Equal(HttpStatusCode.NotFound, (await managerB.GetAsync($"{Base}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await StatusAsync(managerB, id, "InProgress")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await managerB.PostAsJsonAsync($"{Base}/{id}/comments", new { body = "x" }, ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await managerB.PutAsJsonAsync($"{Base}/{id}/assignment", new { contractor = "x" }, ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await managerB.PostAsync($"{Base}/{id}/attachments", Files(null, ("a.pdf", "%PDF"u8.ToArray())))).StatusCode);

        // A sitesinin kategorisi ve bölümü B'de kullanılamaz
        Assert.Equal(HttpStatusCode.BadRequest, (await managerB.PostAsJsonAsync(Base, Req("x", a.Category), ApiFixture.Json)).StatusCode);
        var catB = (await managerB.GetFromJsonAsync<JsonElement>("/api/maintenance-categories", ApiFixture.Json))[0].Id();
        Assert.Equal(HttpStatusCode.BadRequest, (await managerB.PostAsJsonAsync(Base, Req("x", catB, a.UnitA), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await managerB.PutAsJsonAsync($"/api/maintenance-categories/{a.Category}", new { name = "x" }, ApiFixture.Json)).StatusCode);
    }
}
