using System.Net;
using System.Text;
using ClosedXML.Excel;
using Siteteskop.IntegrationTests.Infrastructure;
using Siteteskop.Modules.Governance.Application;
using Siteteskop.Modules.Governance.Domain;
using Siteteskop.Shared.Reports;

namespace Siteteskop.IntegrationTests;

/// <summary>Genel kurul belgelerinin içeriği (veritabanı gerekmez).</summary>
public sealed class AssemblyDocumentTests
{
    private static readonly DateTimeOffset First = new(2027, 3, 1, 16, 0, 0, TimeSpan.Zero); // 19:00 Türkiye

    private static ReportHeader Header(string title) => new("Eyüp Arzum Sitesi", "Bağlar Cad. 5", title, "x", First, "Ayşe Yönetici");

    /// <summary>Üç malik (A/1–2 Ali, A/3 Berk, A/4 bilinmiyor); ikinci turda Ali kendisi, Berk vekille.</summary>
    internal static AssemblyState State(int round = 2, AssemblyStatus status = AssemblyStatus.Completed)
    {
        var a = new Assembly
        {
            Kind = AssemblyKind.Ordinary, Title = "2027 olağan genel kurulu", Location = "Salon", FirstAt = First, SecondAt = First.AddDays(7),
            SecondLocation = "Bahçe", Status = status, Round = round, ChairName = "Divan Başkanı Ğ", ClerkName = "Kâtip Ş", CalledAt = First.AddDays(-20),
        };
        AssemblyOwner ali = new() { AssemblyId = a.Id, Name = "Ali Ak" }, berk = new() { AssemblyId = a.Id, Name = "Berk Boz" }, unknown = new() { AssemblyId = a.Id };
        AssemblyUnit Unit(string no, AssemblyOwner o, int i) => new()
        {
            AssemblyId = a.Id, OwnerId = o.Id, UnitId = Guid.NewGuid(), BlockName = "A", UnitNumber = no, SortOrder = i, LandShareNumerator = 1, LandShareDenominator = 4,
        };
        var info = new AssemblyAgendaItem { AssemblyId = a.Id, SortOrder = 0, Title = "Açılış", DecisionType = DecisionType.Info };
        var budget = new AssemblyAgendaItem
        {
            AssemblyId = a.Id, SortOrder = 1, Title = "Bütçe", Description = "Ektedir", DecisionType = DecisionType.Ordinary, SavedAt = First,
            DecisionText = "Bütçe kabul edildi.", Result = AssemblyResult.Accepted, ResultNote = "Yönetim planı md. 12",
        };
        return new AssemblyState(a, [info, budget], new AssemblyRoster([ali, berk, unknown], [Unit("1", ali, 0), Unit("2", ali, 1), Unit("3", berk, 2), Unit("4", unknown, 3)]),
        [
            new AssemblyAttendance { AssemblyId = a.Id, Round = 1, OwnerId = ali.Id, Kind = AttendanceKind.InPerson },
            .. round == 2 ? new[]
            {
                new AssemblyAttendance { AssemblyId = a.Id, Round = 2, OwnerId = ali.Id, Kind = AttendanceKind.InPerson },
                new AssemblyAttendance { AssemblyId = a.Id, Round = 2, OwnerId = berk.Id, Kind = AttendanceKind.ByProxy, ProxyName = "Av. Veli" },
            } : [],
        ],
        [
            new AssemblyVote { AssemblyId = a.Id, AgendaItemId = budget.Id, OwnerId = ali.Id, Choice = VoteChoice.Yes },
            new AssemblyVote { AssemblyId = a.Id, AgendaItemId = budget.Id, OwnerId = berk.Id, Choice = VoteChoice.No, Reason = "Tutar yüksek" },
        ], []);
    }

    private static string AllText(ReportDocument doc) => string.Join('\n', doc.Sections.Select(s => s switch
    {
        ReportTable t => string.Join('\n', [t.Title, .. t.Columns.Select(c => c.Title), .. t.Rows.Select(r => string.Join(" | ", r.Cells))]),
        ReportKeyValues kv => string.Join('\n', kv.Items.Select(i => $"{i.Label}: {i.Value}")),
        ReportParagraph p => $"{p.Title}\n{p.Text}",
        ReportNote n => n.Text,
        ReportSignatures g => string.Join('\n', g.Titles),
        _ => throw new InvalidOperationException(s.GetType().Name),
    }));

    private static void AssertRenders(ReportDocument doc) =>
        Assert.Equal("%PDF", Encoding.ASCII.GetString(ReportRenderer.Render(doc, ReportFormat.Pdf, "x").Content, 0, 4));

    [Fact]
    public void Call_has_both_meetings_agenda_and_signature_list()
    {
        var doc = AssemblyDocuments.Call(State(), Header("Çağrı"));
        var text = AllText(doc);
        Assert.Contains("01.03.2027 19:00", text);
        Assert.Contains("08.03.2027 19:00", text);
        Assert.Contains("Bahçe", text);
        Assert.Contains("1. Açılış", text);
        Assert.Contains("2. Bütçe", text);
        Assert.Contains("yasal tebliğ yerine geçmez", text);
        var list = doc.Sections.OfType<ReportTable>().Single();
        Assert.Equal(["A / 1, A / 2", "Ali Ak"], list.Rows[0].Cells.Take(2));
        Assert.Equal("Maliki kayıtlı değil", list.Rows[2].Cells[1]);
        Assert.Contains("İmza", list.Columns.Select(c => c.Title));
        Assert.NotNull(list.MinRowHeight);
        AssertRenders(doc);
    }

    [Fact]
    public void Attendance_list_is_per_round()
    {
        var second = AssemblyDocuments.Attendance(State(), 2, Header("Hazirun"));
        var rows = second.Sections.OfType<ReportTable>().Single().Rows;
        Assert.Equal(["A / 1, A / 2", "Ali Ak", "2/4", 1, "Kendisi", null], rows[0].Cells);
        Assert.Equal(["A / 3", "Berk Boz", "1/4", 1, "Vekili: Av. Veli", null], rows[1].Cells);
        Assert.Null(rows[2].Cells[4]);
        var first = AssemblyDocuments.Attendance(State(), 1, Header("Hazirun")).Sections.OfType<ReportTable>().Single().Rows;
        Assert.Null(first[1].Cells[4]);
        AssertRenders(second);
    }

    [Fact]
    public void Minutes_state_votes_dissent_note_and_failed_first_meeting()
    {
        var doc = AssemblyDocuments.Minutes(State(), Header("Tutanak"));
        var text = AllText(doc);
        Assert.Contains("yeter sayı sağlanamadığından ilk toplantı yapılamadı", text);
        Assert.Contains("08.03.2027 19:00", text);
        Assert.Contains("Kabul: 1, ret: 1", text);
        Assert.Contains("Kabul edildi", text);
        Assert.Contains("Bütçe kabul edildi.", text);
        Assert.Contains("Yönetim planı md. 12", text);
        Assert.Contains("Berk Boz: Tutar yüksek", text);
        Assert.Contains("karar defterinin yerine geçmez", text);
        Assert.Contains("Divan başkanı: Divan Başkanı Ğ", text);
        Assert.Contains("Kâtip: Kâtip Ş", text);
        Assert.DoesNotContain("taslaktır", text);
        AssertRenders(doc);
    }

    [Fact]
    public void Unfinished_minutes_are_marked_as_draft()
    {
        var s = State(1, AssemblyStatus.Open);
        s.Agenda[1].SavedAt = null;
        var text = AllText(AssemblyDocuments.Minutes(s, Header("Tutanak")));
        Assert.Contains("taslaktır", text);
        Assert.Contains("Oylanmadı", text);
        Assert.DoesNotContain("Kabul edildi", text);
        Assert.Contains("Yeter sayı: Yok", text);
    }

    [Fact]
    public void Paragraph_renders_in_excel_too()
    {
        var doc = new ReportDocument(Header("Deneme"), [new ReportParagraph("Karar", "Uzun metin")]);
        using var book = new XLWorkbook(new MemoryStream(ReportRenderer.Render(doc, ReportFormat.Xlsx, "x").Content));
        var cells = book.Worksheets.Single().CellsUsed().Select(c => c.GetString()).ToList();
        Assert.Contains("Karar", cells);
        Assert.Contains("Uzun metin", cells);
        AssertRenders(doc);
    }
}

[Collection(ApiCollection.Name)]
public sealed class AssemblyDocumentEndpointTests(ApiFixture api)
{
    [Fact]
    public async Task Documents_are_for_finance_roles_after_the_call()
    {
        var (siteId, block) = await TestData.CreateSiteWithBlockAsync(api);
        var admin = await api.LoginAsAdminAsync(siteId);
        await TestData.CreateUnitAsync(admin, block, "1");
        var first = DateTimeOffset.UtcNow.AddDays(20);
        var created = await admin.PostOkAsync("/api/assemblies", new
        {
            kind = "Ordinary", title = "2027", location = "Salon", firstAt = first, secondAt = first.AddDays(7),
            agenda = new[] { new { title = "Bütçe", decisionType = "Ordinary" } },
        });
        var url = $"/api/assemblies/{created.Id()}";
        var accountant = await TestData.CreateMemberAsync(api, siteId, "Accountant");
        Assert.Equal(HttpStatusCode.Conflict, (await accountant.GetAsync($"{url}/documents/call")).StatusCode);

        await admin.PostOkAsync($"{url}/call", new { });
        foreach (var name in new[] { "call", "attendance", "attendance?round=1", "minutes" })
        {
            var res = await accountant.GetAsync($"{url}/documents/{name}");
            // Tutanak ancak toplantı başlayınca vardır.
            if (name == "minutes") { Assert.Equal(HttpStatusCode.Conflict, res.StatusCode); continue; }
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            Assert.Equal("application/pdf", res.Content.Headers.ContentType!.MediaType);
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await accountant.GetAsync($"{url}/documents/attendance?round=2")).StatusCode);
        await admin.PostOkAsync($"{url}/start", new { });
        Assert.Equal(HttpStatusCode.OK, (await accountant.GetAsync($"{url}/documents/minutes")).StatusCode);

        var owner = await TestData.CreateMemberAsync(api, siteId, "Owner");
        foreach (var name in new[] { "call", "attendance", "minutes" })
            Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync($"{url}/documents/{name}")).StatusCode);
        var (otherSite, _) = await TestData.CreateSiteWithBlockAsync(api);
        var stranger = await TestData.CreateMemberAsync(api, otherSite, "SiteManager");
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"{url}/documents/call")).StatusCode);
    }
}
