using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Siteteskop.IntegrationTests.Infrastructure;

namespace Siteteskop.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class AssemblyTests(ApiFixture api)
{
    private const string Url = "/api/assemblies";

    /// <summary>
    /// Beş bölüm, her biri 2/10 arsa paylı: 1 ve 2 Ali'nin, 3 Berk ile Can'ın ortak, 4'te yalnız kiracı var, 5 boş.
    /// Liste: Ali, ortaklar ve maliki bilinmeyen iki bölüm = 4 malik, 5 oy.
    /// </summary>
    private sealed record Scenario(Guid SiteId, Guid BlockId, Guid[] Units, HttpClient Admin, HttpClient Manager,
        HttpClient Ali, Guid AliId, Guid BerkId, HttpClient Tenant);

    private async Task<Scenario> ScenarioAsync()
    {
        var (siteId, block) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var units = new List<Guid>();
        foreach (var n in new[] { "1", "2", "3", "4", "5" })
            units.Add((await admin.PostOkAsync("/api/units", new
            {
                blockId = block, number = n, floor = 1, type = "Apartment", landShareNumerator = 2, landShareDenominator = 10,
            })).Id());
        var manager = await TestData.CreateMemberAsync(api, siteId, "SiteManager");
        var (ali, aliId) = await TestData.CreateMemberWithIdAsync(api, siteId, "Owner", "Ali Ak");
        var (_, berkId) = await TestData.CreateMemberWithIdAsync(api, siteId, "Owner", "Berk Boz");
        var (_, canId) = await TestData.CreateMemberWithIdAsync(api, siteId, "Owner", "Can Boz");
        var (tenant, tenantId) = await TestData.CreateMemberWithIdAsync(api, siteId, "Tenant", "Kerem Kiracı");
        await LiveInAsync(admin, units[0], aliId, "Owner");
        await LiveInAsync(admin, units[1], aliId, "Owner");
        await LiveInAsync(admin, units[2], berkId, "Owner");
        await LiveInAsync(admin, units[2], canId, "Owner");
        await LiveInAsync(admin, units[3], tenantId, "Tenant");
        return new Scenario(siteId, block, [.. units], admin, manager, ali, aliId, berkId, tenant);
    }

    private static Task LiveInAsync(HttpClient admin, Guid unitId, Guid userId, string type) =>
        admin.PostOkAsync("/api/residents", new { unitId, userId, type });

    private static object Body(double firstInDays = 20, double secondAfterDays = 7, object[]? agenda = null, string title = "2027 olağan genel kurulu")
    {
        var first = DateTimeOffset.UtcNow.AddDays(firstInDays);
        return new
        {
            kind = "Ordinary", title, location = "Toplantı salonu", firstAt = first, secondAt = first.AddDays(secondAfterDays),
            secondLocation = (string?)null,
            agenda = agenda ??
            [
                new { title = "Açılış", decisionType = "Info" },
                new { title = "İşletme projesi", description = "Bütçe ektedir.", decisionType = "Ordinary" },
                new { title = "Yönetici seçimi", decisionType = "Majority" },
            ],
        };
    }

    private static Task<HttpResponseMessage> PutAsync(HttpClient c, string path, object body) => c.PutAsJsonAsync($"{Url}/{path}", body, ApiFixture.Json);
    private static Task<HttpResponseMessage> PostAsync(HttpClient c, string path, object? body = null) => c.PostAsJsonAsync($"{Url}/{path}", body ?? new { }, ApiFixture.Json);

    private static async Task<JsonElement> OkAsync(Task<HttpResponseMessage> request)
    {
        var res = await request;
        Assert.True(res.IsSuccessStatusCode, $"{(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return await res.ReadJsonAsync();
    }

    private static Task<JsonElement> GetAsync(HttpClient c, Guid id) => OkAsync(c.GetAsync($"{Url}/{id}"));

    private static async Task<List<JsonElement>> ListAsync(HttpClient c, string query = "") =>
        [.. (await OkAsync(c.GetAsync($"{Url}{query}"))).GetProperty("items").EnumerateArray()];

    private static async Task AssertStatusAsync(HttpStatusCode expected, Task<HttpResponseMessage> request, string? field = null)
    {
        var res = await request;
        Assert.True(expected == res.StatusCode, $"{(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        if (field is not null)
            Assert.True((await res.ReadJsonAsync()).GetProperty("errors").TryGetProperty(field, out _), $"'{field}' hatası yok");
    }

    private static string? Text(JsonElement e, string name) => e.GetProperty(name).GetString();
    private static JsonElement Mgmt(JsonElement a) => a.GetProperty("management");
    private static List<JsonElement> Owners(JsonElement a) => [.. Mgmt(a).GetProperty("owners").EnumerateArray()];
    private static List<Guid> UnitIds(JsonElement owner) => [.. owner.GetProperty("units").EnumerateArray().Select(u => u.Id("unitId"))];
    private static JsonElement OwnerOf(JsonElement a, Guid unitId) => Owners(a).Single(o => UnitIds(o).Contains(unitId));
    private static JsonElement Item(JsonElement a, int index) => a.GetProperty("agenda")[index];
    private static JsonElement Round(JsonElement a, int round) => Mgmt(a).GetProperty("rounds").EnumerateArray().Single(r => r.GetProperty("round").GetInt32() == round);

    private static Task<JsonElement> NameAsync(Scenario s, Guid id, int unit, string name) =>
        OkAsync(PutAsync(s.Manager, $"{id}/owners", new { units = new[] { new { unitId = s.Units[unit], name } } }));

    /// <summary>Çağrısı yapılmış ve başlamış toplantı; 4 ve 5'in malikleri de adlı.</summary>
    private static async Task<JsonElement> StartedAsync(Scenario s, object? body = null)
    {
        var id = (await s.Manager.PostOkAsync(Url, body ?? Body())).Id();
        await NameAsync(s, id, 3, "Deniz Dal");
        await NameAsync(s, id, 4, "Ece Er");
        await OkAsync(PostAsync(s.Manager, $"{id}/call"));
        return await OkAsync(PostAsync(s.Manager, $"{id}/start"));
    }

    private static object InPerson(Guid ownerId) => new { ownerId, kind = "InPerson" };

    private static Task<JsonElement> AttendAsync(Scenario s, JsonElement a, params int[] units) =>
        OkAsync(PutAsync(s.Manager, $"{a.Id()}/attendance", new { changes = units.Select(u => InPerson(OwnerOf(a, s.Units[u]).Id())).ToArray() }));

    private static object Votes(JsonElement a, string choice, string? result, string? note = null, params (Guid Owner, string Choice, string? Reason)[] others)
    {
        var round = Round(a, a.GetProperty("round").GetInt32());
        return new
        {
            votes = round.GetProperty("attendance").EnumerateArray().Select(x => x.Id("ownerId")).Select(id =>
            {
                var other = others.FirstOrDefault(o => o.Owner == id);
                return new { ownerId = id, choice = other.Choice ?? choice, reason = other.Reason };
            }).ToArray(),
            decisionText = "Oy çokluğuyla karar verildi.", result, resultNote = note,
        };
    }

    private static Task<HttpResponseMessage> SaveVotesAsync(Scenario s, JsonElement a, int item, object votes) =>
        PutAsync(s.Manager, $"{a.Id()}/agenda/{Item(a, item).Id()}/votes", votes);

    // ------------------------------------------------------------------ malik listesi

    [Fact]
    public async Task Owner_list_groups_units_and_co_owners()
    {
        var s = await ScenarioAsync();
        var created = await s.Manager.PostAsJsonAsync(Url, Body(), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var a = await created.ReadJsonAsync();
        Assert.Equal("Draft", Text(a, "status"));
        Assert.Equal(4, Mgmt(a).GetProperty("totalOwners").GetInt32());
        Assert.Equal(5, Mgmt(a).GetProperty("totalVotes").GetInt32());

        var ali = OwnerOf(a, s.Units[0]);
        Assert.Equal([s.Units[0], s.Units[1]], UnitIds(ali));
        Assert.Equal("Ali Ak", Text(ali, "name"));
        Assert.Equal("4/10", Text(ali, "landShare"));
        Assert.Equal(1, ali.GetProperty("votes").GetInt32()); // 5 oyun üçte biri
        Assert.Equal("Berk Boz, Can Boz", Text(OwnerOf(a, s.Units[2]), "name"));
        Assert.Null(Text(OwnerOf(a, s.Units[3]), "name"));
        Assert.False(OwnerOf(a, s.Units[3]).GetProperty("isRegistered").GetBoolean());
        Assert.NotEqual(OwnerOf(a, s.Units[3]).Id(), OwnerOf(a, s.Units[4]).Id());
    }

    [Fact]
    public async Task Manual_owners_survive_refresh_and_are_suggested_next_time()
    {
        var s = await ScenarioAsync();
        var id = (await s.Manager.PostOkAsync(Url, Body())).Id();
        var a = await NameAsync(s, id, 3, "  Deniz Dal ");
        var deniz = OwnerOf(a, s.Units[3]);
        Assert.Equal("Deniz Dal", Text(deniz, "name"));
        a = await OkAsync(PutAsync(s.Manager, $"{id}/owners", new { units = new[] { new { unitId = s.Units[4], ownerId = deniz.Id() } } }));
        Assert.Equal([s.Units[3], s.Units[4]], UnitIds(OwnerOf(a, s.Units[3])));

        // Kaydı olan bölümün maliki elle değişmez.
        await AssertStatusAsync(HttpStatusCode.BadRequest,
            PutAsync(s.Manager, $"{id}/owners", new { units = new[] { new { unitId = s.Units[0], name = "Başka" } } }), "units");

        // 5'e malik kaydı girilince yenileme kaydı alır, 4'teki elle girilen ad kalır.
        await LiveInAsync(s.Admin, s.Units[4], s.BerkId, "Owner");
        Assert.True(Mgmt(await GetAsync(s.Manager, id)).GetProperty("rosterOutdated").GetBoolean());
        a = await OkAsync(PostAsync(s.Manager, $"{id}/owners/refresh"));
        Assert.False(Mgmt(a).GetProperty("rosterOutdated").GetBoolean());
        Assert.Equal("Deniz Dal", Text(OwnerOf(a, s.Units[3]), "name"));
        Assert.Equal([s.Units[3]], UnitIds(OwnerOf(a, s.Units[3])));
        Assert.Equal("Berk Boz", Text(OwnerOf(a, s.Units[4]), "name"));

        var next = await s.Manager.PostOkAsync(Url, Body(title: "2028"));
        Assert.Equal("Deniz Dal", Text(OwnerOf(next, s.Units[3]), "name"));
        // Boş bırakılınca ad silinir.
        next = await OkAsync(PutAsync(s.Manager, $"{next.Id()}/owners", new { units = new[] { new { unitId = s.Units[3] } } }));
        Assert.Null(Text(OwnerOf(next, s.Units[3]), "name"));
    }

    [Fact]
    public async Task Manual_link_to_registered_owner_survives_refresh()
    {
        var s = await ScenarioAsync();
        var a = await s.Manager.PostOkAsync(Url, Body());
        await OkAsync(PutAsync(s.Manager, $"{a.Id()}/owners", new { units = new[] { new { unitId = s.Units[3], ownerId = OwnerOf(a, s.Units[0]).Id() } } }));
        a = await OkAsync(PostAsync(s.Manager, $"{a.Id()}/owners/refresh"));
        Assert.Equal([s.Units[0], s.Units[1], s.Units[3]], UnitIds(OwnerOf(a, s.Units[0])));
        Assert.Equal(3, Mgmt(a).GetProperty("totalOwners").GetInt32());
    }

    [Fact]
    public async Task Started_list_is_frozen()
    {
        var s = await ScenarioAsync();
        var a = await StartedAsync(s);
        await LiveInAsync(s.Admin, s.Units[4], s.AliId, "Owner");
        a = await GetAsync(s.Manager, a.Id());
        Assert.Equal("Ece Er", Text(OwnerOf(a, s.Units[4]), "name"));
        Assert.False(Mgmt(a).GetProperty("rosterOutdated").GetBoolean());
        await AssertStatusAsync(HttpStatusCode.Conflict, PostAsync(s.Manager, $"{a.Id()}/owners/refresh"));
        await AssertStatusAsync(HttpStatusCode.Conflict,
            PutAsync(s.Manager, $"{a.Id()}/owners", new { units = new[] { new { unitId = s.Units[4], name = "Başka" } } }));
        await AssertStatusAsync(HttpStatusCode.Conflict, PutAsync(s.Manager, $"{a.Id()}", Body()));
    }

    [Fact]
    public async Task Unknown_owner_can_be_named_during_the_meeting()
    {
        var s = await ScenarioAsync();
        var id = (await s.Manager.PostOkAsync(Url, Body())).Id();
        await OkAsync(PostAsync(s.Manager, $"{id}/call"));
        var a = await OkAsync(PostAsync(s.Manager, $"{id}/start"));
        var unknown = OwnerOf(a, s.Units[3]).Id();
        await AssertStatusAsync(HttpStatusCode.BadRequest, PutAsync(s.Manager, $"{id}/attendance", new { changes = new[] { InPerson(unknown) } }), "changes");
        a = await NameAsync(s, id, 3, "Deniz Dal");
        Assert.Equal(unknown, OwnerOf(a, s.Units[3]).Id());
        await AttendAsync(s, a, 3);
    }

    // ------------------------------------------------------------------ kurallar ve görünürlük

    [Fact]
    public async Task Rejects_invalid_requests()
    {
        var s = await ScenarioAsync();
        await AssertStatusAsync(HttpStatusCode.BadRequest, s.Manager.PostAsJsonAsync(Url, Body(secondAfterDays: 6), ApiFixture.Json), "secondAt");
        await AssertStatusAsync(HttpStatusCode.BadRequest, s.Manager.PostAsJsonAsync(Url, Body(secondAfterDays: 16), ApiFixture.Json), "secondAt");
        await AssertStatusAsync(HttpStatusCode.Created, s.Manager.PostAsJsonAsync(Url, Body(secondAfterDays: 15), ApiFixture.Json));
        await AssertStatusAsync(HttpStatusCode.BadRequest, s.Manager.PostAsJsonAsync(Url, Body(title: " "), ApiFixture.Json), "title");
        await AssertStatusAsync(HttpStatusCode.BadRequest, s.Manager.PostAsJsonAsync(Url, Body(agenda: [new { title = "", decisionType = "Info" }]), ApiFixture.Json));

        var empty = (await s.Manager.PostOkAsync(Url, Body(agenda: []))).Id();
        await AssertStatusAsync(HttpStatusCode.BadRequest, PostAsync(s.Manager, $"{empty}/call"), "agenda");
        await AssertStatusAsync(HttpStatusCode.Conflict, PostAsync(s.Manager, $"{empty}/start"));
    }

    [Fact]
    public async Task Call_is_visible_to_owners_only()
    {
        var s = await ScenarioAsync();
        var accountant = await TestData.CreateMemberAsync(api, s.SiteId, "Accountant");
        var id = (await s.Manager.PostOkAsync(Url, Body())).Id();
        await AssertStatusAsync(HttpStatusCode.NotFound, s.Ali.GetAsync($"{Url}/{id}"));
        Assert.Empty(await ListAsync(s.Ali));
        Assert.NotEqual(JsonValueKind.Null, Mgmt(await GetAsync(accountant, id)).ValueKind);

        await OkAsync(PostAsync(s.Manager, $"{id}/call"));
        var seen = await GetAsync(s.Ali, id);
        Assert.Equal("Called", Text(seen, "status"));
        Assert.Equal(3, seen.GetProperty("agenda").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, Mgmt(seen).ValueKind);
        Assert.Single(await ListAsync(s.Ali));
        await AssertStatusAsync(HttpStatusCode.NotFound, s.Tenant.GetAsync($"{Url}/{id}"));
        Assert.Empty(await ListAsync(s.Tenant));

        await AssertStatusAsync(HttpStatusCode.BadRequest, PostAsync(s.Manager, $"{id}/cancel", new { reason = " " }), "reason");
        await OkAsync(PostAsync(s.Manager, $"{id}/cancel", new { reason = "Salon kapalı" }));
        Assert.Equal("Cancelled", Text(await GetAsync(s.Ali, id), "status"));
        await AssertStatusAsync(HttpStatusCode.NotFound, s.Tenant.GetAsync($"{Url}/{id}"));

        // Çağrısı yapılmadan iptal edilen taslağı malik görmez.
        var draft = (await s.Manager.PostOkAsync(Url, Body())).Id();
        await OkAsync(PostAsync(s.Manager, $"{draft}/cancel", new { reason = "Vazgeçildi" }));
        await AssertStatusAsync(HttpStatusCode.NotFound, s.Ali.GetAsync($"{Url}/{draft}"));
    }

    [Fact]
    public async Task Only_management_can_write()
    {
        var s = await ScenarioAsync();
        var id = (await s.Manager.PostOkAsync(Url, Body())).Id();
        await OkAsync(PostAsync(s.Manager, $"{id}/call"));
        var accountant = await TestData.CreateMemberAsync(api, s.SiteId, "Accountant");
        foreach (var c in new[] { accountant, s.Ali, s.Tenant })
        {
            await AssertStatusAsync(HttpStatusCode.Forbidden, c.PostAsJsonAsync(Url, Body(), ApiFixture.Json));
            await AssertStatusAsync(HttpStatusCode.Forbidden, PutAsync(c, $"{id}", Body()));
            await AssertStatusAsync(HttpStatusCode.Forbidden, c.DeleteAsync($"{Url}/{id}"));
            foreach (var path in new[] { "owners/refresh", "call", "start", "adjourn", "complete" })
                await AssertStatusAsync(HttpStatusCode.Forbidden, PostAsync(c, $"{id}/{path}"));
            foreach (var path in new[] { "reopen", "cancel" })
                await AssertStatusAsync(HttpStatusCode.Forbidden, PostAsync(c, $"{id}/{path}", new { reason = "x" }));
            foreach (var path in new[] { "owners", "board", "attendance", $"agenda/{Guid.NewGuid()}/votes" })
                await AssertStatusAsync(HttpStatusCode.Forbidden, PutAsync(c, $"{id}/{path}", new { }));
        }
    }

    [Fact]
    public async Task Other_site_cannot_reach_an_assembly()
    {
        var s = await ScenarioAsync();
        var a = await StartedAsync(s);
        var (otherSite, _) = await TestData.CreateSiteWithBlockAsync(api);
        var stranger = await TestData.CreateMemberAsync(api, otherSite, "SiteManager");
        var id = a.Id();
        Assert.Empty(await ListAsync(stranger));
        await AssertStatusAsync(HttpStatusCode.NotFound, stranger.GetAsync($"{Url}/{id}"));
        await AssertStatusAsync(HttpStatusCode.NotFound, PutAsync(stranger, $"{id}", Body()));
        await AssertStatusAsync(HttpStatusCode.NotFound, stranger.DeleteAsync($"{Url}/{id}"));
        foreach (var path in new[] { "owners/refresh", "call", "start", "adjourn", "complete" })
            await AssertStatusAsync(HttpStatusCode.NotFound, PostAsync(stranger, $"{id}/{path}"));
        foreach (var path in new[] { "reopen", "cancel" })
            await AssertStatusAsync(HttpStatusCode.NotFound, PostAsync(stranger, $"{id}/{path}", new { reason = "x" }));
        await AssertStatusAsync(HttpStatusCode.NotFound, PutAsync(stranger, $"{id}/owners", new { units = new[] { new { unitId = s.Units[3], name = "x" } } }));
        await AssertStatusAsync(HttpStatusCode.NotFound, PutAsync(stranger, $"{id}/board", new { chairName = "x" }));
        await AssertStatusAsync(HttpStatusCode.NotFound, PutAsync(stranger, $"{id}/attendance", new { changes = new[] { InPerson(OwnerOf(a, s.Units[0]).Id()) } }));
        var votes = new { votes = new[] { new { ownerId = Guid.NewGuid(), choice = "Yes" } }, result = "Accepted" };
        await AssertStatusAsync(HttpStatusCode.NotFound, PutAsync(stranger, $"{id}/agenda/{Item(a, 1).Id()}/votes", votes));
        await AssertStatusAsync(HttpStatusCode.NotFound, PostAsync(stranger, $"{id}/agenda/{Item(a, 1).Id()}/preview", votes));

        stranger.UseSite(s.SiteId);
        await AssertStatusAsync(HttpStatusCode.Forbidden, stranger.GetAsync($"{Url}/{id}"));
    }

    [Fact]
    public async Task Draft_can_be_edited_and_deleted_called_only_edited()
    {
        var s = await ScenarioAsync();
        var id = (await s.Manager.PostOkAsync(Url, Body())).Id();
        await OkAsync(PostAsync(s.Manager, $"{id}/call"));
        var a = await OkAsync(PutAsync(s.Manager, $"{id}", Body(title: "Yeni ad", agenda: [new { title = "Tek madde", decisionType = "Ordinary" }])));
        Assert.Equal("Yeni ad", Text(a, "title"));
        Assert.Equal("Tek madde", Text(Assert.Single(a.GetProperty("agenda").EnumerateArray()), "title"));
        await AssertStatusAsync(HttpStatusCode.BadRequest, PutAsync(s.Manager, $"{id}", Body(agenda: [])), "agenda");
        await AssertStatusAsync(HttpStatusCode.Conflict, s.Manager.DeleteAsync($"{Url}/{id}"));

        var draft = (await s.Manager.PostOkAsync(Url, Body())).Id();
        await AssertStatusAsync(HttpStatusCode.NoContent, s.Manager.DeleteAsync($"{Url}/{draft}"));
        await AssertStatusAsync(HttpStatusCode.NotFound, s.Manager.GetAsync($"{Url}/{draft}"));
    }

    [Fact]
    public async Task Units_on_a_list_cannot_be_deleted()
    {
        var s = await ScenarioAsync();
        await s.Manager.PostOkAsync(Url, Body());
        await AssertStatusAsync(HttpStatusCode.Conflict, s.Admin.DeleteAsync($"/api/units/{s.Units[4]}"));
    }

    // ------------------------------------------------------------------ katılım

    [Fact]
    public async Task Second_meeting_starts_empty_and_keeps_the_first_attendance()
    {
        var s = await ScenarioAsync();
        var a = await StartedAsync(s);
        a = await AttendAsync(s, a, 0);
        Assert.Equal("NotMet", Text(Round(a, 1), "quorum"));
        Assert.True(Mgmt(a).GetProperty("canAdjourn").GetBoolean());

        a = await OkAsync(PostAsync(s.Manager, $"{a.Id()}/adjourn"));
        Assert.Equal(2, a.GetProperty("round").GetInt32());
        Assert.Single(Round(a, 1).GetProperty("attendance").EnumerateArray());
        Assert.Empty(Round(a, 2).GetProperty("attendance").EnumerateArray());
        Assert.Equal("NotRequired", Text(Round(a, 2), "quorum"));
        await AssertStatusAsync(HttpStatusCode.Conflict, PostAsync(s.Manager, $"{a.Id()}/adjourn"));

        a = await AttendAsync(s, a, 0, 2);
        var saved = await OkAsync(SaveVotesAsync(s, a, 1, Votes(a, "Yes", "Accepted")));
        Assert.Equal("Accepted", Text(Item(saved, 1), "result"));
    }

    [Fact]
    public async Task Cannot_adjourn_with_quorum()
    {
        var s = await ScenarioAsync();
        var a = await AttendAsync(s, await StartedAsync(s), 0, 2, 3);
        Assert.Equal("Met", Text(Round(a, 1), "quorum"));
        Assert.Equal("8/10", Text(Round(a, 1), "landShare"));
        Assert.False(Mgmt(a).GetProperty("canAdjourn").GetBoolean());
        await AssertStatusAsync(HttpStatusCode.Conflict, PostAsync(s.Manager, $"{a.Id()}/adjourn"));
    }

    [Fact]
    public async Task Attendance_changes_are_merged()
    {
        var s = await ScenarioAsync();
        var a = await StartedAsync(s);
        await Task.WhenAll(AttendAsync(s, a, 0), AttendAsync(s, a, 2), AttendAsync(s, a, 3));
        a = await GetAsync(s.Manager, a.Id());
        Assert.Equal(3, Round(a, 1).GetProperty("attendance").GetArrayLength());

        // Boş tür katılımı geri alır.
        a = await OkAsync(PutAsync(s.Manager, $"{a.Id()}/attendance", new { changes = new[] { new { ownerId = OwnerOf(a, s.Units[2]).Id() } } }));
        Assert.Equal(2, Round(a, 1).GetProperty("attendance").GetArrayLength());
    }

    [Fact]
    public async Task Proxy_must_be_present()
    {
        var s = await ScenarioAsync();
        var a = await StartedAsync(s);
        Guid ali = OwnerOf(a, s.Units[0]).Id(), joint = OwnerOf(a, s.Units[2]).Id(), deniz = OwnerOf(a, s.Units[3]).Id(), ece = OwnerOf(a, s.Units[4]).Id();
        Task<HttpResponseMessage> Change(params object[] changes) => PutAsync(s.Manager, $"{a.Id()}/attendance", new { changes });
        object Proxy(Guid owner, Guid? to = null, string? name = null) => new { ownerId = owner, kind = "ByProxy", proxyOwnerId = to, proxyName = name };

        await AssertStatusAsync(HttpStatusCode.BadRequest, Change(Proxy(joint, ali)), "changes");
        await AssertStatusAsync(HttpStatusCode.BadRequest, Change(Proxy(joint)), "changes");
        await AssertStatusAsync(HttpStatusCode.BadRequest, Change(Proxy(joint, joint)), "changes");
        await OkAsync(Change(InPerson(ali), Proxy(joint, ali)));
        // Vekil ayrılamaz, vekille katılana dönüşemez.
        await AssertStatusAsync(HttpStatusCode.BadRequest, Change(new { ownerId = ali }), "changes");
        await AssertStatusAsync(HttpStatusCode.BadRequest, Change(Proxy(ali, name: "Avukat")), "changes");
        // En çok iki malike vekil: üçüncüsü olmaz.
        await OkAsync(Change(Proxy(deniz, name: "ali  AK")));
        await AssertStatusAsync(HttpStatusCode.BadRequest, Change(Proxy(ece, ali)), "changes");
        a = await OkAsync(Change(Proxy(ece, name: "Avukat")));
        Assert.Equal(4, Round(a, 1).GetProperty("owners").GetInt32());
    }

    // ------------------------------------------------------------------ oylar

    [Fact]
    public async Task Votes_result_and_completion()
    {
        var s = await ScenarioAsync();
        var a = await AttendAsync(s, await StartedAsync(s), 0, 2, 3);
        var ali = OwnerOf(a, s.Units[0]).Id();
        var preview = await OkAsync(PostAsync(s.Manager, $"{a.Id()}/agenda/{Item(a, 1).Id()}/preview", Votes(a, "Yes", null, null, (ali, "No", null))));
        Assert.Equal("Accepted", Text(preview, "suggested"));
        Assert.Equal(2, preview.GetProperty("tally").GetProperty("yes").GetInt32());
        Assert.False(Item(await GetAsync(s.Manager, a.Id()), 1).GetProperty("saved").GetBoolean());

        await AssertStatusAsync(HttpStatusCode.BadRequest, SaveVotesAsync(s, a, 1, Votes(a, "Yes", null)), "result");
        a = await OkAsync(SaveVotesAsync(s, a, 1, Votes(a, "Yes", "Accepted", null, (ali, "No", "Bütçe yüksek"))));
        var item = Item(a, 1);
        Assert.True(item.GetProperty("saved").GetBoolean());
        Assert.Equal(1, item.GetProperty("tally").GetProperty("no").GetInt32());
        Assert.Equal("Bütçe yüksek", Text(item.GetProperty("votes").EnumerateArray().Single(v => v.Id("ownerId") == ali), "reason"));

        await AssertStatusAsync(HttpStatusCode.Conflict, PostAsync(s.Manager, $"{a.Id()}/complete"));
        // Seçim için arsa payında 6/10 yeter, sayıda 4 malikin 3'ü gerekir; önerinin tersi seçilirse not ister.
        var election = Votes(a, "Yes", "Accepted", null, (ali, "Abstain", null));
        await AssertStatusAsync(HttpStatusCode.BadRequest, SaveVotesAsync(s, a, 2, election), "resultNote");
        a = await OkAsync(SaveVotesAsync(s, a, 2, Votes(a, "Yes", "Accepted", "Yönetim planı md. 12", (ali, "Abstain", null))));
        Assert.Equal("Rejected", Text(Item(a, 2), "suggested"));
        Assert.Equal("Yönetim planı md. 12", Text(Item(a, 2), "resultNote"));

        await OkAsync(PutAsync(s.Manager, $"{a.Id()}/board", new { chairName = "Ali Ak", clerkName = "Deniz Dal" }));
        a = await OkAsync(PostAsync(s.Manager, $"{a.Id()}/complete"));
        Assert.Equal("Completed", Text(a, "status"));
        Assert.Equal("Ali Ak", Text(Mgmt(a), "chairName"));
        await AssertStatusAsync(HttpStatusCode.Conflict, SaveVotesAsync(s, a, 1, Votes(a, "Yes", "Accepted")));
        await AssertStatusAsync(HttpStatusCode.Conflict, PutAsync(s.Manager, $"{a.Id()}/board", new { chairName = "Başka" }));
        Assert.Single(await ListAsync(s.Manager, "?status=Completed"));
        Assert.Empty(await ListAsync(s.Manager, "?status=Open"));
    }

    [Fact]
    public async Task Votes_must_match_attendance()
    {
        var s = await ScenarioAsync();
        var a = await AttendAsync(s, await StartedAsync(s), 0, 2);
        var stale = Votes(a, "Yes", "Accepted");
        a = await AttendAsync(s, a, 3);
        await AssertStatusAsync(HttpStatusCode.Conflict, SaveVotesAsync(s, a, 1, stale));
        a = await OkAsync(SaveVotesAsync(s, a, 1, Votes(a, "Yes", "Accepted")));

        // Aynı katılımı yeniden göndermek kaydı bozmaz; gerçek değişiklik yeniden kayıt ister.
        a = await AttendAsync(s, a, 3);
        Assert.True(Item(a, 1).GetProperty("saved").GetBoolean());
        a = await AttendAsync(s, a, 4);
        Assert.False(Item(a, 1).GetProperty("saved").GetBoolean());
        Assert.Equal("Accepted", Text(Item(a, 1), "result"));
        Assert.Equal(3, Item(a, 1).GetProperty("votes").GetArrayLength());
    }

    [Fact]
    public async Task Votes_need_attendance_and_info_items_only_take_text()
    {
        var s = await ScenarioAsync();
        var a = await StartedAsync(s);
        await AssertStatusAsync(HttpStatusCode.Conflict, SaveVotesAsync(s, a, 1, Votes(a, "Yes", "Rejected")));
        a = await OkAsync(SaveVotesAsync(s, a, 0, new { decisionText = "Divan seçildi." }));
        Assert.Equal("Divan seçildi.", Text(Item(a, 0), "decisionText"));
        Assert.Equal(JsonValueKind.Null, Item(a, 0).GetProperty("result").ValueKind);
    }

    [Fact]
    public async Task Missing_land_share_makes_the_suggestion_unknown()
    {
        var s = await ScenarioAsync();
        await TestData.PutUnitAsync(s.Admin, s.Units[4], s.BlockId, "5");
        var a = await AttendAsync(s, await StartedAsync(s), 0, 2, 3);
        Assert.Equal("Unknown", Text(Round(a, 1), "quorum"));
        Assert.Equal(["A Blok / 5"], Mgmt(a).GetProperty("unitsMissingShare").EnumerateArray().Select(x => x.GetString()));
        Assert.True(Mgmt(a).GetProperty("canAdjourn").GetBoolean());
        a = await OkAsync(SaveVotesAsync(s, a, 2, Votes(a, "Yes", "Accepted")));
        Assert.Equal(JsonValueKind.Null, Item(a, 2).GetProperty("suggested").ValueKind);
    }

    [Fact]
    public async Task Members_see_decisions_without_names()
    {
        var s = await ScenarioAsync();
        var a = await AttendAsync(s, await StartedAsync(s), 0, 2, 3);
        var ali = OwnerOf(a, s.Units[0]).Id();
        a = await OkAsync(SaveVotesAsync(s, a, 1, Votes(a, "Yes", "Accepted", null, (ali, "No", "Gizli neden"))));
        a = await OkAsync(SaveVotesAsync(s, a, 2, Votes(a, "Yes", "Rejected", "Gizli not")));
        await OkAsync(PutAsync(s.Manager, $"{a.Id()}/board", new { chairName = "Gizli Başkan" }));

        // Tamamlanmadan malik yalnız gündemi görür.
        var open = await GetAsync(s.Ali, a.Id());
        Assert.Equal(JsonValueKind.Null, Item(open, 1).GetProperty("result").ValueKind);
        Assert.Equal(JsonValueKind.Null, Item(open, 1).GetProperty("tally").ValueKind);

        await OkAsync(PostAsync(s.Manager, $"{a.Id()}/complete"));
        var staff = await TestData.CreateMemberAsync(api, s.SiteId, "Staff");
        foreach (var c in new[] { s.Ali, s.Tenant, staff })
        {
            var raw = await (await c.GetAsync($"{Url}/{a.Id()}")).Content.ReadAsStringAsync();
            foreach (var hidden in new[] { "Ali Ak", "Berk", "Deniz", "Gizli", ali.ToString() })
                Assert.DoesNotContain(hidden, raw);
            var seen = await GetAsync(c, a.Id());
            Assert.Equal("Accepted", Text(Item(seen, 1), "result"));
            Assert.Equal(2, Item(seen, 1).GetProperty("tally").GetProperty("yes").GetInt32());
            Assert.Equal("Oy çokluğuyla karar verildi.", Text(Item(seen, 1), "decisionText"));
            Assert.Single(await ListAsync(c));
        }

        // Düzeltme sürerken kararlar yayından kalkar.
        await AssertStatusAsync(HttpStatusCode.BadRequest, PostAsync(s.Manager, $"{a.Id()}/reopen", new { reason = "" }), "reason");
        var reopened = await OkAsync(PostAsync(s.Manager, $"{a.Id()}/reopen", new { reason = "Oy sayısı yanlış" }));
        Assert.Equal("Open", Text(reopened, "status"));
        var last = Mgmt(reopened).GetProperty("events").EnumerateArray().Last();
        Assert.Equal("Reopened", Text(last, "kind"));
        Assert.Equal("Oy sayısı yanlış", Text(last, "note"));
        await AssertStatusAsync(HttpStatusCode.NotFound, s.Tenant.GetAsync($"{Url}/{a.Id()}"));
        Assert.Equal(JsonValueKind.Null, Item(await GetAsync(s.Ali, a.Id()), 1).GetProperty("result").ValueKind);
        await AssertStatusAsync(HttpStatusCode.Conflict, PostAsync(s.Manager, $"{a.Id()}/cancel", new { reason = "x" }));
        await OkAsync(PostAsync(s.Manager, $"{a.Id()}/complete"));
    }
}
