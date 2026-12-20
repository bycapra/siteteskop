using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Siteteskop.IntegrationTests.Infrastructure;

namespace Siteteskop.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class AnnouncementTests(ApiFixture api)
{
    private sealed record Scenario(Guid SiteId, Guid BlockA, Guid BlockB, HttpClient Admin, HttpClient ResidentA, Guid ResidentAId,
        HttpClient ResidentB, HttpClient NoUnit);

    /// <summary>A ve B blokları; A'da oturan malik, B'de oturan kiracı, bölümü olmayan bir malik.</summary>
    private async Task<Scenario> ScenarioAsync()
    {
        var (siteId, blockA) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var blockB = (await admin.PostOkAsync("/api/blocks", new { name = "B Blok" })).Id();
        var unitA = await TestData.CreateUnitAsync(admin, blockA, "1");
        var unitB = await TestData.CreateUnitAsync(admin, blockB, "1");

        var (resA, resAId) = await ResidentAsync(admin, siteId, "Owner", unitA);
        var (resB, _) = await ResidentAsync(admin, siteId, "Tenant", unitB);
        var (noUnit, _) = await ResidentAsync(admin, siteId, "Owner", null);
        return new Scenario(siteId, blockA, blockB, admin, resA, resAId, resB, noUnit);
    }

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

    private static object Ann(string title, Guid[]? blockIds = null, string? publishAt = null, string? expiresAt = null,
        bool pinned = false, string importance = "Normal") =>
        new { title, body = $"{title} metni.\nİkinci satır.", importance, isPinned = pinned, publishAt, expiresAt, blockIds };

    private static async Task<List<JsonElement>> ListAsync(HttpClient c, string query = "") =>
        (await c.GetFromJsonAsync<JsonElement>($"/api/announcements{query}", ApiFixture.Json)).GetProperty("items").EnumerateArray().ToList();

    private static List<string?> Titles(List<JsonElement> items) => items.Select(i => i.GetProperty("title").GetString()).ToList();

    private static async Task<int> UnreadAsync(HttpClient c) =>
        (await c.GetFromJsonAsync<JsonElement>("/api/announcements/unread-count", ApiFixture.Json)).GetProperty("count").GetInt32();

    private static string Iso(TimeSpan offset) => DateTimeOffset.UtcNow.Add(offset).ToString("O");

    [Fact]
    public async Task Residents_see_site_wide_and_their_block_announcements_only()
    {
        var s = await ScenarioAsync();
        await s.Admin.PostOkAsync("/api/announcements", Ann("Herkese"));
        var toA = await s.Admin.PostOkAsync("/api/announcements", Ann("A blok su kesintisi", [s.BlockA]));
        Assert.Equal("A Blok", toA.GetProperty("blocks")[0].GetProperty("name").GetString());

        Assert.Equal(["A blok su kesintisi", "Herkese"], Titles(await ListAsync(s.ResidentA)));
        Assert.Equal(["Herkese"], Titles(await ListAsync(s.ResidentB)));
        Assert.Equal(["Herkese"], Titles(await ListAsync(s.NoUnit)));
        Assert.Equal(2, (await ListAsync(s.Admin)).Count);

        // Sakin, kendisine gitmeyen duyuruyu doğrudan da açamaz
        Assert.Equal(HttpStatusCode.NotFound, (await s.ResidentB.GetAsync($"/api/announcements/{toA.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.ResidentB.PostAsync($"/api/announcements/{toA.Id()}/read", null)).StatusCode);

        // Sakinlere okuma istatistiği gösterilmez
        var item = (await ListAsync(s.ResidentA)).First();
        Assert.Equal(JsonValueKind.Null, item.GetProperty("readCount").ValueKind);
    }

    [Fact]
    public async Task Scheduled_and_expired_announcements_are_hidden_from_residents()
    {
        var s = await ScenarioAsync();
        await s.Admin.PostOkAsync("/api/announcements", Ann("Yayında"));
        var scheduled = await s.Admin.PostOkAsync("/api/announcements", Ann("Yarın", publishAt: Iso(TimeSpan.FromDays(1))));
        Assert.Equal("Scheduled", scheduled.GetProperty("status").GetString());
        var expired = await s.Admin.PostOkAsync("/api/announcements",
            Ann("Bitti", publishAt: Iso(TimeSpan.FromDays(-3)), expiresAt: Iso(TimeSpan.FromDays(-1))));
        Assert.Equal("Expired", expired.GetProperty("status").GetString());

        Assert.Equal(["Yayında"], Titles(await ListAsync(s.ResidentA)));
        Assert.Equal(3, (await ListAsync(s.Admin)).Count);
        Assert.Equal(["Yarın"], Titles(await ListAsync(s.Admin, "?status=Scheduled")));
        Assert.Equal(["Bitti"], Titles(await ListAsync(s.Admin, "?status=Expired")));
        Assert.Equal(HttpStatusCode.NotFound, (await s.ResidentA.GetAsync($"/api/announcements/{scheduled.Id()}")).StatusCode);

        // Bitiş yayından önce olamaz
        var bad = await s.Admin.PostAsJsonAsync("/api/announcements",
            Ann("Hatalı", publishAt: Iso(TimeSpan.FromDays(2)), expiresAt: Iso(TimeSpan.FromDays(1))), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task Pinned_published_announcement_comes_first()
    {
        var s = await ScenarioAsync();
        await s.Admin.PostOkAsync("/api/announcements", Ann("Eski sabit", publishAt: Iso(TimeSpan.FromDays(-5)), pinned: true));
        await s.Admin.PostOkAsync("/api/announcements", Ann("Yeni", publishAt: Iso(TimeSpan.FromDays(-1))));
        Assert.Equal(["Eski sabit", "Yeni"], Titles(await ListAsync(s.ResidentA)));
    }

    [Fact]
    public async Task Read_tracking_counts_audience_and_lists_readers()
    {
        var s = await ScenarioAsync();
        var all = await s.Admin.PostOkAsync("/api/announcements", Ann("Genel kurul", importance: "Important"));
        var toA = await s.Admin.PostOkAsync("/api/announcements", Ann("A blok", [s.BlockA]));

        Assert.Equal(2, await UnreadAsync(s.ResidentA));
        Assert.Equal(1, await UnreadAsync(s.ResidentB));

        Assert.Equal(HttpStatusCode.NoContent, (await s.ResidentA.PostAsync($"/api/announcements/{all.Id()}/read", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await s.ResidentA.PostAsync($"/api/announcements/{all.Id()}/read", null)).StatusCode);
        Assert.Equal(1, await UnreadAsync(s.ResidentA));
        Assert.Equal(["A blok"], Titles(await ListAsync(s.ResidentA, "?unreadOnly=true")));
        Assert.True((await s.ResidentA.GetFromJsonAsync<JsonElement>($"/api/announcements/{all.Id()}", ApiFixture.Json)).GetProperty("isRead").GetBoolean());

        // Tüm siteye giden: 3 sakin hedefte, 1'i okudu. A bloğuna giden: yalnızca A'daki sakin hedefte.
        var detail = await s.Admin.GetFromJsonAsync<JsonElement>($"/api/announcements/{all.Id()}", ApiFixture.Json);
        Assert.Equal(1, detail.GetProperty("readCount").GetInt32());
        Assert.Equal(3, detail.GetProperty("audienceCount").GetInt32());
        var a = (await ListAsync(s.Admin)).Single(i => i.Id() == toA.Id());
        Assert.Equal(0, a.GetProperty("readCount").GetInt32());
        Assert.Equal(1, a.GetProperty("audienceCount").GetInt32());

        var readers = (await s.Admin.GetFromJsonAsync<JsonElement>($"/api/announcements/{all.Id()}/readers", ApiFixture.Json)).EnumerateArray().ToList();
        Assert.Equal(3, readers.Count);
        var reader = readers.Single(r => r.Id("userId") == s.ResidentAId);
        Assert.NotEqual(JsonValueKind.Null, reader.GetProperty("readAt").ValueKind);
        Assert.Equal("A Blok / 1", reader.GetProperty("units")[0].GetString());
        Assert.Equal(JsonValueKind.Null, readers[0].GetProperty("readAt").ValueKind); // okumayanlar önce

        Assert.Equal(HttpStatusCode.Forbidden, (await s.ResidentA.GetAsync($"/api/announcements/{all.Id()}/readers")).StatusCode);
    }

    [Fact]
    public async Task Staff_can_manage_but_residents_cannot()
    {
        var s = await ScenarioAsync();
        var staff = await TestData.CreateMemberAsync(api, s.SiteId, "Staff");
        var created = await staff.PostOkAsync("/api/announcements", Ann("Görevliden"));
        var id = created.Id();

        Assert.Equal(HttpStatusCode.Forbidden, (await s.ResidentA.PostAsJsonAsync("/api/announcements", Ann("Sakinden"), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await s.ResidentA.PutAsJsonAsync($"/api/announcements/{id}", Ann("X"), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await s.ResidentA.DeleteAsync($"/api/announcements/{id}")).StatusCode);

        var put = await staff.PutAsJsonAsync($"/api/announcements/{id}", Ann("Güncellendi", [s.BlockB], pinned: true, importance: "Urgent"), ApiFixture.Json);
        put.EnsureSuccessStatusCode();
        var updated = await put.ReadJsonAsync();
        Assert.Equal("Urgent", updated.GetProperty("importance").GetString());
        Assert.True(updated.GetProperty("isPinned").GetBoolean());
        Assert.Equal("Test Staff", updated.GetProperty("authorName").GetString());
        Assert.Empty(await ListAsync(s.ResidentA));

        // Başka sitenin bloğu hedeflenemez
        var (_, otherBlock) = await TestData.CreateSiteWithBlockAsync(api);
        var bad = await staff.PostAsJsonAsync("/api/announcements", Ann("Yanlış blok", [otherBlock]), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await staff.DeleteAsync($"/api/announcements/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await staff.GetAsync($"/api/announcements/{id}")).StatusCode);
    }

    private static MultipartFormDataContent Files(params (string Name, byte[] Data)[] files)
    {
        var form = new MultipartFormDataContent();
        foreach (var (name, data) in files)
        {
            var part = new ByteArrayContent(data);
            part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(part, "files", name);
        }
        return form;
    }

    [Fact]
    public async Task Attachments_upload_download_and_limits()
    {
        var s = await ScenarioAsync();
        var a = await s.Admin.PostOkAsync("/api/announcements", Ann("Ekli duyuru"));
        var id = a.Id();
        var pdf = "%PDF-1.4 test"u8.ToArray();

        var up = await s.Admin.PostAsync($"/api/announcements/{id}/attachments", Files(("../../etc/karar tutanağı.pdf", pdf)));
        Assert.Equal(HttpStatusCode.Created, up.StatusCode);
        var att = (await up.ReadJsonAsync())[0];
        Assert.Equal("karar tutanağı.pdf", att.GetProperty("fileName").GetString());
        Assert.Equal("application/pdf", att.GetProperty("contentType").GetString());

        // Sakin indirebilir; içerik aynı, tür sunucunun belirlediği
        var dl = await s.ResidentA.GetAsync($"/api/announcements/{id}/attachments/{att.Id()}");
        Assert.Equal(HttpStatusCode.OK, dl.StatusCode);
        Assert.Equal("application/pdf", dl.Content.Headers.ContentType?.MediaType);
        Assert.Equal(pdf, await dl.Content.ReadAsByteArrayAsync());

        var detail = await s.ResidentA.GetFromJsonAsync<JsonElement>($"/api/announcements/{id}", ApiFixture.Json);
        Assert.Equal(1, detail.GetProperty("attachments").GetArrayLength());

        // Desteklenmeyen tür, sakin yüklemesi, 5 dosya sınırı
        Assert.Equal(HttpStatusCode.BadRequest, (await s.Admin.PostAsync($"/api/announcements/{id}/attachments", Files(("virus.exe", [1, 2])))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await s.ResidentA.PostAsync($"/api/announcements/{id}/attachments", Files(("a.pdf", pdf)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await s.Admin.PostAsync($"/api/announcements/{id}/attachments",
            Files(("1.png", pdf), ("2.png", pdf), ("3.png", pdf), ("4.png", pdf), ("5.png", pdf)))).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await s.Admin.DeleteAsync($"/api/announcements/{id}/attachments/{att.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.ResidentA.GetAsync($"/api/announcements/{id}/attachments/{att.Id()}")).StatusCode);

        // Kendisine gitmeyen duyurunun ekine erişilemez
        var toA = await s.Admin.PostOkAsync("/api/announcements", Ann("A'ya ekli", [s.BlockA]));
        var att2 = (await (await s.Admin.PostAsync($"/api/announcements/{toA.Id()}/attachments", Files(("plan.png", pdf)))).ReadJsonAsync())[0];
        Assert.Equal(HttpStatusCode.OK, (await s.ResidentA.GetAsync($"/api/announcements/{toA.Id()}/attachments/{att2.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.ResidentB.GetAsync($"/api/announcements/{toA.Id()}/attachments/{att2.Id()}")).StatusCode);
    }

    [Fact]
    public async Task Announcements_are_isolated_between_sites()
    {
        var s = await ScenarioAsync();
        var a = await s.Admin.PostOkAsync("/api/announcements", Ann("A sitesi duyurusu"));
        var id = a.Id();
        var att = (await (await s.Admin.PostAsync($"/api/announcements/{id}/attachments", Files(("x.pdf", [1])))).ReadJsonAsync())[0];

        var (otherSite, _) = await TestData.CreateSiteWithBlockAsync(api);
        var otherManager = await TestData.CreateMemberAsync(api, otherSite, "SiteManager");

        Assert.Empty(await ListAsync(otherManager));
        Assert.Equal(HttpStatusCode.NotFound, (await otherManager.GetAsync($"/api/announcements/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherManager.GetAsync($"/api/announcements/{id}/readers")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherManager.PostAsync($"/api/announcements/{id}/read", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherManager.GetAsync($"/api/announcements/{id}/attachments/{att.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherManager.PutAsJsonAsync($"/api/announcements/{id}", Ann("X"), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherManager.PostAsync($"/api/announcements/{id}/attachments", Files(("y.pdf", [1])))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherManager.DeleteAsync($"/api/announcements/{id}/attachments/{att.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherManager.DeleteAsync($"/api/announcements/{id}")).StatusCode);

        // Diğer sitenin başlığıyla istek: üye olmadığı için 403
        otherManager.UseSite(s.SiteId);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherManager.GetAsync($"/api/announcements/{id}")).StatusCode);

        // Hâlâ duruyor
        Assert.Equal(HttpStatusCode.OK, (await s.Admin.GetAsync($"/api/announcements/{id}")).StatusCode);
    }
}
