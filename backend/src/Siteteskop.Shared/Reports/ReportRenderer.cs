namespace Siteteskop.Shared.Reports;

/// <summary>Belgeyi istenen biçimde dosyaya çevirir.</summary>
public static class ReportRenderer
{
    public const string PdfContentType = "application/pdf";
    public const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <param name="fileBaseName">Uzantısız dosya adı (ASCII; bkz. <see cref="ReportFormatting.Slug"/>).</param>
    public static ReportFile Render(ReportDocument doc, ReportFormat format, string fileBaseName) => format switch
    {
        ReportFormat.Xlsx => new ReportFile(XlsxReportRenderer.Render(doc), XlsxContentType, fileBaseName + ".xlsx"),
        _ => new ReportFile(PdfReportRenderer.Render(doc), PdfContentType, fileBaseName + ".pdf"),
    };
}
