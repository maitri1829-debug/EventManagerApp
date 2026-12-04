using System.Text.Json;
using EventManagement.Domain.Exceptions;

namespace EventManagement.Api.Middleware;

/// <summary>Turns application exceptions into RFC 7807 problem-details responses.</summary>
public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            var (status, title) = ex switch
            {
                Application.Common.ValidationException => (StatusCodes.Status400BadRequest, "Validation failed"),
                NotFoundException => (StatusCodes.Status404NotFound, "Not found"),
                UnauthorizedException => (StatusCodes.Status401Unauthorized, "Unauthorized"),
                ForbiddenException => (StatusCodes.Status403Forbidden, "Forbidden"),
                ConflictException or DomainException or ConcurrencyConflictException => (StatusCodes.Status409Conflict, "Conflict"),
                _ => (StatusCodes.Status500InternalServerError, "Unexpected error")
            };

            if (status == StatusCodes.Status500InternalServerError)
                logger.LogError(ex, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);

            // Plain dictionary => predictable RFC 7807 shape, including the "errors" map for validation failures.
            var problem = new Dictionary<string, object?>
            {
                ["status"] = status,
                ["title"] = title,
                ["detail"] = status == StatusCodes.Status500InternalServerError ? "An unexpected error occurred." : ex.Message
            };
            if (ex is Application.Common.ValidationException v) problem["errors"] = v.Errors;

            context.Response.Clear();
            context.Response.StatusCode = status;
            await context.Response.WriteAsJsonAsync(problem, (JsonSerializerOptions?)null, "application/problem+json");
        }
    }
}
