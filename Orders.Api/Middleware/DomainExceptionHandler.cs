using Microsoft.AspNetCore.Diagnostics;
using Orders.Domain.Exceptions;

namespace Orders.Api.Middleware;

/// <summary>Maps domain/argument rule violations to RFC 7807 problem details (400) instead of a 500.</summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not (DomainRuleViolationException or ArgumentException))
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails =
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid order request",
                Detail = exception.Message
            }
        });
    }
}
