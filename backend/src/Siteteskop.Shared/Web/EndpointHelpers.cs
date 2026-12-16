using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Siteteskop.Shared.Errors;

namespace Siteteskop.Shared.Web;

/// <summary>İstek gövdesini FluentValidation ile doğrulayan endpoint filtresi.</summary>
public sealed class ValidationFilter<T> : IEndpointFilter where T : class
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var validator = context.HttpContext.RequestServices.GetService<IValidator<T>>();
        var model = context.Arguments.OfType<T>().FirstOrDefault();

        if (validator is not null && model is not null)
        {
            var result = await validator.ValidateAsync(model, context.HttpContext.RequestAborted);
            if (!result.IsValid)
                throw new AppValidationException(result.ToDictionary());
        }

        return await next(context);
    }
}

public static class EndpointExtensions
{
    /// <summary>Endpoint'e <typeparamref name="T"/> için doğrulama ekler.</summary>
    public static RouteHandlerBuilder Validate<T>(this RouteHandlerBuilder builder) where T : class
        => builder.AddEndpointFilter<ValidationFilter<T>>();
}

/// <summary>Sayfalı liste sonucu.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize);

/// <summary>Sayfalama parametreleri (query string).</summary>
public record PageQuery(int Page = 1, int PageSize = 25)
{
    public int SafePage => Page < 1 ? 1 : Page;
    public int SafePageSize => PageSize is < 1 or > 200 ? 25 : PageSize;
    public int Skip => (SafePage - 1) * SafePageSize;
}

/// <summary>Toplu silme isteği. İşlem hep-ya-da-hiç (tek işlemde) uygulanır.</summary>
public sealed record BulkDeleteRequest(IReadOnlyList<Guid> Ids)
{
    public const int MaxItems = 500;

    /// <summary>Tekrarsız kimlik listesi; boş veya çok büyükse doğrulama hatası fırlatır.</summary>
    public List<Guid> DistinctIds()
    {
        var ids = (Ids ?? []).Distinct().ToList();
        if (ids.Count == 0)
            throw new AppValidationException("ids", "Silinecek kayıt seçilmedi.");
        if (ids.Count > MaxItems)
            throw new AppValidationException("ids", $"Tek seferde en fazla {MaxItems} kayıt silinebilir.");
        return ids;
    }
}

public sealed record BulkDeleteResult(int DeletedCount);
