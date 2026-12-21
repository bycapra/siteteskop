using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Siteteskop.IntegrationTests.Infrastructure;
using Siteteskop.Shared.Domain;

namespace Siteteskop.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class ReservationTests(ApiFixture api)
{
    private const string Areas = "/api/common-areas";
    private const string Bookings = "/api/reservations";
    private readonly DateOnly tomorrow = SiteClock.Today().AddDays(1);
    private static object Area(bool active = true, int opens = 9) => new { name = "Tenis kortu", opens, closes = 21, isActive = active };
    private object Book(Guid areaId, int hour = 10) => new { areaId, date = tomorrow, hour };
    private string Day(Guid id) => $"{Bookings}/day?areaId={id}&date={tomorrow:yyyy-MM-dd}";

    [Fact]
    public async Task Only_manager_configures_areas_and_existing_bookings_are_protected()
    {
        var (site, _) = await TestData.CreateSiteWithBlockAsync(api);
        var manager = await TestData.CreateMemberAsync(api, site, "SiteManager");
        var member = await TestData.CreateMemberAsync(api, site, "Tenant");
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsJsonAsync(Areas, Area())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await manager.PostAsJsonAsync(Areas, Area(opens: 21))).StatusCode);
        var id = (await manager.PostOkAsync(Areas, Area())).Id();
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PutAsJsonAsync($"{Areas}/{id}", Area(false))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await member.PostAsJsonAsync(Bookings, Book(id, 21))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await member.PostAsJsonAsync(Bookings,
            new { areaId = id, date = tomorrow.AddDays(30), hour = 10 })).StatusCode);
        var booking = (await member.PostOkAsync(Bookings, Book(id))).Id();
        Assert.Equal(HttpStatusCode.Conflict, (await manager.PutAsJsonAsync($"{Areas}/{id}", Area(opens: 11))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await manager.PutAsJsonAsync($"{Areas}/{id}", Area(false))).StatusCode);
        var day = await manager.GetFromJsonAsync<JsonElement>(Day(id));
        Assert.Equal("Test Tenant", day[1].GetProperty("memberName").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync($"{Bookings}/{booking}")).StatusCode);
        (await manager.PutAsJsonAsync($"{Areas}/{id}", Area(false))).EnsureSuccessStatusCode();
        Assert.Empty((await member.GetFromJsonAsync<JsonElement>(Areas)).GetProperty("areas").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await member.PostAsJsonAsync(Bookings, Book(id))).StatusCode);
    }

    [Fact]
    public async Task Members_see_occupancy_only_and_cancel_their_own_slot()
    {
        var (site, _) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(site);
        var owner = await TestData.CreateMemberAsync(api, site, "Owner");
        var other = await TestData.CreateMemberAsync(api, site, "Tenant");
        var id = (await admin.PostOkAsync(Areas, Area())).Id();
        var booking = (await owner.PostOkAsync(Bookings, Book(id))).Id();
        var slot = (await other.GetFromJsonAsync<JsonElement>(Day(id)))[1];
        Assert.True(slot.GetProperty("taken").GetBoolean());
        Assert.False(slot.GetProperty("mine").GetBoolean());
        Assert.Equal(JsonValueKind.Null, slot.GetProperty("memberName").ValueKind);
        Assert.Equal(JsonValueKind.Null, slot.GetProperty("reservationId").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"{Bookings}/{booking}")).StatusCode);
        Assert.Equal(booking, (await owner.GetFromJsonAsync<JsonElement>($"{Bookings}/mine")).GetProperty("items")[0].Id());
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"{Bookings}/{booking}")).StatusCode);
        await other.PostOkAsync(Bookings, Book(id));
    }

    [Fact]
    public async Task Concurrent_requests_only_book_once()
    {
        var (site, _) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(site);
        var id = (await admin.PostOkAsync(Areas, Area())).Id();
        var results = await Task.WhenAll(admin.PostAsJsonAsync(Bookings, Book(id)), admin.PostAsJsonAsync(Bookings, Book(id)));
        Assert.Contains(results, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Contains(results, r => r.StatusCode == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Areas_and_reservations_are_isolated_between_sites()
    {
        var (a, _) = await TestData.CreateSiteWithBlockAsync(api);
        var (b, _) = await TestData.CreateSiteWithBlockAsync(api);
        var manager = await TestData.CreateMemberAsync(api, a, "SiteManager");
        var admin = await api.LoginAsAdminAsync(b);
        var id = (await admin.PostOkAsync(Areas, Area())).Id();
        var booking = (await admin.PostOkAsync(Bookings, Book(id))).Id();
        Assert.Empty((await manager.GetFromJsonAsync<JsonElement>(Areas)).GetProperty("areas").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await manager.PutAsJsonAsync($"{Areas}/{id}", Area())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync(Day(id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await manager.PostAsJsonAsync(Bookings, Book(id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await manager.DeleteAsync($"{Bookings}/{booking}")).StatusCode);
        admin.UseSite(a);
        Assert.Empty((await admin.GetFromJsonAsync<JsonElement>($"{Bookings}/mine")).GetProperty("items").EnumerateArray());
        manager.UseSite(b);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsJsonAsync(Areas, Area())).StatusCode);
    }
}
