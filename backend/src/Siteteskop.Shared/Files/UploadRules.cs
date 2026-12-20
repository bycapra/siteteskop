using Microsoft.AspNetCore.Http;
using Siteteskop.Shared.Errors;

namespace Siteteskop.Shared.Files;

/// <summary>
/// Kullanıcı dosya yüklemelerinin ortak kuralları (duyuru ekleri, arıza/talep fotoğrafları): uzantı listesi, boyut
/// sınırı, dosya adı temizliği. İçerik türünü sunucu belirler; istemcinin bildirdiğine güvenilmez.
/// </summary>
public static class UploadRules
{
    public const long MaxBytes = 10 * 1024 * 1024;

    /// <summary>İzin verilen uzantılar ve sunucunun döneceği içerik türleri.</summary>
    private static readonly Dictionary<string, string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp",
        [".gif"] = "image/gif",
        [".txt"] = "text/plain",
        [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xls"] = "application/vnd.ms-excel",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".ppt"] = "application/vnd.ms-powerpoint",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
    };

    /// <summary>Yüklemeye hazır dosya: temizlenmiş ad ve sunucunun belirlediği içerik türü.</summary>
    public sealed record PreparedFile(IFormFile File, string Name, string ContentType);

    /// <summary>
    /// Dosyaları doğrular (tür, boş dosya, 10 MB). Hata olursa <see cref="AppValidationException"/> (alan <c>files</c>).
    /// </summary>
    public static IReadOnlyList<PreparedFile> Prepare(IFormFileCollection upload)
    {
        if (upload.Count == 0)
            throw new AppValidationException("files", "Dosya seçilmedi.");

        var prepared = new List<PreparedFile>();
        foreach (var f in upload)
        {
            var name = CleanFileName(f.FileName);
            if (!AllowedTypes.TryGetValue(Path.GetExtension(name), out var type))
                throw new AppValidationException("files",
                    $"\"{name}\" desteklenmeyen bir dosya türü. İzin verilenler: PDF, görsel (JPG, PNG, WEBP, GIF), Word, Excel, PowerPoint, TXT.");
            if (f.Length == 0)
                throw new AppValidationException("files", $"\"{name}\" boş bir dosya.");
            if (f.Length > MaxBytes)
                throw new AppValidationException("files", $"\"{name}\" 10 MB sınırını aşıyor.");
            prepared.Add(new PreparedFile(f, name, type));
        }
        return prepared;
    }

    /// <summary>Yol parçalarını ve geçersiz karakterleri atar; en fazla 255 karakter (uzantı korunur).</summary>
    public static string CleanFileName(string? raw)
    {
        var name = Path.GetFileName((raw ?? "").Replace('\\', '/')).Trim();
        name = new string(name.Where(c => !char.IsControl(c) && !Path.GetInvalidFileNameChars().Contains(c)).ToArray());
        if (name.Length == 0) name = "dosya";
        if (name.Length > 255)
        {
            var ext = Path.GetExtension(name);
            name = name[..(255 - ext.Length)] + ext;
        }
        return name;
    }
}
