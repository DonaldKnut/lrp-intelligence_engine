using System.Security.Claims;
using System.Text.Json;
using Lrp.Application.Auth;
using Lrp.Application.Chat;
using Lrp.Application.Common;
using Lrp.Application.Ports;
using Lrp.Application.Services;
using Lrp.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Lrp.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
[EnableRateLimiting("auth")]
public sealed class AuthController(IAuthService auth) : ControllerBase
{
    private RequestMeta Meta() => new()
    {
        IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
        UserAgent = Request.Headers.UserAgent.ToString()
    };

    [AllowAnonymous]
    [HttpPost("register")]
    public Task<object> Register([FromBody] RegisterRequest request, CancellationToken ct) =>
        auth.RegisterAsync(request, ct);

    [AllowAnonymous]
    [HttpPost("verify-phone")]
    public Task<object> VerifyPhone([FromBody] VerifyPhoneRequest request, CancellationToken ct) =>
        auth.VerifyPhoneAsync(request, ct);

    [AllowAnonymous]
    [HttpPost("resend-code")]
    public Task<object> ResendCode([FromBody] ResendCodeRequest request, CancellationToken ct) =>
        auth.ResendCodeAsync(request, ct);

    [AllowAnonymous]
    [HttpPost("login")]
    public Task<object> Login([FromBody] LoginRequest request, CancellationToken ct) =>
        auth.LoginAsync(request, Meta(), ct);

    [AllowAnonymous]
    [HttpPost("refresh")]
    public Task<object> Refresh([FromBody] RefreshRequest request, CancellationToken ct) =>
        auth.RefreshAsync(request.RefreshToken, Meta(), ct);

    [AllowAnonymous]
    [HttpPost("logout")]
    public Task<object> Logout([FromBody] LogoutRequest request, CancellationToken ct) =>
        auth.LogoutAsync(request.RefreshToken, cancellationToken: ct);
}

[ApiController]
[Route("api/v1/users")]
[Authorize]
public sealed class UsersController(IUsersService users) : ControllerBase
{
    [HttpGet("me")]
    public Task<object> Me(CancellationToken ct) =>
        users.GetMeAsync(User.GetUserId(), ct);
}

[ApiController]
[Route("api/v1/dashboard")]
[Authorize]
public sealed class DashboardController(IDashboardService dashboard) : ControllerBase
{
    [HttpGet("summary")]
    public Task<object> Summary(CancellationToken ct) =>
        dashboard.SummaryAsync(User.ToRequestUser(), ct);

    [HttpGet("geography")]
    public Task<object> Geography(CancellationToken ct) =>
        dashboard.GeographyBreakdownAsync(User.ToRequestUser(), ct);
}

[ApiController]
[Route("api/v1/chat")]
[Authorize]
[EnableRateLimiting("auth")]
public sealed class ChatController(IChatService chat) : ControllerBase
{
    /// <summary>
    /// Nigerian tax intelligence chat: grounded law/compliance knowledge + optional live SQL revenue analytics.
    /// </summary>
    [HttpPost]
    public Task<ChatResponse> Chat([FromBody] ChatRequest request, CancellationToken ct) =>
        chat.ChatAsync(User.ToRequestUser(), request, ct);

    [HttpGet("conversations")]
    public Task<IReadOnlyList<ChatConversationSummary>> ListConversations(CancellationToken ct) =>
        chat.ListConversationsAsync(User.GetUserId(), ct);

    [HttpGet("conversations/{conversationId:guid}")]
    public Task<ChatConversationDetail> GetConversation(Guid conversationId, CancellationToken ct) =>
        chat.GetConversationAsync(User.GetUserId(), conversationId, ct);

    [HttpDelete("conversations/{conversationId:guid}")]
    public async Task<IActionResult> DeleteConversation(Guid conversationId, CancellationToken ct)
    {
        await chat.DeleteConversationAsync(User.GetUserId(), conversationId, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/v1/analytics")]
[Authorize]
public sealed class AnalyticsController(
    IAnalyticsService analytics,
    IForecastingService forecasting) : ControllerBase
{
    [HttpPost("query")]
    public Task<object> Query([FromBody] AnalyticsQueryRequest request, CancellationToken ct) =>
        analytics.QueryAsync(User.ToRequestUser(), request, ct);

    [HttpGet("forecasts")]
    public Task<object> Forecasts([FromQuery] string? metricId, CancellationToken ct) =>
        forecasting.ListForecastsAsync(User.ToRequestUser(), metricId, ct);

    [HttpGet("anomalies")]
    public Task<object> Anomalies([FromQuery] string? metricId, CancellationToken ct) =>
        forecasting.ListAnomaliesAsync(User.ToRequestUser(), metricId, ct);

    [HttpPost("jobs/forecast")]
    [Authorize(Roles = $"{UserRoles.PlatformAdmin},{UserRoles.AgencyAdmin}")]
    public async Task<object> EnqueueForecast([FromQuery] string? metricId, CancellationToken ct)
    {
        // Optional producer endpoint (Nest lacked enqueue path).
        var s = HttpContext.RequestServices.GetRequiredService<Lrp.Application.Ports.IAnalyticsJobScheduler>();
        await s.EnqueueForecastAsync(metricId, ct);
        return new { queued = true, kind = "forecast", metricId };
    }

    [HttpPost("jobs/anomaly")]
    [Authorize(Roles = $"{UserRoles.PlatformAdmin},{UserRoles.AgencyAdmin}")]
    public async Task<object> EnqueueAnomaly([FromQuery] string? metricId, CancellationToken ct)
    {
        var s = HttpContext.RequestServices.GetRequiredService<Lrp.Application.Ports.IAnalyticsJobScheduler>();
        await s.EnqueueAnomalyAsync(metricId, ct);
        return new { queued = true, kind = "anomaly", metricId };
    }
}

[ApiController]
[Route("api/v1/whatsapp")]
public sealed class WhatsAppController(IWhatsAppService whatsApp) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("webhook")]
    public IActionResult Verify(
        [FromQuery(Name = "hub.mode")] string? mode,
        [FromQuery(Name = "hub.verify_token")] string? token,
        [FromQuery(Name = "hub.challenge")] string? challenge)
    {
        var result = whatsApp.VerifyWebhook(mode, token, challenge);
        return Content(result, "text/plain");
    }

    [AllowAnonymous]
    [HttpPost("webhook")]
    public async Task<object> Inbound(CancellationToken ct)
    {
        Request.EnableBuffering();
        using var ms = new MemoryStream();
        await Request.Body.CopyToAsync(ms, ct);
        var raw = ms.ToArray();
        Request.Body.Position = 0;

        whatsApp.ValidateSignature(raw, Request.Headers["X-Hub-Signature-256"].ToString());
        using var doc = JsonDocument.Parse(raw);
        return await whatsApp.HandleInboundAsync(doc.RootElement.Clone(), ct);
    }

    [Authorize]
    [HttpPost("link")]
    public Task<object> Link([FromBody] LinkWhatsAppRequest request, CancellationToken ct) =>
        whatsApp.LinkPhoneAsync(User.GetUserId(), request, ct);
}

[ApiController]
[Route("api/v1/health")]
public sealed class HealthController(AppDbContextHealth health) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var ok = await health.CanConnectAsync(ct);
        return ok
            ? Ok(new { status = "ok", database = "up", timestamp = DateTime.UtcNow })
            : StatusCode(StatusCodes.Status503ServiceUnavailable, new { status = "degraded", database = "down", timestamp = DateTime.UtcNow });
    }
}

public sealed class AppDbContextHealth(Lrp.Infrastructure.Persistence.AppDbContext db)
{
    public Task<bool> CanConnectAsync(CancellationToken ct) => db.Database.CanConnectAsync(ct);
}

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        var sub = user.FindFirstValue("sub") ?? user.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.Parse(sub ?? throw new UnauthorizedAppException("Missing subject claim"));
    }

    public static RequestUser ToRequestUser(this ClaimsPrincipal user)
    {
        var status = user.FindFirstValue("status") ?? UserStatuses.Active;
        if (status != UserStatuses.Active)
            throw new ForbiddenAppException("Account is not active");

        return new RequestUser
        {
            UserId = user.GetUserId(),
            AgencyId = Guid.Parse(user.FindFirstValue("agencyId") ?? throw new UnauthorizedAppException("Missing agency claim")),
            Role = user.FindFirstValue("role") ?? user.FindFirstValue(ClaimTypes.Role) ?? UserRoles.AgencyUser,
            Status = status,
            PhoneE164 = user.FindFirstValue("phoneE164") ?? string.Empty
        };
    }
}
