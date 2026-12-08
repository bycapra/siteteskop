using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Siteteskop.Shared.Errors;

/// <summary>Tüm hataları RFC 7807 ProblemDetails olarak döndürür.</summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        ProblemDetails problem = exception switch
        {
            AppValidationException v => new ValidationProblemDetails(v.Errors)
            {
                Status = v.StatusCode, Title = v.Title, Detail = v.Message,
            },
            AppException app => new ProblemDetails
            {
                Status = app.StatusCode, Title = app.Title, Detail = app.Message,
            },
            BadHttpRequestException bad => new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest, Title = "Geçersiz istek", Detail = bad.Message,
            },
            _ => new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Sunucu hatası",
                Detail = "Beklenmeyen bir hata oluştu.",
            },
        };

        if (problem.Status >= 500)
            logger.LogError(exception, "İşlenmeyen hata");

        context.Response.StatusCode = problem.Status!.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = problem,
            Exception = exception,
        });
    }
}
