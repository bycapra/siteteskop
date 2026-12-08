using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Siteteskop.IntegrationTests.Infrastructure;

namespace Siteteskop.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class AuthTests(ApiFixture api)
{
    [Fact]
    public async Task Login_returns_tokens_and_me_returns_superadmin()
    {
        var client = api.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new { email = ApiFixture.AdminEmail, password = ApiFixture.AdminPassword });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var tokens = await res.ReadJsonAsync();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tokens.GetProperty("accessToken").GetString());
        var me = await (await client.GetAsync("/api/auth/me")).ReadJsonAsync();

        Assert.Equal(ApiFixture.AdminEmail, me.GetProperty("email").GetString());
        Assert.True(me.GetProperty("isSuperAdmin").GetBoolean());
    }

    [Fact]
    public async Task Wrong_password_returns_401_problem_details()
    {
        var res = await api.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = ApiFixture.AdminEmail, password = "yanlis" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Protected_endpoint_without_token_returns_401()
    {
        var res = await api.CreateClient().GetAsync("/api/sites");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Refresh_rotates_token_and_reuse_revokes_whole_session()
    {
        var client = api.CreateClient();
        var login = await client.PostOkAsync("/api/auth/login", new { email = ApiFixture.AdminEmail, password = ApiFixture.AdminPassword });
        var first = login.GetProperty("refreshToken").GetString();

        var refreshed = await client.PostOkAsync("/api/auth/refresh", new { refreshToken = first });
        var second = refreshed.GetProperty("refreshToken").GetString();
        Assert.NotEqual(first, second);

        // Eski token tekrar kullanılırsa: çalınma şüphesi -> tüm oturumlar iptal
        var reuse = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = first });
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        var afterReuse = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = second });
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_refresh_token()
    {
        var client = api.CreateClient();
        var login = await client.PostOkAsync("/api/auth/login", new { email = ApiFixture.AdminEmail, password = ApiFixture.AdminPassword });
        var token = login.GetProperty("refreshToken").GetString();

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/logout", new { refreshToken = token })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = token })).StatusCode);
    }

    [Fact]
    public async Task Deactivated_user_cannot_login()
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        var email = $"pasif-{Guid.NewGuid():N}@test.local";
        var member = await admin.PostOkAsync("/api/members", new { email, role = "Owner", fullName = "Pasif Kişi", password = "Parola1234" });

        var update = await admin.PutAsJsonAsync($"/api/users/{member.Id("userId")}",
            new { fullName = "Pasif Kişi", phoneNumber = (string?)null, isActive = false, isSuperAdmin = false });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var res = await api.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password = "Parola1234" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }
}
