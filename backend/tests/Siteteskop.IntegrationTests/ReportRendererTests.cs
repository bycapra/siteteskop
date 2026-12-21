using System.Text;
using ClosedXML.Excel;
using Siteteskop.Shared.Reports;

namespace Siteteskop.IntegrationTests;

/// <summary>Belge çizicileri: biçimlendirme, PDF ve Excel çıktısı (veritabanı gerekmez).</summary>
public sealed class ReportRendererTests
{
    private static ReportHeader Header(string title = "Deneme raporu") =>
        new("Eyüp Arzum Sitesi", "Bağlar Cad. 5, Eyüpsultan/İstanbul", title, "01.01.2027 – 31.03.2027",
            new DateTimeOffset(2027, 4, 1, 10, 30, 0, TimeSpan.FromHours(3)), "Ayşe Yönetici");

    [Fact]
    public void Money_and_dates_use_turkish_format()
    {
        Assert.Equal("1.234,56 ₺", ReportFormatting.Money(1234.56m));
        Assert.Equal("-50,00 ₺", ReportFormatting.Money(-50m));
        Assert.Equal("0,00 ₺", ReportFormatting.Money(0m));
        Assert.Equal("01.03.2027", ReportFormatting.Date(new DateOnly(2027, 3, 1)));
        Assert.Equal("01.01.2027 – 31.03.2027", ReportFormatting.Period(new DateOnly(2027, 1, 1), new DateOnly(2027, 3, 31)));
    }

    [Fact]
    public void Slug_folds_turkish_letters_to_ascii()
    {
        Assert.Equal("eyup-arzum-sitesi", ReportFormatting.Slug("Eyüp Arzum Sitesi"));
        Assert.Equal("cgiosu-cgiosu", ReportFormatting.Slug("ÇĞİÖŞÜ çğıöşü"));
        Assert.Equal("a-b", ReportFormatting.Slug("  A//B  "));
    }

    [Fact]
    public void Pdf_renders_many_rows_and_embeds_font()
    {
        var columns = new[]
        {
            new ReportColumn("Açıklama", ColumnKind.Text, 3), new ReportColumn("Tarih", ColumnKind.Date),
            new ReportColumn("Tutar", ColumnKind.Money), new ReportColumn("Adet", ColumnKind.Integer),
        };
        var rows = Enumerable.Range(1, 300)
            .Select(i => new ReportRow([$"Satır {i} — çok uzun bir açıklama metni ğşıİçöü", new DateOnly(2027, 1, 1).AddDays(i % 90), i * 10.5m, i], Muted: i % 7 == 0))
            .ToList();
        var doc = new ReportDocument(Header("Gelir-gider tablosu ğşıİçöü"),
        [
            new ReportKeyValues([new ReportKeyValue("Devreden bakiye", ReportFormatting.Money(300m))]),
            new ReportTable("Hareketler", columns, rows, new ReportRow(["Toplam", null, rows.Sum(r => (decimal)r.Cells[2]!), null])),
            new ReportNote("Not: deneme."),
            new ReportSignatures(["Yönetici", "Denetçi"]),
        ]);

        var file = ReportRenderer.Render(doc, ReportFormat.Pdf, "deneme");

        Assert.Equal("application/pdf", file.ContentType);
        Assert.Equal("deneme.pdf", file.FileName);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(file.Content, 0, 4));
        Assert.Contains("NotoSans", Encoding.Latin1.GetString(file.Content));
    }

    [Fact]
    public void Pdf_renders_empty_table()
    {
        var doc = new ReportDocument(Header(), [new ReportTable(null, [new ReportColumn("Bölüm")], [])], Landscape: true);
        var file = ReportRenderer.Render(doc, ReportFormat.Pdf, "bos");
        Assert.Equal("%PDF", Encoding.ASCII.GetString(file.Content, 0, 4));
    }

    [Fact]
    public void Xlsx_writes_numbers_dates_and_negative_amounts_as_typed_cells()
    {
        var doc = new ReportDocument(Header(),
        [
            new ReportTable("Tablo",
                [new ReportColumn("Ad"), new ReportColumn("Tarih", ColumnKind.Date), new ReportColumn("Tutar", ColumnKind.Money), new ReportColumn("Adet", ColumnKind.Integer)],
                [new ReportRow(["Daire 1", new DateOnly(2027, 1, 5), -1234.56m, 3])],
                new ReportRow(["Toplam", null, -1234.56m, null])),
        ]);

        var file = ReportRenderer.Render(doc, ReportFormat.Xlsx, "deneme");
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.ContentType);
        Assert.Equal("deneme.xlsx", file.FileName);

        using var wb = new XLWorkbook(new MemoryStream(file.Content));
        var ws = wb.Worksheets.First();
        var used = ws.CellsUsed().ToList();
        Assert.Contains(used, c => c.GetString() == "Eyüp Arzum Sitesi");
        Assert.Contains(used, c => c.GetString() == "Deneme raporu");

        var nameCell = used.Single(c => c.GetString() == "Daire 1");
        var row = nameCell.WorksheetRow();
        var date = row.Cell(nameCell.Address.ColumnNumber + 1);
        var money = row.Cell(nameCell.Address.ColumnNumber + 2);
        var count = row.Cell(nameCell.Address.ColumnNumber + 3);
        Assert.Equal(XLDataType.DateTime, date.DataType);
        Assert.Equal(new DateTime(2027, 1, 5), date.GetDateTime());
        Assert.Equal(XLDataType.Number, money.DataType);
        Assert.Equal(-1234.56, money.GetDouble(), 2);
        Assert.Contains("\"₺\"", money.Style.NumberFormat.Format);
        Assert.Equal(XLDataType.Number, count.DataType);
        Assert.True(ws.SheetView.SplitRow > 0);
    }
}
