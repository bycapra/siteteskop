namespace Siteteskop.Shared.Errors;

/// <summary>Uygulama iş kuralı hatalarının tabanı; HTTP durum koduna çevrilir.</summary>
public abstract class AppException(string message, int statusCode, string title) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Title { get; } = title;
}

public sealed class NotFoundException(string message = "Kayıt bulunamadı.")
    : AppException(message, 404, "Bulunamadı");

public sealed class ConflictException(string message)
    : AppException(message, 409, "Çakışma");

public sealed class ForbiddenException(string message = "Bu işlem için yetkiniz yok.")
    : AppException(message, 403, "Yetkisiz işlem");

public sealed class UnauthorizedException(string message = "Kimlik doğrulanamadı.")
    : AppException(message, 401, "Yetkisiz");

public sealed class AppValidationException : AppException
{
    public IDictionary<string, string[]> Errors { get; }

    public AppValidationException(IDictionary<string, string[]> errors)
        : base("Bir veya daha fazla doğrulama hatası oluştu.", 400, "Doğrulama hatası") => Errors = errors;

    public AppValidationException(string field, string error)
        : this(new Dictionary<string, string[]> { [field] = [error] }) { }
}
