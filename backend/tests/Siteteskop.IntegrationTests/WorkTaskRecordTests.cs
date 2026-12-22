using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Siteteskop.IntegrationTests.Infrastructure;
using Siteteskop.Shared.Domain;
using static Siteteskop.IntegrationTests.WorkTaskTests;

namespace Siteteskop.IntegrationTests;

/// <summary>İşaretleme, atlama, geri alma, ekler; Bugün, Geçmiş ve özet uçları.</summary>
[Collection(ApiCollection.Name)]
public sealed class WorkTaskRecordTests(ApiFixture api)
{
    private static DateOnly Today => SiteClock.Today();

    private static readonly object Daily = new { title = "Bahçe sulama", kind = "Calendar", frequency = "Daily" };

    private async Task BackdateAsync(Guid taskId, int days) =>
        await api.ExecuteSqlAsync("UPDATE work_task_schedules SET valid_from = $1 WHERE task_id = $2", Today.AddDays(-days), taskId);

    private static Task<HttpResponseMessage> MarkAsync(HttpClient c, Guid id, string kind = "Done", DateOnly? date = null, string? note = null) =>
        c.PostAsJsonAsync($"{Base}/{id}/records", new { date = date is { } d ? Iso(d) : null, kind, note }, ApiFixture.Json);

    private static async Task<JsonElement> TodayAsync(HttpClient c, bool mine = false) =>
        (await (await c.GetAsync($"{Base}/today?mine={mine.ToString().ToLowerInvariant()}")).ReadJsonAsync()).GetProperty("items");

    private static IEnumerable<JsonElement> Of(JsonElement items, Guid taskId) =>
        items.EnumerateArray().Where(i => i.GetProperty("taskId").GetGuid() == taskId);

    private static async Task<string?> DetailAsync(HttpResponseMessage res) =>
        (await res.ReadJsonAsync()).GetProperty("detail").GetString();

    private static async Task<string?> FieldErrorAsync(HttpResponseMessage res, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        return (await res.ReadJsonAsync()).GetProperty("errors").GetProperty(field)[0].GetString();
    }

    private async Task<(Guid SiteId, HttpClient Admin, HttpClient Staff, Guid StaffId)> SiteAsync()
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var (staff, staffId) = await TestData.CreateMemberWithIdAsync(api, siteId, "Staff", "Ahmet Görevli");
        return (siteId, admin, staff, staffId);
    }

    [Fact]
    public async Task Staff_marks_today_done()
    {
        var (_, admin, staff, _) = await SiteAsync();
        var id = await CreateAsync(admin, Daily);
        Assert.Equal(HttpStatusCode.Created, (await MarkAsync(staff, id)).StatusCode);

        var row = Of(await TodayAsync(staff), id).Single();
        Assert.Equal("Done", row.GetProperty("status").GetString());
        Assert.Equal("Ahmet Görevli", row.GetProperty("record").GetProperty("byName").GetString());
        var summary = await (await staff.GetAsync($"{Base}/summary")).ReadJsonAsync();
        Assert.Equal(1, summary.GetProperty("todayDone").GetInt32());
        Assert.Equal(1, summary.GetProperty("todayTotal").GetInt32());
    }

    [Fact]
    public async Task SuperAdmin_mark_shows_real_name()
    {
        var (_, admin, _, _) = await SiteAsync();
        var id = await CreateAsync(admin, Daily);
        var rec = await (await MarkAsync(admin, id)).ReadJsonAsync();
        var me = await (await admin.GetAsync("/api/auth/me")).ReadJsonAsync();
        Assert.Equal(me.GetProperty("fullName").GetString(), rec.GetProperty("byName").GetString());
    }

    [Fact]
    public async Task Today_uses_site_clock()
    {
        var (_, admin, _, _) = await SiteAsync();
        var today = await (await admin.GetAsync($"{Base}/today")).ReadJsonAsync();
        Assert.Equal(Iso(Today), today.GetProperty("date").GetString());
    }

    [Fact]
    public async Task Late_mark_and_limits()
    {
        var (_, admin, staff, _) = await SiteAsync();
        var id = await CreateAsync(admin, Daily);
        await BackdateAsync(id, 3);

        Assert.Equal(HttpStatusCode.Created, (await MarkAsync(staff, id, date: Today.AddDays(-2))).StatusCode);
        var detail = await (await admin.GetAsync($"{Base}/{id}")).ReadJsonAsync();
        var row = detail.GetProperty("recent").EnumerateArray().Single(r => r.GetProperty("date").GetString() == Iso(Today.AddDays(-2)));
        Assert.Equal("Late", row.GetProperty("status").GetString());

        Assert.Equal("İleri bir tarih işaretlenemez.", await FieldErrorAsync(await MarkAsync(staff, id, date: Today.AddDays(1)), "date"));
        await BackdateAsync(id, 40);
        Assert.Equal("En çok 30 gün öncesinin işi işaretlenebilir.",
            await FieldErrorAsync(await MarkAsync(staff, id, date: Today.AddDays(-31)), "date"));

        var notMonday = Today.DayOfWeek == DayOfWeek.Monday ? Today.AddDays(-1) : Today;
        var weekly = await CreateAsync(admin, Weekly(null, 1));
        await BackdateAsync(weekly, 10);
        Assert.Equal("Bu tarihte yapılacak bir iş yok.", await FieldErrorAsync(await MarkAsync(staff, weekly, date: notMonday), "date"));
    }

    [Fact]
    public async Task Concurrent_mark_one_wins()
    {
        var (siteId, admin, staff, _) = await SiteAsync();
        var other = await TestData.CreateMemberAsync(api, siteId, "Staff");
        var id = await CreateAsync(admin, Daily);
        var results = await Task.WhenAll(MarkAsync(staff, id), MarkAsync(other, id));
        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], results.Select(r => r.StatusCode).Order());
        Assert.Equal("Bu iş zaten işaretlenmiş.", await DetailAsync(results.Single(r => r.StatusCode == HttpStatusCode.Conflict)));
    }

    [Fact]
    public async Task Interval_concurrent_mark_one_wins()
    {
        var (siteId, admin, staff, _) = await SiteAsync();
        var other = await TestData.CreateMemberAsync(api, siteId, "Staff");
        var id = await CreateAsync(admin, new { title = "Havuz filtresi", kind = "Interval", intervalDays = 7 });
        var results = await Task.WhenAll(MarkAsync(staff, id, date: Today), MarkAsync(other, id, date: Today));
        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], results.Select(r => r.StatusCode).Order());
        var task = (await (await admin.GetAsync($"{Base}/{id}")).ReadJsonAsync()).GetProperty("task");
        Assert.Equal(Iso(Today.AddDays(7)), task.GetProperty("nextDate").GetString());
    }

    [Fact]
    public async Task Marked_today_survives_deactivation()
    {
        var (_, admin, staff, _) = await SiteAsync();
        var daily = await CreateAsync(admin, Daily);
        await BackdateAsync(daily, 3);
        Assert.Equal(HttpStatusCode.Created, (await MarkAsync(staff, daily)).StatusCode);
        var oneOff = await CreateAsync(admin, new { title = "Oluk temizliği", kind = "OneOff", dueDate = Iso(Today.AddDays(2)) });
        Assert.Equal(HttpStatusCode.Created, (await MarkAsync(staff, oneOff)).StatusCode);
        await admin.PostAsync($"{Base}/{daily}/deactivate", null);
        await admin.PostAsync($"{Base}/{oneOff}/deactivate", null);

        var row = Of(await TodayAsync(staff), daily).Single(r => r.GetProperty("date").GetString() == Iso(Today));
        Assert.Equal("Done", row.GetProperty("status").GetString());
        Assert.True(row.GetProperty("canUndo").GetBoolean());
        var recent = (await (await admin.GetAsync($"{Base}/{oneOff}")).ReadJsonAsync()).GetProperty("recent");
        Assert.Equal("Done", Assert.Single(recent.EnumerateArray()).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Clearing_past_end_date_keeps_history()
    {
        var (_, admin, _, _) = await SiteAsync();
        var id = await CreateAsync(admin, Daily);
        await BackdateAsync(id, 20);
        await api.ExecuteSqlAsync("UPDATE work_tasks SET end_date = $1 WHERE id = $2", Today.AddDays(-10), id);

        var edit = new { title = "Bahçe sulama (yeni)", kind = "Calendar", frequency = "Daily", endDate = Iso(Today.AddDays(-10)) };
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Base}/{id}", edit, ApiFixture.Json)).StatusCode);
        var cleared = new { title = "Bahçe sulama (yeni)", kind = "Calendar", frequency = "Daily" };
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Base}/{id}", cleared, ApiFixture.Json)).StatusCode);

        var h = await (await admin.GetAsync($"{Base}/history?from={Iso(Today.AddDays(-20))}&to={Iso(Today)}&taskId={id}")).ReadJsonAsync();
        Assert.Equal(11, h.GetProperty("counts").GetProperty("missed").GetInt32()); // bugün-20 … bugün-10
        Assert.Equal("Pending", Of(await TodayAsync(admin), id).Single().GetProperty("status").GetString());
    }

    [Fact]
    public async Task Skip_rules()
    {
        var (_, admin, staff, _) = await SiteAsync();
        var id = await CreateAsync(admin, Daily);
        await BackdateAsync(id, 2);
        var yesterday = Today.AddDays(-1);

        Assert.Equal(HttpStatusCode.Forbidden, (await MarkAsync(staff, id, "Skipped", yesterday, "Bayram")).StatusCode);
        Assert.Equal("Atlamak için not zorunludur.", await FieldErrorAsync(await MarkAsync(admin, id, "Skipped", yesterday), "note"));
        Assert.Equal(HttpStatusCode.Created, (await MarkAsync(admin, id, "Skipped", yesterday, "Bayram")).StatusCode);

        var h = await (await admin.GetAsync($"{Base}/history?from={Iso(Today.AddDays(-2))}&to={Iso(Today)}&taskId={id}")).ReadJsonAsync();
        Assert.Equal(1, h.GetProperty("counts").GetProperty("skipped").GetInt32());
        Assert.Equal(1, h.GetProperty("counts").GetProperty("missed").GetInt32());
    }

    [Fact]
    public async Task Accountant_cannot_mark()
    {
        var (siteId, admin, _, _) = await SiteAsync();
        var accountant = await TestData.CreateMemberAsync(api, siteId, "Accountant");
        var id = await CreateAsync(admin, Daily);
        var res = await MarkAsync(accountant, id);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal("Muhasebe rolü görevleri işaretleyemez.", await DetailAsync(res));
    }

    [Fact]
    public async Task Undo_rules()
    {
        var (siteId, admin, staff, _) = await SiteAsync();
        var other = await TestData.CreateMemberAsync(api, siteId, "Staff");
        var id = await CreateAsync(admin, Daily);

        var rec = (await (await MarkAsync(staff, id)).ReadJsonAsync()).Id();
        Assert.Equal(HttpStatusCode.Forbidden, (await other.DeleteAsync($"{Base}/{id}/records/{rec}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await staff.DeleteAsync($"{Base}/{id}/records/{rec}")).StatusCode);

        rec = (await (await MarkAsync(staff, id)).ReadJsonAsync()).Id();
        await api.ExecuteSqlAsync("UPDATE work_task_records SET done_on = $1 WHERE id = $2", Today.AddDays(-1), rec);
        var res = await staff.DeleteAsync($"{Base}/{id}/records/{rec}");
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal("Kaydı yalnızca işaretleyen kişi aynı gün geri alabilir.", await DetailAsync(res));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{Base}/{id}/records/{rec}")).StatusCode);
    }

    [Fact]
    public async Task Interval_marking_uses_due()
    {
        var (_, admin, staff, _) = await SiteAsync();
        var id = await CreateAsync(admin, new { title = "Havuz filtresi", kind = "Interval", intervalDays = 7 });
        await BackdateAsync(id, 9);

        var row = Of(await TodayAsync(staff), id).Single();
        Assert.Equal("Overdue", row.GetProperty("status").GetString());
        Assert.Equal(9, row.GetProperty("daysOverdue").GetInt32());

        var rec = await (await MarkAsync(staff, id)).ReadJsonAsync();
        Assert.Equal(Iso(Today.AddDays(-9)), rec.GetProperty("occurrenceDate").GetString());
        var task = (await (await admin.GetAsync($"{Base}/{id}")).ReadJsonAsync()).GetProperty("task");
        Assert.Equal(Iso(Today.AddDays(7)), task.GetProperty("nextDate").GetString());
    }

    [Fact]
    public async Task Inactive_task_cannot_be_marked()
    {
        var (_, admin, staff, _) = await SiteAsync();
        var id = await CreateAsync(admin, Daily);
        await BackdateAsync(id, 2);
        await admin.PostAsync($"{Base}/{id}/deactivate", null);
        var res = await MarkAsync(staff, id, date: Today.AddDays(-1));
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("Pasif görev işaretlenemez.", await DetailAsync(res));
    }

    [Fact]
    public async Task Today_mine_and_missed_window()
    {
        var (siteId, admin, staffA, aId) = await SiteAsync();
        var (_, bId) = await TestData.CreateMemberWithIdAsync(api, siteId, "Staff");
        var mineTask = await CreateAsync(admin, new { title = "A işi", kind = "Calendar", frequency = "Daily", assigneeUserId = aId });
        var free = await CreateAsync(admin, new { title = "Ortak iş", kind = "Calendar", frequency = "Daily" });
        var bTask = await CreateAsync(admin, new { title = "B işi", kind = "Calendar", frequency = "Daily", assigneeUserId = bId });
        foreach (var t in new[] { mineTask, free, bTask }) await BackdateAsync(t, 10);
        var soon = await CreateAsync(admin, new { title = "Yakın", kind = "OneOff", dueDate = Iso(Today.AddDays(5)) });
        var far = await CreateAsync(admin, new { title = "Uzak", kind = "OneOff", dueDate = Iso(Today.AddDays(10)) });
        var interval = await CreateAsync(admin, new { title = "Aralık", kind = "Interval", intervalDays = 7, startDate = Iso(Today.AddDays(3)) });

        var mine = await TodayAsync(staffA, mine: true);
        Assert.Empty(Of(mine, bTask));
        Assert.NotEmpty(Of(mine, mineTask));
        Assert.NotEmpty(Of(mine, free));

        var all = await TodayAsync(admin);
        var missed = Of(all, mineTask).Where(r => r.GetProperty("status").GetString() == "Missed")
            .Select(r => DateOnly.Parse(r.GetProperty("date").GetString()!)).ToList();
        Assert.Equal(Enumerable.Range(1, 7).Select(i => Today.AddDays(-i)).Order(), missed.Order());
        Assert.Single(Of(all, soon));
        Assert.Empty(Of(all, far));
        Assert.Empty(Of(all, interval));
    }

    [Fact]
    public async Task Removed_assignee_task_visible_to_all()
    {
        var (siteId, admin, staffA, _) = await SiteAsync();
        var (_, bId) = await TestData.CreateMemberWithIdAsync(api, siteId, "Staff");
        var id = await CreateAsync(admin, new { title = "B işi", kind = "Calendar", frequency = "Daily", assigneeUserId = bId });
        Assert.Empty(Of(await TodayAsync(staffA, mine: true), id));

        var members = await (await admin.GetAsync("/api/members")).ReadJsonAsync();
        var list = members.ValueKind == JsonValueKind.Array ? members : members.GetProperty("items");
        var membership = list.EnumerateArray().Single(m => m.GetProperty("userId").GetGuid() == bId).Id("membershipId");
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/members/{membership}")).StatusCode);

        var row = Of(await TodayAsync(staffA, mine: true), id).Single();
        Assert.Equal(JsonValueKind.Null, row.GetProperty("assigneeName").ValueKind);
    }

    private static async Task RemoveMemberAsync(HttpClient admin, Guid userId)
    {
        var members = await (await admin.GetAsync("/api/members")).ReadJsonAsync();
        var list = members.ValueKind == JsonValueKind.Array ? members : members.GetProperty("items");
        var membership = list.EnumerateArray().Single(m => m.GetProperty("userId").GetGuid() == userId).Id("membershipId");
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/members/{membership}")).StatusCode);
    }

    [Fact]
    public async Task History_keeps_former_assignee_name()
    {
        var (siteId, admin, _, _) = await SiteAsync();
        var (_, bId) = await TestData.CreateMemberWithIdAsync(api, siteId, "Staff", "Burak Eski");
        var id = await CreateAsync(admin, new { title = "B işi", kind = "Calendar", frequency = "Daily", assigneeUserId = bId });
        await BackdateAsync(id, 3);
        await RemoveMemberAsync(admin, bId);

        var h = await (await admin.GetAsync($"{Base}/history?from={Iso(Today.AddDays(-3))}&to={Iso(Today)}&taskId={id}")).ReadJsonAsync();
        var past = h.GetProperty("items").EnumerateArray().First(i => i.GetProperty("date").GetString() == Iso(Today.AddDays(-1)));
        Assert.Equal("Burak Eski", past.GetProperty("assigneeName").GetString());

        var task = await (await admin.GetAsync($"{Base}/{id}")).ReadJsonAsync();
        Assert.Equal(JsonValueKind.Null, task.GetProperty("task").GetProperty("schedule").GetProperty("assigneeUserId").ValueKind);
    }

    [Fact]
    public async Task Today_total_counts_only_today()
    {
        var (_, admin, staff, _) = await SiteAsync();
        var daily = await CreateAsync(admin, Daily);
        await BackdateAsync(daily, 2);
        Assert.Equal(HttpStatusCode.Created, (await MarkAsync(staff, daily, date: Today.AddDays(-1))).StatusCode); // geç yapıldı
        var interval = await CreateAsync(admin, new { title = "Filtre", kind = "Interval", intervalDays = 1 });
        await BackdateAsync(interval, 5); // gecikmiş

        var s = await (await staff.GetAsync($"{Base}/summary")).ReadJsonAsync();
        Assert.Equal(1, s.GetProperty("todayTotal").GetInt32());
        Assert.Equal(0, s.GetProperty("todayDone").GetInt32());
        Assert.Equal(1, s.GetProperty("overdue").GetInt32());
    }

    [Fact]
    public async Task Calendar_kind_change_with_past_days_409()
    {
        var (_, admin, _, _) = await SiteAsync();
        var toInterval = new { title = "Bahçe sulama", kind = "Interval", intervalDays = 7 };
        var fresh = await CreateAsync(admin, Daily);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Base}/{fresh}", toInterval, ApiFixture.Json)).StatusCode);

        var old = await CreateAsync(admin, Daily);
        await BackdateAsync(old, 3);
        var res = await admin.PutAsJsonAsync($"{Base}/{old}", toInterval, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("Geçmiş günleri olan takvim görevinin türü değiştirilemez; görevi pasife alıp yeni görev oluşturun.",
            await DetailAsync(res));
    }

    [Fact]
    public async Task Parallel_uploads_respect_limit()
    {
        var (_, admin, staff, _) = await SiteAsync();
        var id = await CreateAsync(admin, Daily);
        var rec = (await (await MarkAsync(staff, id)).ReadJsonAsync()).Id();
        var url = $"{Base}/{id}/records/{rec}/attachments";
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => staff.PostAsync(url, Files("a.jpg", "b.jpg", "c.jpg"))));

        var count = (await (await admin.GetAsync($"{Base}/{id}")).ReadJsonAsync()).GetProperty("recent").EnumerateArray()
            .Select(o => o.GetProperty("record")).Where(r => r.ValueKind != JsonValueKind.Null)
            .Sum(r => r.GetProperty("attachments").GetArrayLength());
        Assert.True(count <= 5, $"{count} ek");
    }

    [Fact]
    public async Task History_counts()
    {
        var (_, admin, staff, _) = await SiteAsync();
        var id = await CreateAsync(admin, Daily);
        await BackdateAsync(id, 9); // 10 gün: bugün-9 … bugün
        foreach (var i in new[] { 0, 1, 2 }) await api.ExecuteSqlAsync(
            "INSERT INTO work_task_records (id, site_id, task_id, occurrence_date, kind, done_on, by_user_id, created_at, is_deleted) " +
            "SELECT gen_random_uuid(), site_id, id, $1, 'Done', $1, (SELECT id FROM users LIMIT 1), now(), false FROM work_tasks WHERE id = $2",
            Today.AddDays(-9 + i), id);
        Assert.Equal(HttpStatusCode.Created, (await MarkAsync(staff, id, date: Today.AddDays(-5))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await MarkAsync(admin, id, "Skipped", Today.AddDays(-4), "Kapalı")).StatusCode);

        var h = await (await admin.GetAsync($"{Base}/history?from={Iso(Today.AddDays(-9))}&to={Iso(Today)}&taskId={id}")).ReadJsonAsync();
        var c = h.GetProperty("counts");
        Assert.Equal(3, c.GetProperty("done").GetInt32());
        Assert.Equal(1, c.GetProperty("late").GetInt32());
        Assert.Equal(1, c.GetProperty("skipped").GetInt32());
        Assert.Equal(4, c.GetProperty("missed").GetInt32());

        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.GetAsync($"{Base}/history?from={Iso(Today.AddYears(-1).AddDays(-1))}&to={Iso(Today)}")).StatusCode);
    }

    private static MultipartFormDataContent Files(params string[] names)
    {
        var form = new MultipartFormDataContent();
        foreach (var name in names)
        {
            var part = new ByteArrayContent([1, 2, 3]);
            part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(part, "files", name);
        }
        return form;
    }

    [Fact]
    public async Task Attachments()
    {
        var (_, admin, staff, _) = await SiteAsync();
        var id = await CreateAsync(admin, Daily);
        var rec = (await (await MarkAsync(staff, id)).ReadJsonAsync()).Id();
        var url = $"{Base}/{id}/records/{rec}/attachments";

        Assert.Equal(HttpStatusCode.BadRequest, (await staff.PostAsync(url, Files("x.exe"))).StatusCode);
        var added = await (await staff.PostAsync(url, Files("a.jpg", "b.png", "c.pdf", "d.jpg", "e.jpg"))).ReadJsonAsync();
        Assert.Equal(5, added.GetArrayLength());
        Assert.Equal(HttpStatusCode.BadRequest, (await staff.PostAsync(url, Files("f.jpg"))).StatusCode);

        var file = await staff.GetAsync($"{url}/{added[0].Id()}");
        Assert.Equal("image/jpeg", file.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Records_isolated_per_site()
    {
        var (_, adminB, staffB, _) = await SiteAsync();
        var idB = await CreateAsync(adminB, Daily);
        var recB = (await (await MarkAsync(staffB, idB)).ReadJsonAsync()).Id();
        var (siteA, _) = await TestData.CreateSiteWithBlockAsync(api);
        var managerA = await TestData.CreateMemberAsync(api, siteA, "SiteManager");

        Assert.Equal(HttpStatusCode.NotFound, (await MarkAsync(managerA, idB)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await managerA.DeleteAsync($"{Base}/{idB}/records/{recB}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await managerA.PostAsync($"{Base}/{idB}/records/{recB}/attachments", Files("a.jpg"))).StatusCode);
        Assert.Empty(Of(await TodayAsync(managerA), idB));
    }
}
