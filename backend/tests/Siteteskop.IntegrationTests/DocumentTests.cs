using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Siteteskop.IntegrationTests.Infrastructure;

namespace Siteteskop.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class DocumentTests(ApiFixture api)
{
    private const string Url = "/api/documents";
    private const string CategoriesUrl = "/api/document-categories";
    private static readonly byte[] Pdf = Encoding.UTF8.GetBytes("%PDF-1.4 deneme içeriği");

    private async Task<(Guid SiteId, HttpClient Manager)> SiteAsync()
    {
        var (siteId, _) = await TestData.CreateSiteWithBlockAsync(api);
        return (siteId, await TestData.CreateMemberAsync(api, siteId, "SiteManager"));
    }

    private static async Task<List<JsonElement>> CategoriesAsync(HttpClient c) =>
        (await c.GetFromJsonAsync<JsonElement>(CategoriesUrl, ApiFixture.Json)).EnumerateArray().ToList();

    private static List<string?> Names(IEnumerable<JsonElement> items, string prop = "name") =>
        items.Select(i => i.GetProperty(prop).GetString()).ToList();

    private static async Task<Guid> CategoryAsync(HttpClient c, string name) =>
        (await CategoriesAsync(c)).Single(x => x.GetProperty("name").GetString() == name).Id();

    private static MultipartFormDataContent Form(Guid categoryId, string title = "Belge", string? visibility = null,
        string? date = "2026-05-10", string? description = null, params (string Name, byte[] Data)[] files)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(title), "title" },
            { new StringContent(categoryId.ToString()), "categoryId" },
        };
        if (date is not null) form.Add(new StringContent(date), "documentDate");
        if (description is not null) form.Add(new StringContent(description), "description");
        if (visibility is not null) form.Add(new StringContent(visibility), "visibility");
        foreach (var (name, data) in files)
        {
            var part = new ByteArrayContent(data);
            part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(part, "files", name);
        }
        return form;
    }

    private static async Task<JsonElement> UploadAsync(HttpClient c, Guid categoryId, string title, string? visibility = null,
        string date = "2026-05-10", string? description = null, string fileName = "dosya.pdf")
    {
        var res = await c.PostAsync(Url, Form(categoryId, title, visibility, date, description, (fileName, Pdf)));
        Assert.True(res.StatusCode == HttpStatusCode.Created, await res.Content.ReadAsStringAsync());
        return await res.ReadJsonAsync();
    }

    private static Task<JsonElement> ListAsync(HttpClient c, string query = "") =>
        c.GetFromJsonAsync<JsonElement>($"{Url}{query}", ApiFixture.Json)!;

    private static List<string?> Titles(JsonElement page) => Names(page.GetProperty("items").EnumerateArray(), "title");

    private static object Body(Guid categoryId, string title, string visibility) =>
        new { title, categoryId, documentDate = "2026-05-10", description = (string?)null, visibility };

    private static async Task AssertErrorAsync(HttpResponseMessage res, string field, string? message = null)
    {
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var error = (await res.ReadJsonAsync()).GetProperty("errors").GetProperty(field)[0].GetString();
        if (message is not null) Assert.Equal(message, error);
    }

    [Fact]
    public async Task Upload_and_download_keeps_turkish_name()
    {
        var (_, manager) = await SiteAsync();
        var doc = await UploadAsync(manager, await CategoryAsync(manager, "Yönetim planı"), "Yönetim planı", fileName: "Yönetim Planı.pdf");
        Assert.Equal("Yönetim Planı.pdf", doc.GetProperty("fileName").GetString());
        Assert.Equal("Yönetim planı", doc.GetProperty("categoryName").GetString());
        Assert.Equal("2026-05-10", doc.GetProperty("documentDate").GetString());

        var file = await manager.GetAsync($"{Url}/{doc.Id()}/file");
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal(Pdf, await file.Content.ReadAsByteArrayAsync());
        Assert.Equal("Yönetim Planı.pdf", file.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.Equal("application/pdf", file.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", file.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task Visibility_defaults_to_management()
    {
        var (_, manager) = await SiteAsync();
        var category = await CategoryAsync(manager, "Diğer");
        var doc = await UploadAsync(manager, category, "Belirtilmemiş");
        Assert.Equal("Management", doc.GetProperty("visibility").GetString());

        // Düzenlemede de görünürlük gönderilmezse belge açılmaz
        var put = await manager.PutAsJsonAsync($"{Url}/{doc.Id()}", new { title = "Yeni", categoryId = category, documentDate = "2026-05-10" }, ApiFixture.Json);
        Assert.Equal("Management", (await put.ReadJsonAsync()).GetProperty("visibility").GetString());
    }

    [Fact]
    public async Task Only_finance_roles_see_management_documents()
    {
        var (siteId, manager) = await SiteAsync();
        var category = await CategoryAsync(manager, "Diğer");
        var hidden = await UploadAsync(manager, category, "Gizli", "Management");
        var open = await UploadAsync(manager, category, "Açık", "Residents");
        var accountant = await TestData.CreateMemberAsync(api, siteId, "Accountant");

        foreach (var c in new[] { manager, accountant })
        {
            Assert.Equal(2, (await ListAsync(c)).GetProperty("totalCount").GetInt32());
            Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"{Url}/{hidden.Id()}/file")).StatusCode);
        }
        foreach (var role in new[] { "Staff", "Owner", "Tenant" })
        {
            var c = await TestData.CreateMemberAsync(api, siteId, role);
            var page = await ListAsync(c);
            Assert.Equal(["Açık"], Titles(page));
            Assert.Equal(1, page.GetProperty("totalCount").GetInt32());
            Assert.Equal(0, (await ListAsync(c, "?visibility=Management")).GetProperty("totalCount").GetInt32());
            Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync($"{Url}/{hidden.Id()}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync($"{Url}/{hidden.Id()}/file")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"{Url}/{open.Id()}/file")).StatusCode);
        }
    }

    [Fact]
    public async Task Hidden_documents_do_not_leak()
    {
        var (siteId, manager) = await SiteAsync();
        await UploadAsync(manager, await CategoryAsync(manager, "Sözleşmeler"), "Asansör sözleşmesi", "Management");
        await UploadAsync(manager, await CategoryAsync(manager, "Genel kurul"), "2026 genel kurul", "Residents");

        foreach (var role in new[] { "Owner", "Staff" })
            Assert.Equal(["Genel kurul"], Names(await CategoriesAsync(await TestData.CreateMemberAsync(api, siteId, role))));
        Assert.Equal(["Yönetim planı", "Genel kurul", "Karar defteri", "Sözleşmeler", "Sigorta", "Proje ve ruhsat", "Diğer"],
            Names(await CategoriesAsync(await TestData.CreateMemberAsync(api, siteId, "Accountant"))));
    }

    [Fact]
    public async Task Visibility_change_applies_to_download()
    {
        var (siteId, manager) = await SiteAsync();
        var category = await CategoryAsync(manager, "Diğer");
        var doc = await UploadAsync(manager, category, "Açık", "Residents");
        var owner = await TestData.CreateMemberAsync(api, siteId, "Owner");
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"{Url}/{doc.Id()}/file")).StatusCode);

        (await manager.PutAsJsonAsync($"{Url}/{doc.Id()}", Body(category, "Açık", "Management"), ApiFixture.Json)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{Url}/{doc.Id()}/file")).StatusCode);
    }

    [Fact]
    public async Task Write_permissions()
    {
        var (siteId, manager) = await SiteAsync();
        var category = await CategoryAsync(manager, "Diğer");
        var doc = await UploadAsync(manager, category, "Belge", "Residents");
        foreach (var role in new[] { "Staff", "Owner" })
        {
            var c = await TestData.CreateMemberAsync(api, siteId, role);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsync(Url, Form(category, files: ("a.pdf", Pdf)))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.PutAsJsonAsync($"{Url}/{doc.Id()}", Body(category, "X", "Residents"), ApiFixture.Json)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.DeleteAsync($"{Url}/{doc.Id()}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsJsonAsync(CategoriesUrl, new { name = "Yeni" })).StatusCode);
        }

        var accountant = await TestData.CreateMemberAsync(api, siteId, "Accountant");
        await UploadAsync(accountant, category, "Muhasebe belgesi");
        Assert.Equal(HttpStatusCode.OK, (await accountant.PutAsJsonAsync($"{Url}/{doc.Id()}", Body(category, "X", "Residents"), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await accountant.DeleteAsync($"{Url}/{doc.Id()}")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync($"{Url}/{doc.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync($"{Url}/{doc.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync($"{Url}/{doc.Id()}/file")).StatusCode);
    }

    [Fact]
    public async Task Upload_validation()
    {
        var (_, manager) = await SiteAsync();
        var category = await CategoryAsync(manager, "Diğer");
        await AssertErrorAsync(await manager.PostAsync(Url, Form(category)), "files");
        await AssertErrorAsync(await manager.PostAsync(Url, Form(category, files: [("a.pdf", Pdf), ("b.pdf", Pdf)])), "files", "Tek dosya seçin.");
        await AssertErrorAsync(await manager.PostAsync(Url, Form(category, files: ("a.exe", Pdf))), "files");
        await AssertErrorAsync(await manager.PostAsync(Url, Form(category, title: "", files: ("a.pdf", Pdf))), "title", "Başlık zorunludur.");
        await AssertErrorAsync(await manager.PostAsync(Url, Form(category, date: null, files: ("a.pdf", Pdf))), "documentDate", "Belge tarihi zorunludur.");
        await AssertErrorAsync(await manager.PostAsync(Url, Form(Guid.NewGuid(), files: ("a.pdf", Pdf))), "categoryId", "Kategori bulunamadı.");
        Assert.Equal(0, (await ListAsync(manager)).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Inactive_category_rules()
    {
        var (_, manager) = await SiteAsync();
        var category = await CategoryAsync(manager, "Sigorta");
        var doc = await UploadAsync(manager, category, "Poliçe");
        (await manager.PutAsJsonAsync($"{CategoriesUrl}/{category}", new { name = "Sigorta", isActive = false, sortOrder = 50 })).EnsureSuccessStatusCode();

        await AssertErrorAsync(await manager.PostAsync(Url, Form(category, files: ("a.pdf", Pdf))), "categoryId", "Pasif kategori seçilemez.");
        var put = await manager.PutAsJsonAsync($"{Url}/{doc.Id()}", Body(category, "Poliçe 2026", "Management"), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var other = await UploadAsync(manager, await CategoryAsync(manager, "Diğer"), "Başka");
        await AssertErrorAsync(await manager.PutAsJsonAsync($"{Url}/{other.Id()}", Body(category, "Başka", "Management"), ApiFixture.Json), "categoryId");
    }

    [Fact]
    public async Task Category_rules()
    {
        var (_, manager) = await SiteAsync();
        var used = await CategoryAsync(manager, "Diğer");
        await UploadAsync(manager, used, "Belge");
        var created = await manager.PostOkAsync(CategoriesUrl, new { name = "Tutanaklar", isActive = true, sortOrder = 100 });

        Assert.Equal(HttpStatusCode.Conflict, (await manager.PostAsJsonAsync(CategoriesUrl, new { name = "TUTANAKLAR" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await manager.DeleteAsync($"{CategoriesUrl}/{used}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync($"{CategoriesUrl}/{created.Id()}")).StatusCode);
    }

    [Fact]
    public async Task Search_and_category_filter()
    {
        var (_, manager) = await SiteAsync();
        var a = await CategoryAsync(manager, "Genel kurul");
        var b = await CategoryAsync(manager, "Sözleşmeler");
        await UploadAsync(manager, a, "Eski toplantı", date: "2024-03-01", description: "Asansör kararı");
        await UploadAsync(manager, a, "Yeni toplantı", date: "2026-03-01");
        await UploadAsync(manager, b, "Bakım", date: "2025-03-01", fileName: "asansör-2025.pdf");

        Assert.Equal(["Yeni toplantı", "Bakım", "Eski toplantı"], Titles(await ListAsync(manager)));
        Assert.Equal(["Bakım", "Eski toplantı"], Titles(await ListAsync(manager, $"?search={Uri.EscapeDataString("asansör")}")));
        Assert.Equal(["Yeni toplantı", "Eski toplantı"], Titles(await ListAsync(manager, $"?categoryId={a}")));
    }

    /// <summary>macOS dosya adlarını ayrışık Unicode (NFD) verebilir; ekranda aynı görünür ama arama bulamazdı.</summary>
    [Fact]
    public async Task Decomposed_turkish_text_is_searchable()
    {
        var (_, manager) = await SiteAsync();
        var category = await CategoryAsync(manager, "Diğer");
        var nfd = "Yönetim Planı".Normalize(NormalizationForm.FormD);
        var doc = await UploadAsync(manager, category, nfd, description: "Güncel sürüm".Normalize(NormalizationForm.FormD), fileName: $"{nfd}.pdf");

        Assert.Equal("Yönetim Planı", doc.GetProperty("title").GetString());
        Assert.Equal("Yönetim Planı.pdf", doc.GetProperty("fileName").GetString());
        foreach (var search in new[] { "yönetim", "güncel", "yönetim".Normalize(NormalizationForm.FormD) })
            Assert.Equal(["Yönetim Planı"], Titles(await ListAsync(manager, $"?search={Uri.EscapeDataString(search)}")));
    }

    /// <summary>Tarayıcı çok parçalı formda satır sonunu CRLF yapar; kullanıcının saydığı 2000 karakter aşılmış sayılmamalı.</summary>
    [Fact]
    public async Task Multiline_description_at_limit_is_accepted()
    {
        var (_, manager) = await SiteAsync();
        var category = await CategoryAsync(manager, "Diğer");
        var text = string.Join('\n', Enumerable.Repeat(new string('a', 99), 20)) + "b"; // 2000 karakter, 19 satır sonu
        Assert.Equal(2000, text.Length);
        var doc = await UploadAsync(manager, category, "Uzun", description: text.Replace("\n", "\r\n"));
        Assert.Equal(text, doc.GetProperty("description").GetString());
        await AssertErrorAsync(await manager.PostAsync(Url, Form(category, description: text + "c", files: ("a.pdf", Pdf))), "description");
    }

    /// <summary>Gün önce yazılan tarih, gün ve ay yer değiştirerek sessizce kaydedilmemeli.</summary>
    [Fact]
    public async Task Form_date_must_be_iso()
    {
        var (_, manager) = await SiteAsync();
        var category = await CategoryAsync(manager, "Diğer");
        await AssertErrorAsync(await manager.PostAsync(Url, Form(category, date: "10.05.2026", files: ("a.pdf", Pdf))), "documentDate");
        Assert.Equal(0, (await ListAsync(manager)).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Isolation()
    {
        var (_, managerA) = await SiteAsync();
        var (siteB, managerB) = await SiteAsync();
        var category = await CategoryAsync(managerA, "Diğer");
        var id = (await UploadAsync(managerA, category, "A belgesi", "Residents")).Id();
        var categoryB = await CategoryAsync(managerB, "Diğer");

        Assert.Equal(0, (await ListAsync(managerB)).GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await managerB.GetAsync($"{Url}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await managerB.GetAsync($"{Url}/{id}/file")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await managerB.PutAsJsonAsync($"{Url}/{id}", Body(categoryB, "X", "Residents"), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await managerB.DeleteAsync($"{Url}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await managerB.DeleteAsync($"{CategoriesUrl}/{category}")).StatusCode);
        await AssertErrorAsync(await managerB.PostAsync(Url, Form(category, files: ("a.pdf", Pdf))), "categoryId", "Kategori bulunamadı.");

        // Başka sitenin başlığıyla istek
        managerA.UseSite(siteB);
        Assert.Equal(HttpStatusCode.Forbidden, (await managerA.GetAsync(Url)).StatusCode);
    }
}
