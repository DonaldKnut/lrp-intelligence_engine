using Lrp.Application.Common;
using Lrp.Application.Options;
using Lrp.Application.Ports;
using Lrp.Domain.Entities;
using Lrp.Domain.Enums;
using Lrp.Infrastructure.Persistence;
using Lrp.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Lrp.Infrastructure.Providers;

public sealed class InternalPayeIssuer(
    AppDbContext db,
    ICryptoService crypto,
    IOptions<PayeOptions> payeOptions) : IPayeIssuer
{
    public async Task<PayeIssueResult> IssueProfileIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var existing = await db.PayeProfiles.FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
        if (existing is not null)
            return new PayeIssueResult { ProfileId = existing.ProfileId, IssuerMode = existing.IssuerMode };

        var opts = payeOptions.Value;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var profileId = crypto.GeneratePayeProfileId(opts.IdPrefix, DateTime.UtcNow.Year);
            if (await db.PayeProfiles.AnyAsync(p => p.ProfileId == profileId, cancellationToken))
                continue;

            db.PayeProfiles.Add(new PayeProfile
            {
                Id = Guid.NewGuid(),
                ProfileId = profileId,
                UserId = userId,
                IssuerMode = opts.IssuerMode,
                Immutable = true,
                IssuedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
            return new PayeIssueResult { ProfileId = profileId, IssuerMode = opts.IssuerMode };
        }

        throw new InvalidOperationException("Unable to issue unique PAYE profile ID");
    }
}

public sealed class StubSmsSender(ILogger<StubSmsSender> logger) : ISmsSender
{
    public Task SendOtpAsync(string phoneE164, string message, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("STUB SMS to {Phone}: {Message}", phoneE164, message);
        return Task.CompletedTask;
    }
}

public sealed class StubLlmIntentMapper : ILlmIntentMapper
{
    public Task<LlmIntentResult> MapQuestionToIntentAsync(string question, string catalogSummary, CancellationToken cancellationToken = default)
    {
        var q = question.ToLowerInvariant();
        if (q.Contains('?') && q.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length < 3)
        {
            return Task.FromResult(new LlmIntentResult
            {
                Status = "clarification",
                ClarificationQuestion = "Which metric and time range should I use (e.g. total revenue last month by LGA)?"
            });
        }

        string? metricId = null;
        var dimensions = new List<string> { "period_month" };

        if (q.Contains("lga"))
        {
            metricId = "revenue_by_lga";
            dimensions.Add("lga");
        }
        else if (q.Contains("ward"))
        {
            metricId = "revenue_by_ward";
            dimensions.Add("ward");
        }
        else if (q.Contains("street"))
        {
            metricId = "revenue_by_street";
            dimensions.Add("street");
        }
        else if (q.Contains("collection") || q.Contains("count"))
        {
            metricId = "collection_count";
        }
        else if (q.Contains("average") || q.Contains("avg"))
        {
            metricId = "avg_payment";
        }
        else if (q.Contains("revenue") || q.Contains("total"))
        {
            metricId = "total_revenue";
        }

        if (metricId is null)
        {
            return Task.FromResult(new LlmIntentResult
            {
                Status = "unsupported",
                UnsupportedReason = "Question is not supported by the approved analytics catalog."
            });
        }

        return Task.FromResult(new LlmIntentResult
        {
            Status = "success",
            MetricId = metricId,
            Dimensions = dimensions,
            Explanation = $"Mapped to approved metric {metricId} via stub intent mapper.",
            Filters = new LlmIntentFilters()
        });
    }
}

public sealed class EnvSecretsProvider : ISecretsProvider
{
    public Task<string?> GetSecretAsync(string key, CancellationToken cancellationToken = default) =>
        Task.FromResult(Environment.GetEnvironmentVariable(key));
}

public sealed class StubEbsClient : IEbsClient
{
    public string AdapterName => "stub";

    public Task<EbsHealthResult> HealthCheckAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new EbsHealthResult { Ok = true, Message = "stub-ok" });

    public Task<IReadOnlyList<EbsRevenueRecord>> PullIncrementalAsync(
        DateTime sinceUtc,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<EbsRevenueRecord>>([]);
}

public sealed class HangfireAnalyticsJobScheduler(
    IOptions<QueueOptions> queueOptions,
    ILogger<HangfireAnalyticsJobScheduler> logger) : IAnalyticsJobScheduler
{
    public Task EnqueueForecastAsync(string? metricId = null, CancellationToken cancellationToken = default)
    {
        if (!queueOptions.Value.Enabled)
        {
            logger.LogInformation("Queue disabled; forecast job not enqueued for {MetricId}", metricId);
            return Task.CompletedTask;
        }

        Hangfire.BackgroundJob.Enqueue<Lrp.Application.Services.IForecastingService>(
            s => s.ProcessForecastJobAsync(metricId, CancellationToken.None));
        return Task.CompletedTask;
    }

    public Task EnqueueAnomalyAsync(string? metricId = null, CancellationToken cancellationToken = default)
    {
        if (!queueOptions.Value.Enabled)
        {
            logger.LogInformation("Queue disabled; anomaly job not enqueued for {MetricId}", metricId);
            return Task.CompletedTask;
        }

        Hangfire.BackgroundJob.Enqueue<Lrp.Application.Services.IForecastingService>(
            s => s.ProcessAnomalyJobAsync(metricId, CancellationToken.None));
        return Task.CompletedTask;
    }
}
