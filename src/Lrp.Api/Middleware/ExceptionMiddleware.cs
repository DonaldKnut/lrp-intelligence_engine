using System.Text.Json;
using Lrp.Application.Common;

namespace Lrp.Api.Middleware;

public sealed class ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (AppException ex)
        {
            logger.LogWarning(ex, "Handled app exception");
            context.Response.StatusCode = ex.StatusCode;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new
            {
                statusCode = ex.StatusCode,
                message = ex.Message,
                error = ex.Error,
                timestamp = DateTime.UtcNow.ToString("O")
            }));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception");
            context.Response.StatusCode = 500;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new
            {
                statusCode = 500,
                message = "Internal server error",
                error = "Internal Server Error",
                timestamp = DateTime.UtcNow.ToString("O")
            }));
        }
    }
}
