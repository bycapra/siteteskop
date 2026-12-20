using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace Siteteskop.IntegrationTests.Infrastructure;

/// <summary>
/// Testler için gerçek PostgreSQL (Docker) + uygulama. Tüm test sınıfları tek bir
/// container'ı paylaşır; testler kendi sitelerini oluşturduğu için birbirini etkilemez.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public const string AdminEmail = "admin@test.local";
    public const string AdminPassword = "Admin12345";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17").Build();
    private WebApplicationFactory<Program> _factory = null!;
    private readonly string _files = Path.Combine(Path.GetTempPath(), $"siteteskop-tests-{Guid.NewGuid():N}");

    public async Task InitializeAsync()
    {
        await _db.StartAsync();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.UseSetting("ConnectionStrings:Default", _db.GetConnectionString());
            b.UseSetting("Jwt:Key", "integration-test-signing-key-0123456789-abcdef");
            b.UseSetting("Database:MigrateOnStartup", "true");
            b.UseSetting("Seed:SuperAdmin:Email", AdminEmail);
            b.UseSetting("Seed:SuperAdmin:Password", AdminPassword);
            b.UseSetting("RateLimiting:AuthPermitPerMinute", "10000");
            b.UseSetting("Storage:LocalPath", _files);
        });

        // İlk istek host'u başlatır: migration + seed çalışır.
        using var client = _factory.CreateClient();
        (await client.GetAsync("/api/health")).EnsureSuccessStatusCode();
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _db.DisposeAsync();
        if (Directory.Exists(_files)) Directory.Delete(_files, recursive: true);
    }

    public HttpClient CreateClient() => _factory.CreateClient();

    /// <summary>
    /// Test veritabanında doğrudan SQL çalıştırır (ör. zamana bağlı kuralları sınamak için bir tarihi geriye çekmek).
    /// Yalnızca testin kendi oluşturduğu kayıtlara dokunun.
    /// </summary>
    public async Task ExecuteSqlAsync(string sql, params object[] args)
    {
        await using var conn = new Npgsql.NpgsqlConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        await using var cmd = new Npgsql.NpgsqlCommand(sql, conn);
        foreach (var a in args) cmd.Parameters.Add(new Npgsql.NpgsqlParameter { Value = a });
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Giriş yapmış istemci döndürür; isteğe bağlı olarak aktif site başlığını ayarlar.</summary>
    public async Task<HttpClient> LoginAsync(string email, string password, Guid? siteId = null)
    {
        var client = CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        res.EnsureSuccessStatusCode();
        var auth = (await res.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth);
        if (siteId is not null)
            client.UseSite(siteId.Value);
        return client;
    }

    public Task<HttpClient> LoginAsAdminAsync(Guid? siteId = null) => LoginAsync(AdminEmail, AdminPassword, siteId);
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}

public static class HttpClientExtensions
{
    public static HttpClient UseSite(this HttpClient client, Guid siteId)
    {
        client.DefaultRequestHeaders.Remove("X-Site-Id");
        client.DefaultRequestHeaders.Add("X-Site-Id", siteId.ToString());
        return client;
    }

    public static async Task<JsonElement> ReadJsonAsync(this HttpResponseMessage res) =>
        await res.Content.ReadFromJsonAsync<JsonElement>(ApiFixture.Json);

    public static async Task<JsonElement> PostOkAsync(this HttpClient client, string url, object body)
    {
        var res = await client.PostAsJsonAsync(url, body, ApiFixture.Json);
        if (!res.IsSuccessStatusCode)
            throw new HttpRequestException($"POST {url} -> {(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return await res.ReadJsonAsync();
    }

    public static Guid Id(this JsonElement e, string name = "id") => e.GetProperty(name).GetGuid();
}
