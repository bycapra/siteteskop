using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Siteteskop.Shared.Reports;

/// <summary>Belgeyi A4 PDF'e çizer (QuestPDF). Fontlar derlemeye gömülüdür; sunucu fontlarına bağlı değildir.</summary>
internal static class PdfReportRenderer
{
    private const string FontFamily = "Noto Sans";
    private const string Primary = "#2563EB";
    private static readonly string Muted = Colors.Grey.Darken1;

    private static readonly Lazy<bool> Initialized = new(() =>
    {
        // Community lisansı: yıllık geliri 1M $ altındaki şirketler için ücretsiz (bkz. AGENTS.md).
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.UseSystemFonts = false;
        var assembly = typeof(PdfReportRenderer).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            FontManager.RegisterFontFromStream(stream);
        }
        return true;
    });

    public static byte[] Render(ReportDocument doc)
    {
        _ = Initialized.Value;
        return Document.Create(container => container.Page(page =>
        {
            page.Size(doc.Landscape ? PageSizes.A4.Landscape() : PageSizes.A4);
            page.Margin(1.5f, Unit.Centimetre);
            page.DefaultTextStyle(t => t.FontFamily(FontFamily).FontSize(9));
            page.Header().Element(c => Header(c, doc.Header));
            page.Content().PaddingVertical(10).Column(col =>
            {
                col.Spacing(12);
                foreach (var section in doc.Sections) col.Item().Element(c => Section(c, section));
            });
            page.Footer().Row(row =>
            {
                var by = doc.Header.CreatedBy is { Length: > 0 } name ? $" · {name}" : "";
                row.RelativeItem().Text($"Oluşturma: {doc.Header.CreatedAt:dd.MM.yyyy HH:mm}{by}").FontColor(Muted).FontSize(8);
                row.RelativeItem().AlignRight().Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontColor(Muted).FontSize(8));
                    t.Span("Sayfa ");
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            });
        })).GeneratePdf();
    }

    private static void Header(IContainer container, ReportHeader h) => container.Column(col =>
    {
        col.Item().Row(row =>
        {
            row.RelativeItem().Column(c =>
            {
                c.Item().Text(h.SiteName).Bold().FontSize(11);
                if (!string.IsNullOrWhiteSpace(h.SiteAddress)) c.Item().Text(h.SiteAddress).FontColor(Muted);
            });
            row.RelativeItem().Column(c =>
            {
                c.Item().AlignRight().Text(h.Title).Bold().FontSize(14).FontColor(Primary);
                c.Item().AlignRight().Text(h.PeriodText);
            });
        });
        col.Item().PaddingTop(6).LineHorizontal(1).LineColor(Primary);
    });

    private static void Section(IContainer container, ReportSection section)
    {
        switch (section)
        {
            case ReportTable table:
                Table(container, table);
                break;
            case ReportKeyValues kv:
                container.Column(col =>
                {
                    col.Spacing(2);
                    foreach (var item in kv.Items)
                        col.Item().Row(row =>
                        {
                            row.ConstantItem(170).Text(item.Label).SemiBold();
                            row.RelativeItem().Text(item.Value);
                        });
                });
                break;
            case ReportParagraph paragraph:
                container.Column(col =>
                {
                    if (!string.IsNullOrWhiteSpace(paragraph.Title)) col.Item().PaddingBottom(2).Text(paragraph.Title).Bold().FontSize(10.5f);
                    if (!string.IsNullOrWhiteSpace(paragraph.Text)) col.Item().Text(paragraph.Text);
                });
                break;
            case ReportNote note:
                container.Text(note.Text).FontColor(Muted).Italic();
                break;
            case ReportSignatures sig:
                container.ShowEntire().PaddingTop(16).Row(row =>
                {
                    row.Spacing(24);
                    foreach (var title in sig.Titles)
                        row.RelativeItem().Border(0.5f).BorderColor(Colors.Grey.Medium).Padding(10).Column(c =>
                        {
                            c.Spacing(4);
                            c.Item().Text(title).Bold();
                            foreach (var label in new[] { "Ad Soyad", "İmza", "Tarih" })
                            {
                                c.Item().PaddingTop(10).Text($"{label}:");
                                c.Item().PaddingTop(12).LineHorizontal(0.5f).LineColor(Colors.Grey.Medium);
                            }
                        });
                });
                break;
        }
    }

    private static void Table(IContainer container, ReportTable table) => container.Column(col =>
    {
        if (!string.IsNullOrWhiteSpace(table.Title)) col.Item().PaddingBottom(4).Text(table.Title).Bold().FontSize(10.5f);
        col.Item().Table(t =>
        {
            t.ColumnsDefinition(cd =>
            {
                foreach (var c in table.Columns) cd.RelativeColumn(c.Width);
            });
            t.Header(h =>
            {
                foreach (var c in table.Columns)
                    Align(h.Cell().Background("#EFF4FF").BorderBottom(1).BorderColor(Primary).Padding(4), c.Kind)
                        .Text(c.Title).SemiBold();
            });

            if (table.Rows.Count == 0)
                t.Cell().ColumnSpan((uint)table.Columns.Count).Padding(4).Text(table.EmptyText).Italic().FontColor(Muted);

            foreach (var row in table.Rows)
                for (var i = 0; i < table.Columns.Count; i++)
                {
                    var text = Align(t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).MinHeight(table.MinRowHeight ?? 0).Padding(3), table.Columns[i].Kind)
                        .Text(CellText(row, i, table.Columns[i].Kind));
                    if (row.Muted) text.FontColor(Muted);
                }

            if (table.Total is { } total)
                for (var i = 0; i < table.Columns.Count; i++)
                    Align(t.Cell().BorderTop(1).BorderColor(Colors.Grey.Darken2).Padding(3), table.Columns[i].Kind)
                        .Text(CellText(total, i, table.Columns[i].Kind)).Bold();
        });
    });

    private static IContainer Align(IContainer c, ColumnKind kind) =>
        kind is ColumnKind.Money or ColumnKind.Integer ? c.AlignRight() : c.AlignLeft();

    private static string CellText(ReportRow row, int index, ColumnKind kind)
    {
        var value = index < row.Cells.Count ? row.Cells[index] : null;
        return value switch
        {
            null => "",
            decimal d when kind == ColumnKind.Money => ReportFormatting.Money(d),
            DateOnly date => ReportFormatting.Date(date),
            int n => n.ToString("N0", ReportFormatting.Turkish),
            _ => value.ToString() ?? "",
        };
    }
}
