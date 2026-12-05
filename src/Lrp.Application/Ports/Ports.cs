namespace Lrp.Application.Ports;

public interface IPayeIssuer
{
    Task<PayeIssueResult> IssueProfileIdAsync(Guid userId, CancellationToken cancellationToken = default);
}

public sealed class PayeIssueResult
{
    public required string ProfileId { get; init; }
    public required string IssuerMode { get; init; }
}

public interface ISmsSender
{
    Task SendOtpAsync(string phoneE164, string message, CancellationToken cancellationToken = default);
}

public interface ILlmIntentMapper
{
    Task<LlmIntentResult> MapQuestionToIntentAsync(string question, string catalogSummary, CancellationToken cancellationToken = default);
}

public sealed class LlmIntentResult
{
    public required string Status { get; init; } // success | clarification | unsupported
    public string? MetricId { get; init; }
    public List<string>? Dimensions { get; init; }
    public LlmIntentFilters? Filters { get; init; }
    public string? Explanation { get; init; }
    public string? ClarificationQuestion { get; init; }
    public string? UnsupportedReason { get; init; }
}

public sealed class LlmIntentFilters
{
    public string? StartDate { get; init; }
    public string? EndDate { get; init; }
}

public interface ISecretsProvider
{
    Task<string?> GetSecretAsync(string key, CancellationToken cancellationToken = default);
}

public interface IEbsClient
{
    string AdapterName { get; }
    Task<EbsHealthResult> HealthCheckAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EbsRevenueRecord>> PullIncrementalAsync(DateTime sinceUtc, CancellationToken cancellationToken = default);
}

public sealed class EbsHealthResult
{
    public bool Ok { get; init; }
    public string Message { get; init; } = string.Empty;
}

public sealed class EbsRevenueRecord
{
    public required Guid AgencyId { get; init; }
    public required Guid GeographicUnitId { get; init; }
    public required DateTime CollectedAt { get; init; }
    public required decimal Amount { get; init; }
    public string Currency { get; init; } = "NGN";
    public required string ExternalRef { get; init; }
}

public interface IEbsIngestService
{
    Task<object> SyncAsync(CancellationToken cancellationToken = default);
}

public sealed class QueryPlan
{
    public required string MetricId { get; init; }
    public List<string> Dimensions { get; init; } = [];
    public required string StartDate { get; init; }
    public required string EndDate { get; init; }
    public List<Guid> GeographicUnitIds { get; init; } = [];
    public Guid AgencyId { get; init; }
    public int MinAggregationCount { get; init; } = 5;
}

public sealed class QueryExecutionResult
{
    public required QueryResultPayload Result { get; init; }
    public required QuerySourcePayload Source { get; init; }
}

public sealed class QueryResultPayload
{
    public List<Dictionary<string, object?>> Rows { get; init; } = [];
    public int RowCount { get; init; }
    public bool SuppressedForDisclosure { get; init; }
}

public sealed class QuerySourcePayload
{
    public required string Kind { get; init; }
    public required string Label { get; init; }
    public DateTime AsOf { get; init; }
}

public interface IReportingQueryExecutor
{
    void ValidatePlan(QueryPlan plan);
    Task<QueryExecutionResult> ExecuteAsync(QueryPlan plan, CancellationToken cancellationToken = default);
}

public interface IAnalyticsJobScheduler
{
    Task EnqueueForecastAsync(string? metricId = null, CancellationToken cancellationToken = default);
    Task EnqueueAnomalyAsync(string? metricId = null, CancellationToken cancellationToken = default);
}

public interface IWhatsAppOutboundSender
{
    Task SendTextAsync(string toPhoneE164, string text, CancellationToken cancellationToken = default);
}
