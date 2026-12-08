using Core;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace Api.Infrastructure;

public sealed class GlobalExceptionHandler(
    IProblemDetailsService problems,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        (int Status, string? Detail) r = exception switch
        {
            DomainException de => (StatusCodes.Status409Conflict, de.Message),
            BadHttpRequestException bad => (bad.StatusCode, "Запит має некоректний формат."),
            _ => (StatusCodes.Status500InternalServerError, null)
        };

        if (r.Status >= 500)
            logger.LogError(exception, "Необроблений виняток під час {Method} {Path}",
                context.Request.Method, context.Request.Path);

        context.Response.StatusCode = r.Status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = r.Status,
                Title = ReasonPhrases.GetReasonPhrase(r.Status),
                Detail = r.Detail
            }
        });
    }
}
