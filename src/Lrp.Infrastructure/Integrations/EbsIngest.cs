using Lrp.Application.Common;
using Lrp.Application.Options;
using Lrp.Application.Ports;
using Lrp.Domain.Entities;
using Lrp.Domain.Enums;
using Lrp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Lrp.Infrastructure.Integrations;

/// <summary>
/// Simulated EBS adapter for local/dev: emits deterministic revenue rows for authorized geo units.
/// Replace with HTTP/SFTP adapter when LRP defines production EBS.
/// </summary>
public sealed class SimulatedEbsClient(
    AppDbContext db,
    IOptions<EbsOptions> ebsOptions,
    ILogger<SimulatedEbsClient> logger) : IEbsClient
{
    public string AdapterName => "simulated-ebs";

    public Task<EbsHealthResult> HealthCheckAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new EbsHealthResult
        {
            Ok = true,
            Message = $"{AdapterName} ready (mode={ebsOptions.Value.Adapter})"
        });

    public async Task<IReadOnlyList<EbsRevenueRecord>> PullIncrementalAsync(
        DateTime sinceUtc,
        CancellationToken cancellationToken = default)
    {
        var agencies = await db.Agencies.AsNoTracking().Where(a => a.IsActive).ToListAsync(cancellationToken);
        var geos = await db.GeographicUnits.AsNoTracking().Where(g => g.IsActive).ToListAsync(cancellationToken);
        if (agencies.Count == 0 || geos.Count == 0)
            return [];

        var from = sinceUtc < DateTime.UtcNow.AddDays(-45) ? DateTime.UtcNow.AddDays(-30) : sinceUtc;
        var to = DateTime.UtcNow;
        var records = new List<EbsRevenueRecord>();
        var day = from.Date;
        var seq = 0;

        while (day <= to.Date)
        {
            foreach (var agency in agencies)
            {
                foreach (var geo in geos.Where(g => g.Level is GeographicLevels.Street or GeographicLevels.Ward or GeographicLevels.Lga).Take(3))
                {
                    // 2–4 payments per unit per day
                    var payments = 2 + (HashCode.Combine(day, agency.Id, geo.Id) % 3);
                    for (var i = 0; i < payments; i++)
                    {
                        seq++;
                        var amount = 5000m + (HashCode.Combine(day.Day, geo.Id, i) % 45000);
                        records.Add(new EbsRevenueRecord
                        {
                            AgencyId = agency.Id,
                            GeographicUnitId = geo.Id,
                            CollectedAt = day.AddHours(8 + i).ToUniversalTime(),
                            Amount = amount,
                            Currency = "NGN",
                            ExternalRef = $"EBS-{day:yyyyMMdd}-{agency.Code}-{geo.Code}-{i}"
                        });
                    }
                }
            }

            day = day.AddDays(1);
        }

        logger.LogInformation("Simulated EBS pulled {Count} records since {Since}", records.Count, sinceUtc);
        return records;
    }
}

public sealed class EbsIngestService(
    AppDbContext db,
    IEbsClient ebs,
    ILogger<EbsIngestService> logger) : IEbsIngestService
{
    public async Task<object> SyncAsync(CancellationToken cancellationToken = default)
    {
        var health = await ebs.HealthCheckAsync(cancellationToken);
        if (!health.Ok)
            throw new BadRequestAppException($"EBS unhealthy: {health.Message}");

        var checkpoint = await db.EbsSyncCheckpoints
            .FirstOrDefaultAsync(c => c.AdapterName == ebs.AdapterName, cancellationToken);
        var since = checkpoint?.CursorUtc ?? DateTime.UtcNow.AddDays(-30);

        var pulled = await ebs.PullIncrementalAsync(since, cancellationToken);
        var inserted = 0;

        foreach (var batch in pulled.Chunk(200))
        {
            var refs = batch.Select(b => b.ExternalRef).ToList();
            var existing = await db.RevenueCollections
                .Where(r => r.ExternalRef != null && refs.Contains(r.ExternalRef))
                .Select(r => r.ExternalRef!)
                .ToListAsync(cancellationToken);
            var existingSet = existing.ToHashSet(StringComparer.Ordinal);

            foreach (var row in batch)
            {
                if (existingSet.Contains(row.ExternalRef))
                    continue;

                db.RevenueCollections.Add(new RevenueCollection
                {
                    Id = Guid.NewGuid(),
                    AgencyId = row.AgencyId,
                    GeographicUnitId = row.GeographicUnitId,
                    CollectedAt = row.CollectedAt,
                    Amount = row.Amount,
                    Currency = row.Currency,
                    ExternalRef = row.ExternalRef,
                    SourceKind = DataSourceKinds.Ebs,
                    CreatedAt = DateTime.UtcNow
                });
                inserted++;
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        var asOf = DateTime.UtcNow;
        if (checkpoint is null)
        {
            db.EbsSyncCheckpoints.Add(new EbsSyncCheckpoint
            {
                Id = Guid.NewGuid(),
                AdapterName = ebs.AdapterName,
                CursorUtc = asOf,
                LastRecords = inserted,
                UpdatedAt = asOf
            });
        }
        else
        {
            checkpoint.CursorUtc = asOf;
            checkpoint.LastRecords = inserted;
            checkpoint.UpdatedAt = asOf;
        }

        var freshness = await db.DataFreshness
            .FirstOrDefaultAsync(d => d.DatasetKey == "revenue_collections", cancellationToken);
        if (freshness is null)
        {
            db.DataFreshness.Add(new DataFreshness
            {
                Id = Guid.NewGuid(),
                DatasetKey = "revenue_collections",
                SourceKind = DataSourceKinds.Ebs,
                SourceLabel = $"EBS adapter ({ebs.AdapterName})",
                AsOf = asOf,
                Notes = $"Ingested {inserted} new collections",
                CreatedAt = asOf,
                UpdatedAt = asOf
            });
        }
        else
        {
            freshness.SourceKind = DataSourceKinds.Ebs;
            freshness.SourceLabel = $"EBS adapter ({ebs.AdapterName})";
            freshness.AsOf = asOf;
            freshness.Notes = $"Ingested {inserted} new collections";
            freshness.UpdatedAt = asOf;
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("EBS sync complete: pulled={Pulled} inserted={Inserted}", pulled.Count, inserted);

        return new
        {
            adapter = ebs.AdapterName,
            pulled = pulled.Count,
            inserted,
            asOf,
            source = "ebs"
        };
    }
}
