using ClosedXML.Excel;

namespace Siteteskop.Shared.Reports;

/// <summary>
/// Belgeyi tek sayfalık Excel'e yazar (ClosedXML): üstte belge bilgisi, sonra bölümler alt alta. Tutarlar ve tarihler
/// metin değil, türlü hücredir; böylece Excel'de toplanıp süzülebilir.
/// </summary>
internal static class XlsxReportRenderer
{
    private const string MoneyFormat = "#,##0.00 \"₺\"";
    private const string DateFormat = "dd.mm.yyyy";
    private const double MaxColumnWidth = 60;

    public static byte[] Render(ReportDocument doc)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(SheetName(doc.Header.Title));
        var h = doc.Header;
        var r = 1;

        ws.Cell(r++, 1).SetValue(h.SiteName).Style.Font.SetBold();
        if (!string.IsNullOrWhiteSpace(h.SiteAddress)) ws.Cell(r++, 1).SetValue(h.SiteAddress);
        ws.Cell(r++, 1).SetValue(h.Title).Style.Font.SetBold().Font.SetFontSize(14);
        ws.Cell(r++, 1).SetValue(h.PeriodText);
        var by = h.CreatedBy is { Length: > 0 } name ? $" · {name}" : "";
        ws.Cell(r++, 1).SetValue($"Oluşturma: {h.CreatedAt:dd.MM.yyyy HH:mm}{by}");
        r++;

        // Başlık satırını dondurma ve süzgeç yalnızca tek tablolu belgede: birden çok tablo varsa (ör. ekstre) ilk tablonun
        // başlığını dondurmak sayfanın üst yarısını kilitler.
        var singleTable = doc.Sections.OfType<ReportTable>().Count() == 1;
        foreach (var section in doc.Sections)
        {
            switch (section)
            {
                case ReportTable table:
                    r = Table(ws, table, r, singleTable);
                    break;
                case ReportKeyValues kv:
                    foreach (var item in kv.Items)
                    {
                        ws.Cell(r, 1).SetValue(item.Label).Style.Font.SetBold();
                        ws.Cell(r++, 2).SetValue(item.Value);
                    }
                    break;
                case ReportParagraph paragraph:
                    if (!string.IsNullOrWhiteSpace(paragraph.Title)) ws.Cell(r++, 1).SetValue(paragraph.Title).Style.Font.SetBold();
                    if (!string.IsNullOrWhiteSpace(paragraph.Text)) ws.Cell(r++, 1).SetValue(paragraph.Text).Style.Alignment.SetWrapText();
                    break;
                case ReportNote note:
                    ws.Cell(r++, 1).SetValue(note.Text).Style.Font.SetItalic();
                    break;
                case ReportSignatures sig:
                    foreach (var title in sig.Titles)
                    {
                        ws.Cell(r, 1).SetValue(title).Style.Font.SetBold();
                        ws.Cell(r++, 2).SetValue("Ad Soyad: ____________   İmza: ____________   Tarih: ____________");
                    }
                    break;
            }
            r++;
        }

        ws.Columns().AdjustToContents();
        foreach (var col in ws.ColumnsUsed())
            if (col.Width > MaxColumnWidth) col.Width = MaxColumnWidth;

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static int Table(IXLWorksheet ws, ReportTable table, int r, bool freeze)
    {
        if (!string.IsNullOrWhiteSpace(table.Title)) ws.Cell(r++, 1).SetValue(table.Title).Style.Font.SetBold();

        var headerRow = r;
        for (var i = 0; i < table.Columns.Count; i++)
        {
            var cell = ws.Cell(r, i + 1).SetValue(table.Columns[i].Title);
            cell.Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#EFF4FF"));
        }
        r++;

        if (table.Rows.Count == 0) ws.Cell(r++, 1).SetValue(table.EmptyText).Style.Font.SetItalic();
        foreach (var row in table.Rows) WriteRow(ws, table.Columns, row, r++);

        if (freeze)
        {
            ws.SheetView.FreezeRows(headerRow);
            if (table.Rows.Count > 0) ws.Range(headerRow, 1, r - 1, table.Columns.Count).SetAutoFilter();
        }

        if (table.Total is { } total)
        {
            WriteRow(ws, table.Columns, total, r);
            ws.Row(r).Style.Font.SetBold();
            r++;
        }
        return r;
    }

    private static void WriteRow(IXLWorksheet ws, IReadOnlyList<ReportColumn> columns, ReportRow row, int r)
    {
        for (var i = 0; i < columns.Count; i++)
        {
            var value = i < row.Cells.Count ? row.Cells[i] : null;
            var cell = ws.Cell(r, i + 1);
            switch (value)
            {
                case null:
                    break;
                case decimal d:
                    cell.SetValue((double)d);
                    if (columns[i].Kind == ColumnKind.Money) cell.Style.NumberFormat.Format = MoneyFormat;
                    break;
                case int n:
                    cell.SetValue(n);
                    break;
                case DateOnly date:
                    cell.SetValue(date.ToDateTime(TimeOnly.MinValue));
                    cell.Style.DateFormat.Format = DateFormat;
                    break;
                default:
                    cell.SetValue(value.ToString());
                    break;
            }
            if (row.Muted) cell.Style.Font.SetFontColor(XLColor.Gray);
        }
    }

    /// <summary>Excel sayfa adı: en çok 31 karakter, : \ / ? * [ ] olamaz.</summary>
    private static string SheetName(string title)
    {
        var clean = new string(title.Where(c => !":\\/?*[]".Contains(c)).ToArray()).Trim();
        if (clean.Length == 0) clean = "Rapor";
        return clean.Length > 31 ? clean[..31] : clean;
    }
}
