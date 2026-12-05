using Lrp.Application.Analytics;
using Lrp.Application.Common;
using Lrp.Application.Ports;
using Lrp.Domain.Entities;
using Lrp.Domain.Enums;
using Lrp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Lrp.Infrastructure.Reporting;

/// <summary>
/// Parameterized EF queries against revenue_collections (same SQL Server database as the app).
/// </summary>
public sealed class SqlReportingQueryExecutor(AppDbContext db) : IReportingQueryExecutor
{
    public void ValidatePlan(QueryPlan plan)
    {
        var metric = MetricCatalog.GetMetricOrThrow(plan.MetricId);
        foreach (var dim in plan.Dimensions)
        {
            if (!metric.AllowedDimensions.Contains(dim))
                throw new BadRequestAppException($"Dimension {dim} is not allowed for metric {plan.MetricId}");
        }

        if (!DateTime.TryParse(plan.StartDate, out _) || !DateTime.TryParse(plan.EndDate, out _))
            throw new BadRequestAppException("Invalid date range in query plan");
        if (string.IsNullOrWhiteSpace(plan.MetricId))
            throw new BadRequestAppException("Metric is required");
    }

    public async Task<QueryExecutionResult> ExecuteAsync(QueryPlan plan, CancellationToken cancellationToken = default)
    {
        ValidatePlan(plan);
        _ = MetricCatalog.GetMetricOrThrow(plan.MetricId);

        var start = DateTime.Parse(plan.StartDate).ToUniversalTime().Date;
        var endExclusive = DateTime.Parse(plan.EndDate).ToUniversalTime().Date.AddDays(1);

        var query = db.RevenueCollections.AsNoTracking()
            .Where(r => r.AgencyId == plan.AgencyId
                        && r.CollectedAt >= start
                        && r.CollectedAt < endExclusive
                        && r.GeographicUnitId != null);

        if (plan.GeographicUnitIds.Count > 0)
            query = query.Where(r => plan.GeographicUnitIds.Contains(r.GeographicUnitId!.Value));

        var rows = plan.MetricId switch
        {
            "revenue_by_lga" => await AggregateByGeoLevelAsync(query, plan, GeographicLevels.Lga, cancellationToken),
            "revenue_by_ward" => await AggregateByGeoLevelAsync(query, plan, GeographicLevels.Ward, cancellationToken),
            "revenue_by_street" => await AggregateByGeoLevelAsync(query, plan, GeographicLevels.Street, cancellationToken),
            "collection_count" => await CollectionCountAsync(query, plan, cancellationToken),
            "avg_payment" => await AvgPaymentAsync(query, plan, cancellationToken),
            _ => await TotalRevenueAsync(query, plan, cancellationToken)
        };

        return BuildResult(rows, plan, await SourceAsync(cancellationToken));
    }

    private static QueryExecutionResult BuildResult(
        List<Dictionary<string, object?>> rows,
        QueryPlan plan,
        QuerySourcePayload source)
    {
        var suppressed = rows.Count > 0 && rows.All(r =>
            r.TryGetValue("collectionCount", out var c) && c is int i && i < plan.MinAggregationCount);

        if (suppressed)
        {
            return new QueryExecutionResult
            {
                Result = new QueryResultPayload { Rows = [], RowCount = 0, SuppressedForDisclosure = true },
                Source = source
            };
        }

        var filtered = rows.Where(r =>
        {
            if (!r.TryGetValue("collectionCount", out var c) || c is not int i)
                return true;
            return i >= plan.MinAggregationCount;
        }).ToList();

        return new QueryExecutionResult
        {
            Result = new QueryResultPayload
            {
                Rows = filtered,
                RowCount = filtered.Count,
                SuppressedForDisclosure = false
            },
            Source = source
        };
    }

    private async Task<List<Dictionary<string, object?>>> TotalRevenueAsync(
        IQueryable<RevenueCollection> query,
        QueryPlan plan,
        CancellationToken ct)
    {
        var agg = await query.GroupBy(_ => 1).Select(g => new
        {
            totalRevenue = g.Sum(x => x.Amount),
            collectionCount = g.Count()
        }).FirstOrDefaultAsync(ct);

        return
        [
            new Dictionary<string, object?>
            {
                ["metricId"] = plan.MetricId,
                ["agencyId"] = plan.AgencyId,
                ["periodStart"] = plan.StartDate,
                ["periodEnd"] = plan.EndDate,
                ["totalRevenue"] = agg?.totalRevenue ?? 0m,
                ["collectionCount"] = agg?.collectionCount ?? 0,
                ["isForecast"] = false
            }
        ];
    }

    private async Task<List<Dictionary<string, object?>>> CollectionCountAsync(
        IQueryable<RevenueCollection> query,
        QueryPlan plan,
        CancellationToken ct)
    {
        var count = await query.CountAsync(ct);
        return
        [
            new Dictionary<string, object?>
            {
                ["metricId"] = plan.MetricId,
                ["agencyId"] = plan.AgencyId,
                ["periodStart"] = plan.StartDate,
                ["periodEnd"] = plan.EndDate,
                ["collectionCount"] = count,
                ["isForecast"] = false
            }
        ];
    }

    private async Task<List<Dictionary<string, object?>>> AvgPaymentAsync(
        IQueryable<RevenueCollection> query,
        QueryPlan plan,
        CancellationToken ct)
    {
        var agg = await query.GroupBy(_ => 1).Select(g => new
        {
            avgPayment = g.Average(x => x.Amount),
            collectionCount = g.Count()
        }).FirstOrDefaultAsync(ct);

        return
        [
            new Dictionary<string, object?>
            {
                ["metricId"] = plan.MetricId,
                ["agencyId"] = plan.AgencyId,
                ["periodStart"] = plan.StartDate,
                ["periodEnd"] = plan.EndDate,
                ["avgPayment"] = agg is null ? 0m : Math.Round(agg.avgPayment, 2),
                ["collectionCount"] = agg?.collectionCount ?? 0,
                ["isForecast"] = false
            }
        ];
    }

    private async Task<List<Dictionary<string, object?>>> AggregateByGeoLevelAsync(
        IQueryable<RevenueCollection> query,
        QueryPlan plan,
        string targetLevel,
        CancellationToken ct)
    {
        var geoLookup = await db.GeographicUnits.AsNoTracking()
            .ToDictionaryAsync(g => g.Id, g => g, ct);

        var facts = await query
            .Select(r => new { r.GeographicUnitId, r.Amount })
            .ToListAsync(ct);

        var buckets = new Dictionary<Guid, (decimal Total, int Count)>();
        foreach (var fact in facts)
        {
            if (fact.GeographicUnitId is not Guid geoId)
                continue;
            if (!GeoRollup.TryResolveBucket(geoId, targetLevel, geoLookup, out var bucketId))
                continue;

            if (!buckets.TryGetValue(bucketId, out var stats))
                stats = (0m, 0);
            buckets[bucketId] = (stats.Total + fact.Amount, stats.Count + 1);
        }

        return buckets.Select(kv =>
        {
            geoLookup.TryGetValue(kv.Key, out var unit);
            return new Dictionary<string, object?>
            {
                ["metricId"] = plan.MetricId,
                ["agencyId"] = plan.AgencyId,
                ["periodStart"] = plan.StartDate,
                ["periodEnd"] = plan.EndDate,
                ["geographicUnitId"] = kv.Key,
                ["label"] = unit?.Name ?? kv.Key.ToString(),
                ["level"] = unit?.Level ?? targetLevel,
                ["totalRevenue"] = kv.Value.Total,
                ["collectionCount"] = kv.Value.Count,
                ["isForecast"] = false
            };
        }).ToList();
    }

    private async Task<QuerySourcePayload> SourceAsync(CancellationToken ct)
    {
        var freshness = await db.DataFreshness.AsNoTracking()
            .FirstOrDefaultAsync(d => d.DatasetKey == "revenue_collections", ct);
        return new QuerySourcePayload
        {
            Kind = freshness?.SourceKind ?? DataSourceKinds.Reporting,
            Label = freshness?.SourceLabel ?? "LRP revenue_collections (SQL Server)",
            AsOf = freshness?.AsOf ?? DateTime.UtcNow
        };
    }
}