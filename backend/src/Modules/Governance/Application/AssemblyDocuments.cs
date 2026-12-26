using System.Globalization;
using Siteteskop.Modules.Governance.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Reports;

namespace Siteteskop.Modules.Governance.Application;

/// <summary>Genel kurul belgelerinin içeriği: çağrı, hazirun cetveli ve karar tutanağı. Saftır; ekranla aynı veriden üretilir.</summary>
public static class AssemblyDocuments
{
    /// <summary>Elle imza atılacak satır yüksekliği.</summary>
    private const float SignatureRow = 28;

    public static ReportDocument Call(AssemblyState s, ReportHeader header)
    {
        var a = s.Assembly;
        return new ReportDocument(header,
        [
            new ReportKeyValues(
            [
                new("Toplantı", $"{a.Title} ({KindText(a.Kind)})"),
                new("İlk toplantı", $"{When(a.FirstAt)}, {a.Location}"),
                new("İkinci toplantı", $"{When(a.SecondAt)}, {a.SecondLocation ?? a.Location}"),
            ]),
            new ReportParagraph(null,
                "Kat malikleri kurulu, aşağıdaki gündemi görüşmek üzere toplanacaktır. İlk toplantıda yeter sayı sağlanamazsa ikinci toplantı "
                + "yukarıdaki tarihte ve yerde yapılır; ikinci toplantıda kararlar katılanların salt çoğunluğuyla alınır. "
                + "Kanunun ya da yönetim planının daha yüksek çoğunluk aradığı kararlar için o çoğunluk gerekir."),
            new ReportParagraph("Gündem", string.Join('\n', s.Agenda.Select(i =>
                $"{i.SortOrder + 1}. {i.Title}" + (i.Description is null ? "" : $"\n    {i.Description.Replace("\n", "\n    ")}")))),
            new ReportTable("Tebliğ listesi",
                [new("Bölüm", Width: 2), new("Malik", Width: 3), new("Tebliğ tarihi", Width: 1.4f), new("İmza", Width: 2)],
                [.. s.OwnersInOrder.Select(o => new ReportRow([UnitsText(s, o), NameOf(o), null, null]))],
                MinRowHeight: SignatureRow),
            new ReportNote("Çağrı, ilk toplantıdan en az 15 gün önce imza karşılığında ya da taahhütlü mektupla bildirilir. "
                           + "Toplantının uygulamada görünmesi yasal tebliğ yerine geçmez."),
        ]);
    }

    /// <summary>Katılım işaretlenmemişse boş basılır ve kapıda elle doldurulur.</summary>
    public static ReportDocument Attendance(AssemblyState s, int round, ReportHeader header)
    {
        var a = s.Assembly;
        var attendance = s.AttendanceIn(round).ToDictionary(x => x.OwnerId);
        return new ReportDocument(header,
        [
            new ReportKeyValues(
            [
                new("Toplantı", $"{a.Title} ({KindText(a.Kind)})"),
                new(round == 1 ? "İlk toplantı" : "İkinci toplantı", MeetingText(a, round)),
                new("Malik sayısı", s.Math.TotalOwners.ToString(CultureInfo.InvariantCulture)),
                new("Toplam oy", s.Math.TotalVotes.ToString(CultureInfo.InvariantCulture)),
            ]),
            new ReportTable(null,
                [
                    new("Bölüm", Width: 1.8f), new("Malik", Width: 2.6f), new("Arsa payı", Width: 1.1f), new("Oy", ColumnKind.Integer, 0.5f),
                    new("Katılım / vekil", Width: 2), new("İmza", Width: 1.8f),
                ],
                [.. s.OwnersInOrder.Select(o => new ReportRow(
                [
                    UnitsText(s, o), NameOf(o), s.ShareOf(o.Id)?.ToString() ?? "Eksik", s.Math.VotesOf(o.Id),
                    attendance.TryGetValue(o.Id, out var x) ? x.Kind == AttendanceKind.InPerson ? "Kendisi" : $"Vekili: {ProxyOf(s, x)}" : null, null,
                ]))],
                MinRowHeight: SignatureRow),
            new ReportNote("Bir malikin oyu bölüm sayısı kadardır ve bütün oyların üçte birini geçemez."),
            new ReportSignatures(["Divan başkanı", "Kâtip"]),
        ]);
    }

    public static ReportDocument Minutes(AssemblyState s, ReportHeader header)
    {
        var a = s.Assembly;
        var sections = new List<ReportSection>();
        if (a.Status != AssemblyStatus.Completed) sections.Add(new ReportNote("Toplantı henüz tamamlanmadı; bu bir taslaktır."));
        sections.Add(new ReportKeyValues(
        [
            new("Toplantı", $"{a.Title} ({KindText(a.Kind)})"),
            new(a.Round == 1 ? "İlk toplantı" : "İkinci toplantı", MeetingText(a, a.Round)),
            new("Divan başkanı", a.ChairName ?? "—"),
            new("Kâtip", a.ClerkName ?? "—"),
        ]));
        if (a.Round == 2)
        {
            var before = PresenceText(s, 1);
            sections.Add(new ReportParagraph(null,
                $"{When(a.FirstAt)} tarihinde yeter sayı sağlanamadığından ilk toplantı yapılamadı ({before}). İkinci toplantıya geçildi."));
        }
        sections.Add(new ReportKeyValues(
        [
            new("Toplam", $"{s.Math.TotalOwners} malik, {s.Math.TotalVotes} oy"),
            new("Katılan", PresenceText(s, a.Round)),
            new("Yeter sayı", s.Quorum(a.Round) switch
            {
                QuorumState.Met => "Var",
                QuorumState.NotMet => "Yok",
                QuorumState.Unknown => "Hesaplanamıyor (arsa payı eksik bölüm var)",
                _ => "İkinci toplantıda aranmaz",
            }),
        ]));

        foreach (var item in s.Agenda)
        {
            var title = $"{item.SortOrder + 1}. {item.Title}";
            if (item.DecisionType == DecisionType.Info)
            {
                sections.Add(new ReportParagraph(title, item.DecisionText));
                continue;
            }
            if (item.SavedAt is null)
            {
                sections.Add(new ReportParagraph(title, "Oylanmadı."));
                continue;
            }
            var votes = s.VotesOn(item.Id);
            var t = s.Tally(votes.Select(v => (v.OwnerId, v.Choice)));
            List<string> lines =
            [
                $"Aranan çoğunluk: {MajorityText(item.DecisionType)}",
                $"Kabul: {t.Yes}, ret: {t.No}, çekimser: {t.Abstain}, oya katılamaz: {t.Excluded} oy",
                $"Sonuç: {(item.Result == AssemblyResult.Accepted ? "Kabul edildi" : "Reddedildi")}",
            ];
            if (item.ResultNote is not null) lines.Add($"Sonuç notu: {item.ResultNote}");
            if (item.DecisionText is not null) lines.Add($"Karar: {item.DecisionText}");
            var dissent = votes.Where(v => v.Choice == VoteChoice.No).Select(v => $"    {NameOf(s.Owner(v.OwnerId))}: {v.Reason ?? "neden belirtilmedi"}").ToList();
            if (dissent.Count > 0) lines.AddRange(["Karşı oylar:", .. dissent]);
            sections.Add(new ReportParagraph(title, string.Join('\n', lines)));
        }

        sections.Add(new ReportNote("Bu tutanak noter onaylı karar defterinin yerine geçmez. Kararlar deftere yazılır ve toplantıya katılanlarca imzalanır; "
                                    + "karşı oy verenler nedenini belirterek imzalar."));
        sections.Add(new ReportSignatures(["Divan başkanı", "Kâtip"]));
        return new ReportDocument(header, sections);
    }

    private static string When(DateTimeOffset at) => at.ToOffset(TimeSpan.FromHours(3)).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
    private static string MeetingText(Assembly a, int round) =>
        round == 1 ? $"{When(a.FirstAt)}, {a.Location}" : $"{When(a.SecondAt)}, {a.SecondLocation ?? a.Location}";
    private static string KindText(AssemblyKind kind) => kind == AssemblyKind.Ordinary ? "olağan" : "olağanüstü";
    private static string NameOf(AssemblyOwner owner) => owner.Name ?? "Maliki kayıtlı değil";
    private static string UnitsText(AssemblyState s, AssemblyOwner o) => string.Join(", ", s.UnitsOf(o.Id).Select(u => $"{u.BlockName} / {u.UnitNumber}"));
    private static string ProxyOf(AssemblyState s, AssemblyAttendance x) => x.ProxyOwnerId is { } id ? NameOf(s.Owner(id)) : x.ProxyName!;

    private static string PresenceText(AssemblyState s, int round)
    {
        var p = s.Math.Present(s.AttendanceIn(round).Select(x => x.OwnerId));
        var share = p.Share is { } v ? $"arsa payı {v} (%{v.Percent.ToString("0.##", ReportFormatting.Turkish)})" : "arsa payı hesaplanamıyor";
        return $"{p.Owners} malik, {p.Votes} oy, {share}";
    }

    private static string MajorityText(DecisionType type) => type switch
    {
        DecisionType.Majority => "bütün maliklerin sayı ve arsa payı çoğunluğu",
        DecisionType.FourFifths => "bütün maliklerin beşte dördü",
        DecisionType.Unanimous => "bütün maliklerin oybirliği",
        _ => "toplantıya katılanların salt çoğunluğu",
    };
}

/// <summary>Belgeleri PDF'e çevirir.</summary>
public sealed class AssemblyDocumentService(AssemblyService assemblies, IReportHeaderFactory headers)
{
    public async Task<ReportFile> CallAsync(Guid id, CancellationToken ct) =>
        await RenderAsync(await assemblies.GetStateAsync(id, ct), "Toplantı çağrısı", "genel-kurul-cagri", AssemblyDocuments.Call, 1, ct);

    /// <param name="round">Boşsa geçerli tur.</param>
    public async Task<ReportFile> AttendanceAsync(Guid id, int? round, CancellationToken ct)
    {
        var state = await assemblies.GetStateAsync(id, ct);
        var wanted = round ?? state.Assembly.Round;
        if (wanted < 1 || wanted > state.Assembly.Round) throw new AppValidationException("round", "Bu toplantı turu henüz yok.");
        return await RenderAsync(state, "Hazirun cetveli", $"genel-kurul-hazirun-{wanted}", (s, h) => AssemblyDocuments.Attendance(s, wanted, h), wanted, ct);
    }

    public async Task<ReportFile> MinutesAsync(Guid id, CancellationToken ct)
    {
        var state = await assemblies.GetStateAsync(id, ct);
        if (state.Assembly.Status is not (AssemblyStatus.Open or AssemblyStatus.Completed))
            throw new ConflictException("Tutanak toplantı başladıktan sonra indirilebilir.");
        return await RenderAsync(state, "Karar tutanağı", "genel-kurul-tutanak", AssemblyDocuments.Minutes, state.Assembly.Round, ct);
    }

    private async Task<ReportFile> RenderAsync(
        AssemblyState state, string title, string fileName, Func<AssemblyState, ReportHeader, ReportDocument> build, int round, CancellationToken ct)
    {
        var a = state.Assembly;
        var date = DateOnly.FromDateTime((round == 1 ? a.FirstAt : a.SecondAt).ToOffset(TimeSpan.FromHours(3)).DateTime);
        var header = await headers.CreateAsync(title, ReportFormatting.Date(date), ct);
        return ReportRenderer.Render(build(state, header), ReportFormat.Pdf, $"{fileName}-{ReportFormatting.Slug(header.SiteName)}-{date:yyyy-MM-dd}");
    }
}
