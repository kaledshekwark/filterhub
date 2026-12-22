using FilterHub.Application.Common;
using FilterHub.Application.Orders;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FilterHub.Api.Errors;

/// <summary>
/// The single place where exceptions become HTTP responses. Expected failures (AppException) keep their
/// message; anything else becomes a generic 500 with no exception details, so stack traces never leak.
/// </summary>
public sealed class GlobalExceptionHandler(IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Not found"),
            InvalidInputException => (StatusCodes.Status400BadRequest, "Invalid input"),
            OrderRejectedException => (StatusCodes.Status409Conflict, "Order rejected"),
            ConflictException => (StatusCodes.Status409Conflict, "Conflict"),
            InvalidCredentialsException => (StatusCodes.Status401Unauthorized, "Invalid credentials"),
            InvalidRefreshTokenException => (StatusCodes.Status401Unauthorized, "Invalid refresh token"),
            AccountLockedException => (StatusCodes.Status423Locked, "Account locked"),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "The resource was changed by another request"),
            BadHttpRequestException bad => (bad.StatusCode, "Bad request"),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred"),
        };

        if (status >= 500)
        {
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        }

        if (exception is AccountLockedException locked)
        {
            var seconds = Math.Max(1, (int)Math.Ceiling((locked.LockedUntil - DateTimeOffset.UtcNow).TotalSeconds));
            httpContext.Response.Headers.RetryAfter = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = exception is AppException ? exception.Message : null,
        };
        if (exception is OrderRejectedException rejected)
        {
            problem.Extensions["lines"] = rejected.Lines;
        }

        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problem,
        });
    }
}
