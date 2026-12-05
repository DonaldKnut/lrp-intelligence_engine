namespace Lrp.Application.Analytics;

public sealed class ApprovedMetric
{
    public required string Id { get; init; }
    public required string Label { get; init; }
    public required string Description { get; init; }
    public required IReadOnlyList<string> AllowedDimensions { get; init; }
    public required string QueryKey { get; init; }
}

public static class MetricCatalog
{
    public static readonly IReadOnlyList<ApprovedMetric> ApprovedMetrics =
    [
        new()
        {
            Id = "total_revenue",
            Label = "Total revenue",
            Description = "Sum of collected revenue for the selected filters",
            AllowedDimensions = ["period_month", "lga", "ward", "street", "agency"],
            QueryKey = "total_revenue"
        },
        new()
        {
            Id = "revenue_by_lga",
            Label = "Revenue by LGA",
            Description = "Revenue aggregated by local government area",
            AllowedDimensions = ["period_month", "lga"],
            QueryKey = "revenue_by_lga"
        },
        new()
        {
            Id = "revenue_by_ward",
            Label = "Revenue by ward",
            Description = "Revenue aggregated by ward",
            AllowedDimensions = ["period_month", "lga", "ward"],
            QueryKey = "revenue_by_ward"
        },
        new()
        {
            Id = "revenue_by_street",
            Label = "Revenue by street",
            Description = "Revenue aggregated by street",
            AllowedDimensions = ["period_month", "lga", "ward", "street"],
            QueryKey = "revenue_by_street"
        },
        new()
        {
            Id = "collection_count",
            Label = "Collection count",
            Description = "Number of collection transactions",
            AllowedDimensions = ["period_month", "lga", "ward", "agency"],
            QueryKey = "collection_count"
        },
        new()
        {
            Id = "avg_payment",
            Label = "Average payment",
            Description = "Average payment amount",
            AllowedDimensions = ["period_month", "lga", "ward", "agency"],
            QueryKey = "avg_payment"
        }
    ];

    public static ApprovedMetric GetMetricOrThrow(string id) =>
        ApprovedMetrics.FirstOrDefault(m => m.Id == id)
        ?? throw new InvalidOperationException($"Metric not in allowlist: {id}");

    public static string CatalogSummary() =>
        string.Join('\n', ApprovedMetrics.Select(m => $"{m.Id}: {m.Description}"));
}
