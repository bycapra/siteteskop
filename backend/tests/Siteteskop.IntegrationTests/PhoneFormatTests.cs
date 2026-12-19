using System.Net;
using System.Net.Http.Json;
using Siteteskop.IntegrationTests.Infrastructure;

namespace Siteteskop.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class PhoneFormatTests(ApiFixture api)
{
    [Theory]
    [InlineData("05377989318")]
    [InlineData("telefonum yok")]
    [InlineData("(537) 7989318")]
    public async Task Member_with_badly_formatted_phone_is_rejected(string phone)
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);

        var res = await admin.PostAsJsonAsync("/api/members", new
        {
            email = $"tel-{Guid.NewGuid():N}@test.local", role = "Owner", fullName = "Tel Kişi", password = "Parola1234", phoneNumber = phone,
        }, ApiFixture.Json);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.True((await res.ReadJsonAsync()).GetProperty("errors").TryGetProperty("phoneNumber", out _));
    }

    [Fact]
    public async Task Member_with_formatted_phone_is_saved_as_is_and_empty_phone_becomes_null()
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);

        var withPhone = await admin.PostOkAsync("/api/members", new
        {
            email = $"tel-{Guid.NewGuid():N}@test.local", role = "Owner", fullName = "Tel Kişi", password = "Parola1234", phoneNumber = "(537) 798 93 18",
        });
        Assert.Equal("(537) 798 93 18", withPhone.GetProperty("phoneNumber").GetString());

        var empty = await admin.PostOkAsync("/api/members", new
        {
            email = $"tel-{Guid.NewGuid():N}@test.local", role = "Owner", fullName = "Tel Kişi", password = "Parola1234", phoneNumber = "  ",
        });
        Assert.Equal(System.Text.Json.JsonValueKind.Null, empty.GetProperty("phoneNumber").ValueKind);
    }

    [Fact]
    public async Task User_update_with_badly_formatted_phone_is_rejected()
    {
        var admin = await api.LoginAsAdminAsync();
        var user = await admin.PostOkAsync("/api/users", new
        {
            email = $"tel-{Guid.NewGuid():N}@test.local", fullName = "Tel Kişi", password = "Parola1234", isSuperAdmin = false,
        });

        var res = await admin.PutAsJsonAsync($"/api/users/{user.Id()}",
            new { fullName = "Tel Kişi", phoneNumber = "5377989318", isActive = true, isSuperAdmin = false }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Site_phone_must_be_formatted_and_empty_phone_becomes_null()
    {
        var admin = await api.LoginAsAdminAsync();

        var bad = await admin.PostAsJsonAsync("/api/sites",
            new { name = $"Tel Site {Guid.NewGuid():N}", managementType = "Complex", phone = "0212 555 44 33", isActive = true }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.True((await bad.ReadJsonAsync()).GetProperty("errors").TryGetProperty("phone", out _));

        var ok = await admin.PostOkAsync("/api/sites",
            new { name = $"Tel Site {Guid.NewGuid():N}", managementType = "Complex", phone = "(212) 555 44 33", isActive = true });
        Assert.Equal("(212) 555 44 33", ok.GetProperty("phone").GetString());

        var empty = await admin.PostOkAsync("/api/sites",
            new { name = $"Tel Site {Guid.NewGuid():N}", managementType = "Complex", phone = " ", isActive = true });
        Assert.Equal(System.Text.Json.JsonValueKind.Null, empty.GetProperty("phone").ValueKind);
    }
}
