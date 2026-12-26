using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Siteteskop.IntegrationTests.Infrastructure;

namespace Siteteskop.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class PollTests(ApiFixture api)
{
    private const string Url = "/api/polls";

    /// <summary>Üç bölüm: 1'de malik, 2'de kiracı, 3 boş. Yönetici sakin değildir.</summary>
    private sealed record Scenario(Guid SiteId, Guid[] Units, HttpClient Admin, HttpClient Manager, Guid ManagerId,
        HttpClient Owner, Guid OwnerId, HttpClient Tenant, Guid TenantId);

    private async Task<Scenario> ScenarioAsync()
    {
        var (siteId, block) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var units = new List<Guid>();
        foreach (var n in new[] { "1", "2", "3" })
            units.Add(await TestData.CreateUnitAsync(admin, block, n));
        var (manager, managerId) = await TestData.CreateMemberWithIdAsync(api, siteId, "SiteManager");
        var (owner, ownerId) = await TestData.CreateMemberWithIdAsync(api, siteId, "Owner");
        var (tenant, tenantId) = await TestData.CreateMemberWithIdAsync(api, siteId, "Tenant");
        await LiveInAsync(admin, units[0], ownerId, "Owner");
        await LiveInAsync(admin, units[1], tenantId, "Tenant");
        return new Scenario(siteId, [.. units], admin, manager, managerId, owner, ownerId, tenant, tenantId);
    }

    private static Task LiveInAsync(HttpClient admin, Guid unitId, Guid userId, string type) =>
        admin.PostOkAsync("/api/residents", new { unitId, userId, type });

    private static object Body(string audience = "Residents", string question = "Kapı rengi ne olsun?", double endsInHours = 24,
        string[]? options = null) => new
        {
            question,
            description = "Boya işi haziranda.",
            audience,
            endsAt = DateTimeOffset.UtcNow.AddHours(endsInHours),
            options = options ?? ["Mavi", "Gri"],
        };

    private static async Task<JsonElement> PublishedAsync(HttpClient manager, string audience = "Residents")
    {
        var draft = await manager.PostOkAsync(Url, Body(audience));
        return await manager.PostOkAsync($"{Url}/{draft.Id()}/publish", new { });
    }

    private static Guid Option(JsonElement poll, int index) => poll.GetProperty("options")[index].Id();

    private static Task<HttpResponseMessage> VoteAsync(HttpClient c, Guid pollId, Guid unitId, Guid optionId) =>
        c.PutAsJsonAsync($"{Url}/{pollId}/votes/{unitId}", new { optionId }, ApiFixture.Json);

    private static async Task<JsonElement> GetAsync(HttpClient c, Guid id)
    {
        var res = await c.GetAsync($"{Url}/{id}");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return await res.ReadJsonAsync();
    }

    private static async Task<List<JsonElement>> ListAsync(HttpClient c, string query = "") =>
        (await c.GetFromJsonAsync<JsonElement>($"{Url}{query}", ApiFixture.Json)).GetProperty("items").EnumerateArray().ToList();

    private static async Task<int> PendingAsync(HttpClient c) =>
        (await c.GetFromJsonAsync<JsonElement>($"{Url}/pending-count", ApiFixture.Json)).GetProperty("count").GetInt32();

    private static async Task AssertStatusAsync(HttpStatusCode expected, Task<HttpResponseMessage> request, string? field = null)
    {
        var res = await request;
        Assert.Equal(expected, res.StatusCode);
        if (field is not null)
            Assert.True((await res.ReadJsonAsync()).GetProperty("errors").TryGetProperty(field, out _), $"'{field}' hatası yok");
    }

    private Task ExpireAsync(Guid id) =>
        api.ExecuteSqlAsync("UPDATE polls SET ends_at = now() - interval '1 minute' WHERE id = $1", id);

    private static int Voted(JsonElement poll) => poll.GetProperty("votedUnits").GetInt32();
    private static string? Status(JsonElement poll) => poll.GetProperty("status").GetString();

    [Fact]
    public async Task Draft_publish_vote_and_result()
    {
        var s = await ScenarioAsync();
        var created = await s.Manager.PostAsJsonAsync(Url, Body(), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = await created.ReadJsonAsync();
        var id = draft.Id();
        Assert.Equal("Draft", Status(draft));
        await AssertStatusAsync(HttpStatusCode.NotFound, s.Owner.GetAsync($"{Url}/{id}"));
        Assert.Empty(await ListAsync(s.Owner));

        await s.Manager.PostOkAsync($"{Url}/{id}/publish", new { });
        Assert.True(Assert.Single(await ListAsync(s.Owner)).GetProperty("awaitingMyVote").GetBoolean());
        Assert.Equal(1, await PendingAsync(s.Owner));
        Assert.Equal(0, await PendingAsync(s.Manager));

        var voted = await (await VoteAsync(s.Owner, id, s.Units[0], Option(draft, 0))).ReadJsonAsync();
        Assert.Equal(1, Voted(voted));
        Assert.Equal(2, voted.GetProperty("eligibleUnits").GetInt32());
        Assert.Equal(Option(draft, 0), voted.GetProperty("myUnits")[0].Id("optionId"));
        Assert.Equal(0, await PendingAsync(s.Owner));

        var changed = await (await VoteAsync(s.Owner, id, s.Units[0], Option(draft, 1))).ReadJsonAsync();
        Assert.Equal(1, Voted(changed));

        await ExpireAsync(id);
        var ended = await GetAsync(s.Owner, id);
        Assert.Equal("Ended", Status(ended));
        Assert.Equal(0, ended.GetProperty("options")[0].GetProperty("votes").GetInt32());
        Assert.Equal(1, ended.GetProperty("options")[1].GetProperty("votes").GetInt32());
        Assert.Equal(100m, ended.GetProperty("options")[1].GetProperty("percent").GetDecimal());
        Assert.Single(await ListAsync(s.Owner, "?status=Ended"));
        Assert.Empty(await ListAsync(s.Owner, "?status=Open"));
    }

    [Fact]
    public async Task Counts_are_hidden_until_end()
    {
        var s = await ScenarioAsync();
        var accountant = await TestData.CreateMemberAsync(api, s.SiteId, "Accountant");
        var poll = await PublishedAsync(s.Manager);
        (await VoteAsync(s.Owner, poll.Id(), s.Units[0], Option(poll, 0))).EnsureSuccessStatusCode();

        async Task AssertHiddenAsync()
        {
            foreach (var c in new[] { s.Manager, accountant, s.Owner })
                foreach (var o in (await GetAsync(c, poll.Id())).GetProperty("options").EnumerateArray())
                {
                    Assert.Equal(JsonValueKind.Null, o.GetProperty("votes").ValueKind);
                    Assert.Equal(JsonValueKind.Null, o.GetProperty("percent").ValueKind);
                }
        }

        await AssertHiddenAsync();
        await s.Manager.PostOkAsync($"{Url}/{poll.Id()}/cancel", new { });
        await AssertHiddenAsync();
    }

    [Fact]
    public async Task Responses_never_map_units_to_options()
    {
        var s = await ScenarioAsync();
        await LiveInAsync(s.Admin, s.Units[2], s.OwnerId, "Owner");
        var poll = await PublishedAsync(s.Manager);
        var id = poll.Id();
        (await VoteAsync(s.Owner, id, s.Units[0], Option(poll, 0))).EnsureSuccessStatusCode();
        (await VoteAsync(s.Owner, id, s.Units[2], Option(poll, 0))).EnsureSuccessStatusCode();
        (await VoteAsync(s.Tenant, id, s.Units[1], Option(poll, 1))).EnsureSuccessStatusCode();
        await s.Manager.PostOkAsync($"{Url}/{id}/close", new { });

        foreach (var path in new[] { $"{Url}/{id}", Url })
        {
            var body = await s.Manager.GetStringAsync(path);
            foreach (var secret in s.Units.Append(s.OwnerId).Append(s.TenantId))
                Assert.DoesNotContain(secret.ToString(), body);
        }
        var tenantBody = await s.Tenant.GetStringAsync($"{Url}/{id}");
        Assert.Contains(s.Units[1].ToString(), tenantBody);
        Assert.DoesNotContain(s.Units[0].ToString(), tenantBody);
        Assert.DoesNotContain(s.Units[2].ToString(), tenantBody);
    }

    [Fact]
    public async Task Audience_follows_residency_not_role()
    {
        var s = await ScenarioAsync();
        var staff = await TestData.CreateMemberAsync(api, s.SiteId, "Staff");
        var owners = await PublishedAsync(s.Manager, "Owners");
        foreach (var c in new[] { s.Tenant, staff })
        {
            await AssertStatusAsync(HttpStatusCode.NotFound, c.GetAsync($"{Url}/{owners.Id()}"));
            await AssertStatusAsync(HttpStatusCode.NotFound, VoteAsync(c, owners.Id(), s.Units[1], Option(owners, 0)));
            Assert.Empty(await ListAsync(c));
        }
        Assert.Equal(1, (await GetAsync(s.Owner, owners.Id())).GetProperty("eligibleUnits").GetInt32());

        var all = await PublishedAsync(s.Manager);
        await AssertStatusAsync(HttpStatusCode.OK, VoteAsync(s.Tenant, all.Id(), s.Units[1], Option(all, 0)));
        await AssertStatusAsync(HttpStatusCode.NotFound, staff.GetAsync($"{Url}/{all.Id()}"));
    }

    [Fact]
    public async Task Manager_votes_only_as_owner()
    {
        var s = await ScenarioAsync();
        var poll = await PublishedAsync(s.Manager);
        Assert.Equal(0, (await GetAsync(s.Manager, poll.Id())).GetProperty("myUnits").GetArrayLength());
        await AssertStatusAsync(HttpStatusCode.Forbidden, VoteAsync(s.Manager, poll.Id(), s.Units[2], Option(poll, 0)));

        await LiveInAsync(s.Admin, s.Units[2], s.ManagerId, "Owner");
        await AssertStatusAsync(HttpStatusCode.OK, VoteAsync(s.Manager, poll.Id(), s.Units[2], Option(poll, 0)));
        await AssertStatusAsync(HttpStatusCode.Forbidden, VoteAsync(s.Manager, poll.Id(), s.Units[0], Option(poll, 0)));
    }

    private static JsonElement MyUnit(JsonElement poll) => Assert.Single(poll.GetProperty("myUnits").EnumerateArray());

    /// <summary>Yönetici kendini oylamadan sonra bir daireye bağlayarak o dairenin oyunu okuyamamalı.</summary>
    [Fact]
    public async Task Choice_is_hidden_from_someone_linked_after_the_vote()
    {
        var s = await ScenarioAsync();
        var ended = await PublishedAsync(s.Manager);
        var cancelled = await PublishedAsync(s.Manager);
        var open = await PublishedAsync(s.Manager);
        foreach (var p in new[] { ended, cancelled, open })
            (await VoteAsync(s.Owner, p.Id(), s.Units[0], Option(p, 0))).EnsureSuccessStatusCode();

        await LiveInAsync(s.Admin, s.Units[0], s.ManagerId, "Owner");
        await s.Manager.PostOkAsync($"{Url}/{ended.Id()}/close", new { });
        await s.Manager.PostOkAsync($"{Url}/{cancelled.Id()}/cancel", new { });

        foreach (var p in new[] { ended, cancelled, open })
        {
            var hidden = MyUnit(await GetAsync(s.Manager, p.Id()));
            Assert.True(hidden.GetProperty("voted").GetBoolean());
            Assert.Equal(JsonValueKind.Null, hidden.GetProperty("optionId").ValueKind);
            Assert.Equal(Option(p, 0), MyUnit(await GetAsync(s.Owner, p.Id())).Id("optionId"));
        }

        // Kendi verdiği oyu görür; ondan önce bağlı olan malik de dairenin yeni seçimini görür.
        var mine = await (await VoteAsync(s.Manager, open.Id(), s.Units[0], Option(open, 1))).ReadJsonAsync();
        Assert.Equal(Option(open, 1), MyUnit(mine).Id("optionId"));
        Assert.Equal(Option(open, 1), MyUnit(await GetAsync(s.Owner, open.Id())).Id("optionId"));
    }

    /// <summary>Kiracı dairesini satın alınca aynı bölümde iki güncel kaydı olabilir; tek oy, tek kart.</summary>
    [Fact]
    public async Task Two_current_records_for_one_unit_are_one_vote()
    {
        var s = await ScenarioAsync();
        await api.ExecuteSqlAsync("UPDATE unit_residents SET move_out_date = current_date + 30 WHERE unit_id = $1 AND user_id = $2",
            s.Units[1], s.TenantId);
        await LiveInAsync(s.Admin, s.Units[1], s.TenantId, "Owner");
        var poll = await PublishedAsync(s.Manager);
        Assert.Equal(s.Units[1], MyUnit(await GetAsync(s.Tenant, poll.Id())).Id("unitId"));
    }

    [Fact]
    public async Task Owner_of_two_units_votes_for_each()
    {
        var s = await ScenarioAsync();
        await LiveInAsync(s.Admin, s.Units[2], s.OwnerId, "Owner");
        var poll = await PublishedAsync(s.Manager, "Owners");
        Assert.Equal(2, (await GetAsync(s.Owner, poll.Id())).GetProperty("myUnits").GetArrayLength());

        (await VoteAsync(s.Owner, poll.Id(), s.Units[0], Option(poll, 0))).EnsureSuccessStatusCode();
        Assert.True((await ListAsync(s.Owner))[0].GetProperty("awaitingMyVote").GetBoolean());
        Assert.Equal(1, await PendingAsync(s.Owner));

        (await VoteAsync(s.Owner, poll.Id(), s.Units[2], Option(poll, 1))).EnsureSuccessStatusCode();
        Assert.False((await ListAsync(s.Owner))[0].GetProperty("awaitingMyVote").GetBoolean());
        Assert.Equal(2, Voted(await GetAsync(s.Owner, poll.Id())));
    }

    [Fact]
    public async Task Simultaneous_votes_leave_one_vote()
    {
        var s = await ScenarioAsync();
        await LiveInAsync(s.Admin, s.Units[0], s.TenantId, "Tenant");
        var poll = await PublishedAsync(s.Manager);
        var results = await Task.WhenAll(
            VoteAsync(s.Owner, poll.Id(), s.Units[0], Option(poll, 0)),
            VoteAsync(s.Tenant, poll.Id(), s.Units[0], Option(poll, 1)));
        Assert.All(results, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(1, Voted(await GetAsync(s.Manager, poll.Id())));
    }

    [Fact]
    public async Task Vote_survives_move_out()
    {
        var s = await ScenarioAsync();
        var poll = await PublishedAsync(s.Manager, "Owners");
        (await VoteAsync(s.Owner, poll.Id(), s.Units[0], Option(poll, 0))).EnsureSuccessStatusCode();

        var members = await s.Admin.GetFromJsonAsync<JsonElement>("/api/members?pageSize=100", ApiFixture.Json);
        var list = members.ValueKind == JsonValueKind.Array ? members : members.GetProperty("items");
        var membership = list.EnumerateArray().Single(m => m.Id("userId") == s.OwnerId);
        await AssertStatusAsync(HttpStatusCode.NoContent, s.Admin.DeleteAsync($"/api/members/{membership.Id("membershipId")}"));

        var seen = await GetAsync(s.Manager, poll.Id());
        Assert.Equal(1, Voted(seen));
        Assert.Equal(1, seen.GetProperty("eligibleUnits").GetInt32());
        await AssertStatusAsync(HttpStatusCode.Forbidden, s.Owner.GetAsync($"{Url}/{poll.Id()}"));
    }

    /// <summary>Toplamı hem ayrıntıda hem listede doğrular.</summary>
    private static async Task AssertEligibleAsync(int expected, HttpClient c, Guid id)
    {
        Assert.Equal(expected, (await GetAsync(c, id)).GetProperty("eligibleUnits").GetInt32());
        Assert.Equal(expected, (await ListAsync(c)).Single(p => p.Id() == id).GetProperty("eligibleUnits").GetInt32());
    }

    [Fact]
    public async Task Unit_linked_after_the_end_does_not_change_the_total()
    {
        var s = await ScenarioAsync();
        await api.ExecuteSqlAsync("UPDATE unit_residents SET created_at = now() - interval '1 day' WHERE site_id = $1", s.SiteId);
        var expired = await PublishedAsync(s.Manager);
        var closed = await PublishedAsync(s.Manager);
        var cancelled = await PublishedAsync(s.Manager);
        var open = await PublishedAsync(s.Manager);
        await ExpireAsync(expired.Id());
        await s.Manager.PostOkAsync($"{Url}/{closed.Id()}/close", new { });
        await s.Manager.PostOkAsync($"{Url}/{cancelled.Id()}/cancel", new { });

        await LiveInAsync(s.Admin, s.Units[2], s.OwnerId, "Owner");

        foreach (var p in new[] { expired, closed, cancelled })
            await AssertEligibleAsync(2, s.Manager, p.Id());
        await AssertEligibleAsync(3, s.Manager, open.Id());
    }

    [Fact]
    public async Task Moving_out_after_the_end_does_not_change_the_total()
    {
        var s = await ScenarioAsync();
        await api.ExecuteSqlAsync("UPDATE unit_residents SET created_at = now() - interval '9 days' WHERE site_id = $1", s.SiteId);
        var ended = await PublishedAsync(s.Manager);
        var earlier = await PublishedAsync(s.Manager);
        var open = await PublishedAsync(s.Manager);
        await api.ExecuteSqlAsync("UPDATE polls SET closed_at = now() - interval '3 days' WHERE id = $1", ended.Id());
        await api.ExecuteSqlAsync("UPDATE polls SET closed_at = now() - interval '7 days' WHERE id = $1", earlier.Id());
        // Malik 5 gün önce, kiracı dün çıktı: 3 gün önce biten ankette yalnız kiracı, 7 gün önce bitende ikisi de sayılır.
        await api.ExecuteSqlAsync("UPDATE unit_residents SET move_out_date = current_date - 5 WHERE unit_id = $1", s.Units[0]);
        await api.ExecuteSqlAsync("UPDATE unit_residents SET move_out_date = current_date - 1 WHERE unit_id = $1", s.Units[1]);

        await AssertEligibleAsync(1, s.Manager, ended.Id());
        await AssertEligibleAsync(2, s.Manager, earlier.Id());
        await AssertEligibleAsync(0, s.Manager, open.Id());
    }

    [Fact]
    public async Task Vote_after_end_is_rejected()
    {
        var s = await ScenarioAsync();
        var expired = await PublishedAsync(s.Manager);
        await ExpireAsync(expired.Id());
        var closed = await PublishedAsync(s.Manager);
        Assert.Equal("Ended", Status(await s.Manager.PostOkAsync($"{Url}/{closed.Id()}/close", new { })));
        var cancelled = await PublishedAsync(s.Manager);
        Assert.Equal("Cancelled", Status(await s.Manager.PostOkAsync($"{Url}/{cancelled.Id()}/cancel", new { })));

        foreach (var p in new[] { expired, closed, cancelled })
            await AssertStatusAsync(HttpStatusCode.Conflict, VoteAsync(s.Owner, p.Id(), s.Units[0], Option(p, 0)));
        Assert.Equal("Cancelled", Status(await GetAsync(s.Owner, cancelled.Id())));
        Assert.Equal(0, await PendingAsync(s.Owner));
    }

    [Fact]
    public async Task Ended_poll_without_votes()
    {
        var s = await ScenarioAsync();
        var poll = await PublishedAsync(s.Manager);
        await ExpireAsync(poll.Id());
        foreach (var o in (await GetAsync(s.Manager, poll.Id())).GetProperty("options").EnumerateArray())
        {
            Assert.Equal(0, o.GetProperty("votes").GetInt32());
            Assert.Equal(0m, o.GetProperty("percent").GetDecimal());
        }
    }

    [Fact]
    public async Task Draft_can_be_edited_and_deleted()
    {
        var s = await ScenarioAsync();
        var draft = await s.Manager.PostOkAsync(Url, Body());
        var res = await s.Manager.PutAsJsonAsync($"{Url}/{draft.Id()}",
            Body("Owners", "Yeni soru?", 48, ["Evet", "Hayır", "Fark etmez"]), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var poll = await res.ReadJsonAsync();
        Assert.Equal("Yeni soru?", poll.GetProperty("question").GetString());
        Assert.Equal(["Evet", "Hayır", "Fark etmez"],
            poll.GetProperty("options").EnumerateArray().Select(o => o.GetProperty("text").GetString()!));
        await AssertStatusAsync(HttpStatusCode.NoContent, s.Manager.DeleteAsync($"{Url}/{draft.Id()}"));
        await AssertStatusAsync(HttpStatusCode.NotFound, s.Manager.GetAsync($"{Url}/{draft.Id()}"));
    }

    [Fact]
    public async Task Published_poll_is_locked()
    {
        var s = await ScenarioAsync();
        var draft = await s.Manager.PostOkAsync(Url, Body());
        await AssertStatusAsync(HttpStatusCode.Conflict, s.Manager.PostAsync($"{Url}/{draft.Id()}/cancel", null));

        var poll = await PublishedAsync(s.Manager);
        var url = $"{Url}/{poll.Id()}";
        await AssertStatusAsync(HttpStatusCode.Conflict, s.Manager.PutAsJsonAsync(url, Body(), ApiFixture.Json));
        await AssertStatusAsync(HttpStatusCode.Conflict, s.Manager.DeleteAsync(url));
        await AssertStatusAsync(HttpStatusCode.Conflict, s.Manager.PostAsync($"{url}/publish", null));

        Task<HttpResponseMessage> EndAsync(double hours) =>
            s.Manager.PutAsJsonAsync($"{url}/end", new { endsAt = DateTimeOffset.UtcNow.AddHours(hours) }, ApiFixture.Json);
        await AssertStatusAsync(HttpStatusCode.OK, EndAsync(72));
        await AssertStatusAsync(HttpStatusCode.BadRequest, EndAsync(48), "endsAt");
        await AssertStatusAsync(HttpStatusCode.OK, s.Manager.PostAsync($"{url}/close", null));
        await AssertStatusAsync(HttpStatusCode.Conflict, EndAsync(96));
        await AssertStatusAsync(HttpStatusCode.Conflict, s.Manager.PostAsync($"{url}/close", null));
        await AssertStatusAsync(HttpStatusCode.Conflict, s.Manager.PostAsync($"{url}/cancel", null));
    }

    [Fact]
    public async Task Validation()
    {
        var s = await ScenarioAsync();
        Task<HttpResponseMessage> PostAsync(object body) => s.Manager.PostAsJsonAsync(Url, body, ApiFixture.Json);
        await AssertStatusAsync(HttpStatusCode.BadRequest, PostAsync(Body(question: "  ")), "question");
        await AssertStatusAsync(HttpStatusCode.BadRequest, PostAsync(Body(options: ["Tek"])), "options");
        await AssertStatusAsync(HttpStatusCode.BadRequest,
            PostAsync(Body(options: [.. Enumerable.Range(1, 11).Select(i => $"S{i}")])), "options");
        await AssertStatusAsync(HttpStatusCode.BadRequest, PostAsync(Body(options: [" Evet", "evet"])), "options");
        await AssertStatusAsync(HttpStatusCode.BadRequest, PostAsync(Body(options: ["Evet", " "])), "options");
        await AssertStatusAsync(HttpStatusCode.BadRequest, PostAsync(Body(endsInHours: -1)), "endsAt");
        await AssertStatusAsync(HttpStatusCode.BadRequest, PostAsync(new { question = "Soru?" }), "options");

        var draft = await s.Manager.PostOkAsync(Url, Body());
        await ExpireAsync(draft.Id());
        await AssertStatusAsync(HttpStatusCode.BadRequest, s.Manager.PostAsync($"{Url}/{draft.Id()}/publish", null), "endsAt");

        var one = await PublishedAsync(s.Manager);
        var two = await PublishedAsync(s.Manager);
        await AssertStatusAsync(HttpStatusCode.BadRequest, VoteAsync(s.Owner, one.Id(), s.Units[0], Option(two, 0)), "optionId");
    }

    [Fact]
    public async Task Write_permissions()
    {
        var s = await ScenarioAsync();
        var accountant = await TestData.CreateMemberAsync(api, s.SiteId, "Accountant");
        var staff = await TestData.CreateMemberAsync(api, s.SiteId, "Staff");
        var draft = await s.Manager.PostOkAsync(Url, Body());
        var url = $"{Url}/{draft.Id()}";
        foreach (var c in new[] { accountant, staff, s.Owner })
        {
            await AssertStatusAsync(HttpStatusCode.Forbidden, c.PostAsJsonAsync(Url, Body(), ApiFixture.Json));
            await AssertStatusAsync(HttpStatusCode.Forbidden, c.PutAsJsonAsync(url, Body(), ApiFixture.Json));
            await AssertStatusAsync(HttpStatusCode.Forbidden, c.DeleteAsync(url));
            await AssertStatusAsync(HttpStatusCode.Forbidden,
                c.PutAsJsonAsync($"{url}/end", new { endsAt = DateTimeOffset.UtcNow.AddDays(9) }, ApiFixture.Json));
            foreach (var action in new[] { "publish", "close", "cancel" })
                await AssertStatusAsync(HttpStatusCode.Forbidden, c.PostAsync($"{url}/{action}", null));
        }
        Assert.Equal("Draft", Status(await GetAsync(accountant, draft.Id())));
    }

    [Fact]
    public async Task Unit_with_vote_cannot_be_deleted()
    {
        var s = await ScenarioAsync();
        var poll = await PublishedAsync(s.Manager);
        (await VoteAsync(s.Owner, poll.Id(), s.Units[0], Option(poll, 0))).EnsureSuccessStatusCode();
        await AssertStatusAsync(HttpStatusCode.Conflict, s.Admin.DeleteAsync($"/api/units/{s.Units[0]}"));
        await AssertStatusAsync(HttpStatusCode.NoContent, s.Admin.DeleteAsync($"/api/units/{s.Units[2]}"));
    }

    [Fact]
    public async Task Isolation()
    {
        var s = await ScenarioAsync();
        var poll = await PublishedAsync(s.Manager);
        var other = await ScenarioAsync();
        var url = $"{Url}/{poll.Id()}";
        await AssertStatusAsync(HttpStatusCode.NotFound, other.Manager.GetAsync(url));
        await AssertStatusAsync(HttpStatusCode.NotFound, other.Manager.PutAsJsonAsync(url, Body(), ApiFixture.Json));
        await AssertStatusAsync(HttpStatusCode.NotFound, other.Manager.DeleteAsync(url));
        await AssertStatusAsync(HttpStatusCode.NotFound,
            other.Manager.PutAsJsonAsync($"{url}/end", new { endsAt = DateTimeOffset.UtcNow.AddDays(9) }, ApiFixture.Json));
        foreach (var action in new[] { "publish", "close", "cancel" })
            await AssertStatusAsync(HttpStatusCode.NotFound, other.Manager.PostAsync($"{url}/{action}", null));
        await AssertStatusAsync(HttpStatusCode.NotFound, VoteAsync(other.Owner, poll.Id(), other.Units[0], Option(poll, 0)));
        Assert.Empty(await ListAsync(other.Manager));
    }
}
