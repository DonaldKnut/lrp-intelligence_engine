using System.Text.Json;
using Lrp.Application.Common;

namespace Lrp.Api.Middleware;

public sealed class ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (AppException ex)
        {
            var path = context.Request.Path.Value ?? "";
            var method = context.Request.Method;
            if (path.Contains("/auth/", StringComparison.OrdinalIgnoreCase))
            {
                logger.LogWarning(
                    ex,
                    "AUTH {Method} {Path} failed: status={StatusCode} error={Error} message={Message} ip={Ip}",
                    method,
                    path,
                    ex.StatusCode,
                    ex.Error,
                    ex.Message,
                    context.Connection.RemoteIpAddress?.ToString());
            }
            else
            {
                logger.LogWarning(
                    ex,
                    "Handled app exception {Method} {Path} status={StatusCode} message={Message}",
                    method,
                    path,
                    ex.StatusCode,
                    ex.Message);
            }

            await WriteErrorAsync(context, ex.StatusCode, ex.Message, ex.Error);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Unhandled exception {Method} {Path} ip={Ip}",
                context.Request.Method,
                context.Request.Path.Value,
                context.Connection.RemoteIpAddress?.ToString());

            await WriteErrorAsync(context, 500, "Internal server error", "Internal Server Error");
        }
    }

    private static Task WriteErrorAsync(HttpContext context, int statusCode, string message, string error)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";
        return context.Response.WriteAsync(JsonSerializer.Serialize(new
        {
            statusCode,
            message,
            error,
            timestamp = DateTime.UtcNow.ToString("O")
        }, JsonOpts));
    }
}
