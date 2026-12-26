namespace Siteteskop.Shared.Reports;

/// <summary>İndirilecek dosyanın biçimi.</summary>
public enum ReportFormat
{
    Pdf,
    Xlsx,
}

/// <summary>Kolonun veri türü; hizalamayı, biçimi ve Excel hücre türünü belirler.</summary>
public enum ColumnKind
{
    /// <summary>Hücre <c>string?</c></summary>
    Text,
    /// <summary>Hücre <c>decimal</c> (TL)</summary>
    Money,
    /// <summary>Hücre <c>DateOnly</c></summary>
    Date,
    /// <summary>Hücre <c>int</c></summary>
    Integer,
}

/// <param name="Width">PDF'teki göreli genişlik.</param>
public sealed record ReportColumn(string Title, ColumnKind Kind = ColumnKind.Text, float Width = 1);

/// <param name="Cells">Kolon sırasıyla hücreler; türü kolonun <see cref="ColumnKind"/>'ına uyar, boş hücre null.</param>
/// <param name="Muted">Soluk gösterilecek satır (ör. iptal edilmiş ya da iptal kaydı).</param>
public sealed record ReportRow(IReadOnlyList<object?> Cells, bool Muted = false);

/// <summary>Belgenin bir bölümü.</summary>
public abstract record ReportSection;

/// <param name="MinRowHeight">PDF'te satırın en az yüksekliği (punto); elle imza atılacak tabloda kullanılır.</param>
public sealed record ReportTable(
    string? Title,
    IReadOnlyList<ReportColumn> Columns,
    IReadOnlyList<ReportRow> Rows,
    ReportRow? Total = null,
    string EmptyText = "Kayıt yok.",
    float? MinRowHeight = null) : ReportSection;

public sealed record ReportKeyValue(string Label, string Value);

/// <summary>"Etiket: değer" satırları (ör. devreden bakiye).</summary>
public sealed record ReportKeyValues(IReadOnlyList<ReportKeyValue> Items) : ReportSection;

/// <summary>Başlıklı düz metin (ör. karar metni); satır sonları korunur.</summary>
public sealed record ReportParagraph(string? Title, string? Text) : ReportSection;

/// <summary>Soluk, eğik açıklama.</summary>
public sealed record ReportNote(string Text) : ReportSection;

/// <summary>Yan yana imza kutuları; her biri bir unvan (ör. "Yönetici", "Denetçi").</summary>
public sealed record ReportSignatures(IReadOnlyList<string> Titles) : ReportSection;

/// <summary>Her sayfada görünen belge bilgisi.</summary>
public sealed record ReportHeader(
    string SiteName,
    string? SiteAddress,
    string Title,
    string PeriodText,
    DateTimeOffset CreatedAt,
    string? CreatedBy);

public sealed record ReportDocument(ReportHeader Header, IReadOnlyList<ReportSection> Sections, bool Landscape = false);

/// <summary>Üretilmiş dosya.</summary>
public sealed record ReportFile(byte[] Content, string ContentType, string FileName);
