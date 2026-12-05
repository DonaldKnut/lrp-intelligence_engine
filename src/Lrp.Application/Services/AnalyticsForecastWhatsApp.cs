using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Lrp.Application.Analytics;
using Lrp.Application.Auth;
using Lrp.Application.Chat;
using Lrp.Application.Common;
using Lrp.Application.Options;
using Lrp.Application.Ports;
using Lrp.Domain.Entities;
using Lrp.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Lrp.Application.Services;

public interface IAnalyticsService
{
    Task<object> QueryAsync(RequestUser user, AnalyticsQueryRequest request, CancellationToken cancellationToken = default);
}

public sealed class AnalyticsService(
    ILlmIntentMapper llm,
    IReportingQueryExecutor executor,
    IGeographyService geography,
    IAuditService audit,
    IOptions<LlmOptions> llmOptions) : IAnalyticsService
{
    public async Task<object> QueryAsync(RequestUser user, AnalyticsQueryRequest request, CancellationToken cancellationToken = default)
    {
        var questionForModel = llmOptions.Value.AllowPii ? request.Question : StripLikelyPii(request.Question);
        var intent = await llm.MapQuestionToIntentAsync(questionForModel, MetricCatalog.CatalogSummary(), cancellationToken);

        if (intent.Status == "clarification")
        {
            await audit.RecordAsync(AuditActions.AnalyticsUnsupported, user.UserId, "analytics_query", metadata: new { kind = "clarification" }, cancellationToken: cancellationToken);
            return new { kind = AnalyticsResultKinds.Clarification, clarificationQuestion = intent.ClarificationQuestion };
        }

        if (intent.Status == "unsupported" || string.IsNullOrWhiteSpace(intent.MetricId))
        {
            await audit.RecordAsync(AuditActions.AnalyticsUnsupported, user.UserId, "analytics_query", metadata: new { kind = "unsupported" }, cancellationToken: cancellationToken);
            return new
            {
                kind = AnalyticsResultKinds.Unsupported,
                message = intent.UnsupportedReason ?? "Question is not supported by the approved analytics catalog."
            };
        }

        var geoIds = await geography.FilterAuthorizedIdsAsync(user, request.GeographicUnitIds, cancellationToken);
        var metric = MetricCatalog.GetMetricOrThrow(intent.MetricId);
        foreach (var dim in intent.Dimensions ?? [])
        {
            if (!metric.AllowedDimensions.Contains(dim))
            {
                return new
                {
                    kind = AnalyticsResultKinds.Unsupported,
                    message = $"Dimension {dim} is not approved for {metric.Id}"
                };
            }
        }

        var plan = new QueryPlan
        {
            MetricId = intent.MetricId,
            Dimensions = intent.Dimensions ?? [],
            StartDate = intent.Filters?.StartDate ?? DateTime.UtcNow.AddDays(-30).ToString("yyyy-MM-dd"),
            EndDate = intent.Filters?.EndDate ?? DateTime.UtcNow.ToString("yyyy-MM-dd"),
            GeographicUnitIds = geoIds ?? [],
            AgencyId = user.AgencyId,
            MinAggregationCount = geography.GetMinAggregationCount()
        };

        executor.ValidatePlan(plan);
        var executed = await executor.ExecuteAsync(plan, cancellationToken);

        await audit.RecordAsync(
            AuditActions.AnalyticsQuery,
            user.UserId,
            "analytics_query",
            plan.MetricId,
            new { metricId = plan.MetricId, dimensions = plan.Dimensions, timeRange = new { start = plan.StartDate, end = plan.EndDate } },
            cancellationToken: cancellationToken);

        return new
        {
            kind = AnalyticsResultKinds.Result,
            metricId = plan.MetricId,
            explanation = intent.Explanation ?? $"Results for approved metric {plan.MetricId}.",
            timeRange = new { startDate = plan.StartDate, endDate = plan.EndDate },
            dataSource = new
            {
                kind = executed.Source.Kind,
                label = executed.Source.Label,
                freshnessAsOf = executed.Source.AsOf.ToString("O")
            },
            disclosure = new
            {
                minAggregationCount = plan.MinAggregationCount,
                suppressedForDisclosure = executed.Result.SuppressedForDisclosure
            },
            result = new { rows = executed.Result.Rows, rowCount = executed.Result.RowCount },
            caveats = new[]
            {
                "Results are limited to your agency and authorized geography.",
                "Only approved metrics and filters are available."
            }
        };
    }

    private static string StripLikelyPii(string question) =>
        System.Text.RegularExpressions.Regex.Replace(
            System.Text.RegularExpressions.Regex.Replace(question, @"\+?\d[\d\s\-()]{7,}\d", "[PHONE]"),
            @"[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}",
            "[EMAIL]",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
}

public interface IForecastingService
{
    Task<object> ListForecastsAsync(RequestUser user, string? metricId = null, CancellationToken cancellationToken = default);
    Task<object> ListAnomaliesAsync(RequestUser user, string? metricId = null, CancellationToken cancellationToken = default);
    Task ProcessForecastJobAsync(string? metricId = null, CancellationToken cancellationToken = default);
    Task ProcessAnomalyJobAsync(string? metricId = null, CancellationToken cancellationToken = default);
}

public sealed class ForecastingService(
    IAppDbContext db,
    IGeographyService geography,
    IAuditService audit,
    IAnalyticsJobScheduler scheduler) : IForecastingService
{
    public async Task<object> ListForecastsAsync(RequestUser user, string? metricId = null, CancellationToken cancellationToken = default)
    {
        _ = await geography.GetAuthorizedUnitIdsAsync(user, cancellationToken);
        await audit.RecordAsync(AuditActions.ForecastView, user.UserId, "analytics", metricId ?? "all", cancellationToken: cancellationToken);

        var runs = await db.AnalyticsRuns
            .Where(r => r.Kind == "forecast" && r.Status == "completed")
            .OrderByDescending(r => r.CompletedAt)
            .Take(20)
            .ToListAsync(cancellationToken);

        if (runs.Count == 0)
        {
            return new
            {
                items = new[]
                {
                    new
                    {
                        metricId = metricId ?? "total_revenue",
                        method = "seasonal_naive",
                        modelVersion = "demo-1.0",
                        period = new { start = DateTime.UtcNow.Date.ToString("yyyy-MM-dd"), end = DateTime.UtcNow.Date.AddDays(30).ToString("yyyy-MM-dd") },
                        value = 21500000,
                        confidenceInterval = new { lower = 18000000, upper = 25000000 },
                        isForecast = true,
                        caveats = new[] { "Demo forecast; not an observed fact." }
                    }
                }
            };
        }

        return new
        {
            items = runs.Select(r => new
            {
                id = r.Id,
                metricId = metricId ?? "total_revenue",
                method = r.ModelName,
                modelVersion = r.ModelVersion,
                period = new { start = r.PeriodStart, end = r.PeriodEnd },
                summary = r.ResultSummaryJson,
                isForecast = true,
                caveats = new[] { "Model output; not an observed fact." }
            })
        };
    }

    public async Task<object> ListAnomaliesAsync(RequestUser user, string? metricId = null, CancellationToken cancellationToken = default)
    {
        _ = await geography.GetAuthorizedUnitIdsAsync(user, cancellationToken);
        await audit.RecordAsync(AuditActions.AnomalyView, user.UserId, "analytics", metricId ?? "all", cancellationToken: cancellationToken);

        var runs = await db.AnalyticsRuns
            .Where(r => r.Kind == "anomaly" && r.Status == "completed")
            .OrderByDescending(r => r.CompletedAt)
            .Take(20)
            .ToListAsync(cancellationToken);

        if (runs.Count == 0)
        {
            return new
            {
                items = new[]
                {
                    new
                    {
                        metricId = metricId ?? "total_revenue",
                        method = "zscore_rolling_28d",
                        severity = "medium",
                        expectedRange = new { lower = 15000000, upper = 24000000 },
                        observed = 12000000,
                        caveats = new[] { "Demo anomaly signal; not a confirmed incident." }
                    }
                }
            };
        }

        return new
        {
            items = runs.Select(r => new
            {
                id = r.Id,
                metricId = metricId ?? "total_revenue",
                method = r.ModelName,
                modelVersion = r.ModelVersion,
                summary = r.ResultSummaryJson,
                caveats = new[] { "Model signal; not a confirmed incident." }
            })
        };
    }

    public Task ProcessForecastJobAsync(string? metricId = null, CancellationToken cancellationToken = default) =>
        CompleteRunAsync("forecast", "seasonal_naive", "1.0.0", metricId, cancellationToken);

    public Task ProcessAnomalyJobAsync(string? metricId = null, CancellationToken cancellationToken = default) =>
        CompleteRunAsync("anomaly", "zscore_rolling_28d", "1.0.0", metricId, cancellationToken);

    public Task EnqueueDemoJobsAsync(CancellationToken cancellationToken = default) =>
        Task.WhenAll(
            scheduler.EnqueueForecastAsync("total_revenue", cancellationToken),
            scheduler.EnqueueAnomalyAsync("total_revenue", cancellationToken));

    private async Task CompleteRunAsync(string kind, string model, string version, string? metricId, CancellationToken cancellationToken)
    {
        var run = new AnalyticsRun
        {
            Id = Guid.NewGuid(),
            Kind = kind,
            ModelName = model,
            ModelVersion = version,
            Status = "running",
            ParametersJson = JsonSerializer.Serialize(new { metricId }),
            PeriodStart = DateTime.UtcNow.Date.AddDays(-30),
            PeriodEnd = DateTime.UtcNow.Date,
            CreatedAt = DateTime.UtcNow
        };
        db.AnalyticsRuns.Add(run);
        await db.SaveChangesAsync(cancellationToken);

        run.Status = "completed";
        run.CompletedAt = DateTime.UtcNow;
        run.ResultSummaryJson = JsonSerializer.Serialize(new
        {
            metricId = metricId ?? "total_revenue",
            placeholder = true,
            note = "Worker placeholder result pending production model."
        });
        await db.SaveChangesAsync(cancellationToken);
    }
}

public interface IWhatsAppService
{
    string VerifyWebhook(string? mode, string? token, string? challenge);
    void ValidateSignature(byte[] rawBody, string? signatureHeader);
    Task<object> HandleInboundAsync(JsonElement payload, CancellationToken cancellationToken = default);
    Task<object> LinkPhoneAsync(Guid userId, LinkWhatsAppRequest request, CancellationToken cancellationToken = default);
}

public sealed class WhatsAppService(
    IAppDbContext db,
    IUsersService users,
    IChatService chat,
    IAuditService audit,
    ICryptoService crypto,
    IPhoneNormalizer phoneNormalizer,
    IWhatsAppOutboundSender outbound,
    IOptions<WhatsAppOptions> whatsAppOptions,
    ILogger<WhatsAppService> logger) : IWhatsAppService
{
    private const string WhatsAppConversationTitle = "WhatsApp";
    private const int WhatsAppMaxReplyChars = 3500;
    public string VerifyWebhook(string? mode, string? token, string? challenge)
    {
        var verifyToken = whatsAppOptions.Value.VerifyToken;
        if (mode == "subscribe" && !string.IsNullOrEmpty(token) && token == verifyToken && !string.IsNullOrEmpty(challenge))
            return challenge;
        throw new UnauthorizedAppException("Webhook verification failed");
    }

    public void ValidateSignature(byte[] rawBody, string? signatureHeader)
    {
        var appSecret = whatsAppOptions.Value.AppSecret;
        if (string.IsNullOrEmpty(appSecret))
            throw new UnauthorizedAppException("WhatsApp app secret not configured");
        if (string.IsNullOrEmpty(signatureHeader) || !signatureHeader.StartsWith("sha256=", StringComparison.Ordinal))
            throw new UnauthorizedAppException("Missing WhatsApp signature");

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(appSecret));
        var expected = Convert.ToHexString(hmac.ComputeHash(rawBody)).ToLowerInvariant();
        var provided = signatureHeader["sha256=".Length..];
        var a = Encoding.UTF8.GetBytes(expected);
        var b = Encoding.UTF8.GetBytes(provided.ToLowerInvariant());
        if (a.Length != b.Length || !CryptographicOperations.FixedTimeEquals(a, b))
            throw new UnauthorizedAppException("Invalid WhatsApp signature");
    }

    public async Task<object> HandleInboundAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        var idempotencyKey = ExtractIdempotencyKey(payload);
        if (await db.WhatsAppWebhookEvents.AnyAsync(e => e.IdempotencyKey == idempotencyKey, cancellationToken))
            return new { status = "duplicate_ignored" };

        var evt = new WhatsAppWebhookEvent
        {
            Id = Guid.NewGuid(),
            IdempotencyKey = idempotencyKey,
            EventType = "inbound_message",
            FromPhoneE164 = ExtractFromPhone(payload),
            Status = "received",
            PayloadSummaryJson = JsonSerializer.Serialize(new
            {
                hasEntry = payload.TryGetProperty("entry", out var entry) && entry.ValueKind == JsonValueKind.Array
            }),
            CreatedAt = DateTime.UtcNow
        };
        db.WhatsAppWebhookEvents.Add(evt);
        await db.SaveChangesAsync(cancellationToken);

        _ = Task.Run(async () =>
        {
            try { await ProcessEventAsync(evt.Id, payload, CancellationToken.None); }
            catch (Exception ex) { logger.LogError(ex, "WhatsApp event processing failed"); }
        }, CancellationToken.None);

        return new { status = "accepted" };
    }

    public async Task<object> LinkPhoneAsync(Guid userId, LinkWhatsAppRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Code) || request.Code.Length < 4)
            throw new BadRequestAppException("Verification code required to link WhatsApp");

        var phoneE164 = phoneNormalizer.NormalizeToE164(request.Phone);
        var verification = await db.PhoneVerifications
            .Where(v => v.UserId == userId && v.PhoneE164 == phoneE164 && !v.Consumed &&
                        (v.Purpose == "whatsapp_link" || v.Purpose == "registration"))
            .OrderByDescending(v => v.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (verification is null)
            throw new BadRequestAppException("No active verification code");
        if (verification.ExpiresAt < DateTime.UtcNow)
            throw new BadRequestAppException("Verification code expired");
        if (verification.AttemptCount >= verification.MaxAttempts)
            throw new ForbiddenAppException("Too many verification attempts");

        verification.AttemptCount += 1;
        await db.SaveChangesAsync(cancellationToken);

        if (crypto.Sha256(request.Code.Trim()) != verification.CodeHash)
            throw new UnauthorizedAppException("Invalid verification code");

        verification.Consumed = true;
        await db.SaveChangesAsync(cancellationToken);

        var user = await users.LinkWhatsAppAsync(userId, phoneE164, cancellationToken);
        await audit.RecordAsync(AuditActions.WhatsAppLinked, userId, "user", userId.ToString(), new { whatsappPhoneE164 = phoneE164 }, cancellationToken: cancellationToken);

        return new { linked = true, whatsappPhoneE164 = user.WhatsappPhoneE164 };
    }

    private async Task ProcessEventAsync(Guid eventId, JsonElement payload, CancellationToken cancellationToken)
    {
        var evt = await db.WhatsAppWebhookEvents.FirstOrDefaultAsync(e => e.Id == eventId, cancellationToken);
        if (evt is null) return;

        var from = ExtractFromPhone(payload);
        var text = ExtractText(payload);
        if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(text))
        {
            evt.Status = "ignored";
            evt.ProcessedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        var user = await users.FindByWhatsAppPhoneAsync(from, cancellationToken);
        if (user is null || user.Status != UserStatuses.Active)
        {
            evt.Status = "unauthorized";
            evt.ProcessedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Unauthorized WhatsApp sender {From}", from);
            await outbound.SendTextAsync(from,
                "LRP: this WhatsApp number is not linked to an active account. Open the app and use WhatsApp link with your OTP.",
                cancellationToken);
            return;
        }

        var conversationId = await db.ChatConversations
            .Where(c => c.UserId == user.Id && c.Title == WhatsAppConversationTitle)
            .OrderByDescending(c => c.UpdatedAt)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var requestUser = new RequestUser
        {
            UserId = user.Id,
            AgencyId = user.AgencyId,
            Role = user.Role,
            Status = user.Status,
            PhoneE164 = user.PhoneE164
        };

        var response = await chat.ChatAsync(
            requestUser,
            new ChatRequest
            {
                Message = text,
                ConversationId = conversationId,
                Mode = "auto"
            },
            cancellationToken);

        if (conversationId is null)
        {
            var created = await db.ChatConversations.FirstOrDefaultAsync(c => c.Id == response.ConversationId, cancellationToken);
            if (created is not null)
            {
                created.Title = WhatsAppConversationTitle;
                created.UpdatedAt = DateTime.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
            }
        }

        await audit.RecordAsync(
            AuditActions.WhatsAppQuery,
            user.Id,
            "whatsapp",
            eventId.ToString(),
            new { response.Kind, response.Meta.Intent, conversationId = response.ConversationId },
            cancellationToken: cancellationToken);

        await outbound.SendTextAsync(from, FormatWhatsAppReply(response), cancellationToken);

        evt.Status = "processed";
        evt.ProcessedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    private static string FormatWhatsAppReply(ChatResponse response)
    {
        var sb = new StringBuilder();
        sb.AppendLine(StripMarkdownForWhatsApp(response.Answer));

        if (response.DidYouKnow.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Did you know:");
            sb.AppendLine($"• {response.DidYouKnow[0]}");
        }

        if (response.ComplianceNotes.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Compliance note:");
            sb.AppendLine($"• {response.ComplianceNotes[0]}");
        }

        sb.AppendLine();
        sb.Append("— LRP Tax Intelligence (decision support, not formal legal advice)");

        var text = sb.ToString().Trim();
        if (text.Length <= WhatsAppMaxReplyChars)
            return text;

        return text[..(WhatsAppMaxReplyChars - 1)] + "…";
    }

    private static string StripMarkdownForWhatsApp(string markdown)
    {
        var text = Regex.Replace(markdown, @"```[\s\S]*?```", "[code omitted]");
        text = Regex.Replace(text, @"^#{1,6}\s*", "", RegexOptions.Multiline);
        text = Regex.Replace(text, @"\*\*(.+?)\*\*", "$1");
        text = Regex.Replace(text, @"\*(.+?)\*", "$1");
        text = Regex.Replace(text, @"`([^`]+)`", "$1");
        text = Regex.Replace(text, @"\[([^\]]+)\]\([^)]+\)", "$1");
        return text.Trim();
    }

    private static string ExtractIdempotencyKey(JsonElement payload)
    {
        try
        {
            var entry = payload.GetProperty("entry")[0];
            var id = entry.GetProperty("id").GetString();
            var messageId = entry.GetProperty("changes")[0].GetProperty("value").GetProperty("messages")[0].GetProperty("id").GetString();
            if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(messageId))
                return $"{id}:{messageId}";
            if (!string.IsNullOrEmpty(id)) return id!;
        }
        catch { /* fallback */ }

        return $"fallback:{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}:{Guid.NewGuid():N}"[..40];
    }

    private string? ExtractFromPhone(JsonElement payload)
    {
        try
        {
            var from = payload.GetProperty("entry")[0].GetProperty("changes")[0].GetProperty("value").GetProperty("messages")[0].GetProperty("from").GetString();
            return string.IsNullOrEmpty(from) ? null : phoneNormalizer.NormalizeToE164("+" + from.TrimStart('+'));
        }
        catch { return null; }
    }

    private static string? ExtractText(JsonElement payload)
    {
        try
        {
            return payload.GetProperty("entry")[0].GetProperty("changes")[0].GetProperty("value").GetProperty("messages")[0].GetProperty("text").GetProperty("body").GetString();
        }
        catch { return null; }
    }
}
