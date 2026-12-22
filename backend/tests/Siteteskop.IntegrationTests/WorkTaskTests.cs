using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Siteteskop.IntegrationTests.Infrastructure;
using Siteteskop.Shared.Domain;

namespace Siteteskop.IntegrationTests;

/// <summary>Görev tanımları: oluşturma, doğrulama, yetki, kural sürümleri, pasife alma, silme, izolasyon.</summary>
[Collection(ApiCollection.Name)]
public sealed class WorkTaskTests(ApiFixture api)
{
    internal const string Base = "/api/work-tasks";
    private static DateOnly Today => SiteClock.Today();
    internal static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd");

    internal static object Weekly(Guid? assignee, params int[] days) =>
        new { title = "Merdiven temizliği", kind = "Calendar", frequency = "Weekly", weekdays = days, assigneeUserId = assignee };

    internal static async Task<Guid> CreateAsync(HttpClient client, object body) => (await client.PostOkAsync(Base, body)).Id();

    private static async Task<string?> ErrorAsync(HttpResponseMessage res, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var errors = (await res.ReadJsonAsync()).GetProperty("errors");
        return errors.TryGetProperty(field, out var f) ? f[0].GetString() : null;
    }

    [Fact]
    public async Task Manager_creates_weekly_task()
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        var manager = await TestData.CreateMemberAsync(api, siteId, "SiteManager");
        var (_, staffId) = await TestData.CreateMemberWithIdAsync(api, siteId, "Staff", "Ahmet Görevli");

        var res = await manager.PostAsJsonAsync(Base, Weekly(staffId, 1, 4), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var id = (await res.ReadJsonAsync()).Id();

        var detail = await (await manager.GetAsync($"{Base}/{id}")).ReadJsonAsync();
        var task = detail.GetProperty("task");
        Assert.Equal("Calendar", task.GetProperty("kind").GetString());
        Assert.Equal([1, 4], task.GetProperty("schedule").GetProperty("weekdays").EnumerateArray().Select(e => e.GetInt32()));
        Assert.Equal("Ahmet Görevli", task.GetProperty("assigneeName").GetString());
    }

    [Fact]
    public async Task Validation_messages()
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        async Task<string?> Post(object body, string field) =>
            await ErrorAsync(await admin.PostAsJsonAsync(Base, body, ApiFixture.Json), field);

        Assert.Equal("Görev başlığı zorunludur.", await Post(new { title = " ", kind = "Calendar", frequency = "Daily" }, "title"));
        Assert.Equal("En az bir gün seçin.", await Post(new { title = "X", kind = "Calendar", frequency = "Weekly", weekdays = Array.Empty<int>() }, "weekdays"));
        Assert.Equal("Ayın günü 1 ile 31 arasında olmalıdır.", await Post(new { title = "X", kind = "Calendar", frequency = "Monthly", monthDay = 32 }, "monthDay"));
        Assert.Equal("Aralık 1 ile 365 gün arasında olmalıdır.", await Post(new { title = "X", kind = "Interval", intervalDays = 0 }, "intervalDays"));
        Assert.Equal("Başlangıç tarihi geçmişte olamaz.", await Post(new { title = "X", kind = "Calendar", frequency = "Daily", startDate = Iso(Today.AddDays(-1)) }, "startDate"));
        Assert.Equal("Bitiş tarihi başlangıçtan önce olamaz.", await Post(new { title = "X", kind = "Calendar", frequency = "Daily", startDate = Iso(Today.AddDays(5)), endDate = Iso(Today.AddDays(2)) }, "endDate"));
        Assert.Equal("Bitiş tarihi zorunludur.", await Post(new { title = "X", kind = "OneOff" }, "dueDate"));
    }

    [Fact]
    public async Task Assign_resident_rejected()
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var (_, ownerId) = await TestData.CreateMemberWithIdAsync(api, siteId, "Owner");
        Assert.Equal("Seçilen kişi bu sitenin aktif yöneticisi ya da görevlisi değil.",
            await ErrorAsync(await admin.PostAsJsonAsync(Base, Weekly(ownerId, 1), ApiFixture.Json), "assigneeUserId"));
    }

    [Fact]
    public async Task Roles()
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        var staff = await TestData.CreateMemberAsync(api, siteId, "Staff");
        var accountant = await TestData.CreateMemberAsync(api, siteId, "Accountant");
        var owner = await TestData.CreateMemberAsync(api, siteId, "Owner");

        Assert.Equal(HttpStatusCode.Forbidden, (await staff.PostAsJsonAsync(Base, Weekly(null, 1), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await accountant.GetAsync(Base)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await accountant.PostAsJsonAsync(Base, Weekly(null, 1), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync(Base)).StatusCode);
    }

    [Fact]
    public async Task Edit_schedule_keeps_history()
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var id = await CreateAsync(admin, Weekly(null, 1));
        await api.ExecuteSqlAsync("UPDATE work_task_schedules SET valid_from = $1 WHERE task_id = $2", Today.AddDays(-14), id);

        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Base}/{id}", Weekly(null, 2, 5), ApiFixture.Json)).StatusCode);
        var versions = (await (await admin.GetAsync($"{Base}/{id}")).ReadJsonAsync()).GetProperty("versions");
        Assert.Equal(2, versions.GetArrayLength());
        Assert.Equal(Iso(Today), versions[0].GetProperty("validTo").GetString());

        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Base}/{id}", Weekly(null, 3), ApiFixture.Json)).StatusCode);
        versions = (await (await admin.GetAsync($"{Base}/{id}")).ReadJsonAsync()).GetProperty("versions");
        Assert.Equal(2, versions.GetArrayLength());
        Assert.Equal([3], versions[1].GetProperty("weekdays").EnumerateArray().Select(e => e.GetInt32()));
    }

    [Fact]
    public async Task Deactivate_activate()
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var id = await CreateAsync(admin, Weekly(null, 1));
        await api.ExecuteSqlAsync("UPDATE work_task_schedules SET valid_from = $1 WHERE task_id = $2", Today.AddDays(-3), id);

        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{Base}/{id}/deactivate", null)).StatusCode);
        var d = await (await admin.GetAsync($"{Base}/{id}")).ReadJsonAsync();
        Assert.False(d.GetProperty("task").GetProperty("isActive").GetBoolean());
        Assert.Equal(Iso(Today), d.GetProperty("versions")[0].GetProperty("validTo").GetString());

        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{Base}/{id}/activate", null)).StatusCode);
        d = await (await admin.GetAsync($"{Base}/{id}")).ReadJsonAsync();
        Assert.True(d.GetProperty("task").GetProperty("isActive").GetBoolean());
        Assert.Equal(Iso(Today), d.GetProperty("versions")[1].GetProperty("validFrom").GetString());
    }

    [Fact]
    public async Task Delete_rules()
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var empty = await CreateAsync(admin, Weekly(null, 1));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{Base}/{empty}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{Base}/{empty}")).StatusCode);

        var used = await CreateAsync(admin, new { title = "Sulama", kind = "Calendar", frequency = "Daily" });
        await api.ExecuteSqlAsync(
            "INSERT INTO work_task_records (id, site_id, task_id, occurrence_date, kind, done_on, by_user_id, created_at, is_deleted) " +
            "VALUES (gen_random_uuid(), $1, $2, $3, 'Done', $3, (SELECT id FROM users LIMIT 1), now(), false)", siteId, used, Today);
        var res = await admin.DeleteAsync($"{Base}/{used}");
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("Kaydı olan görev silinemez; pasife alın.", (await res.ReadJsonAsync()).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Isolation()
    {
        var (siteA, _) = await TestData.CreateSiteWithBlockAsync(api);
        var (siteB, _) = await TestData.CreateSiteWithBlockAsync(api);
        var idB = await CreateAsync(await api.LoginAsAdminAsync(siteB), Weekly(null, 1));
        var managerA = await TestData.CreateMemberAsync(api, siteA, "SiteManager");

        Assert.Equal(HttpStatusCode.NotFound, (await managerA.GetAsync($"{Base}/{idB}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await managerA.PutAsJsonAsync($"{Base}/{idB}", Weekly(null, 2), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await managerA.DeleteAsync($"{Base}/{idB}")).StatusCode);
        managerA.UseSite(siteB);
        Assert.Equal(HttpStatusCode.Forbidden, (await managerA.GetAsync(Base)).StatusCode);
    }
}
