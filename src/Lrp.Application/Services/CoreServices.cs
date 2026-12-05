using System.Text.Json;
using Lrp.Application.Common;
using Lrp.Application.Options;
using Lrp.Domain.Entities;
using Lrp.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Lrp.Application.Services;

public sealed class AuditService(IAppDbContext db) : IAuditService
{
    public async Task RecordAsync(
        string action,
        Guid? actorUserId = null,
        string? resourceType = null,
        string? resourceId = null,
        object? metadata = null,
        string? ipAddress = null,
        string? userAgent = null,
        CancellationToken cancellationToken = default)
    {
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            Action = action,
            ResourceType = resourceType,
            ResourceId = resourceId,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            MetadataJson = metadata is null ? null : JsonSerializer.Serialize(metadata),
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
    }
}

public interface IGeographyService
{
    int GetMinAggregationCount();
    Task<object> GetAuthorizedUnitIdsAsync(RequestUser user, CancellationToken cancellationToken = default);
    Task AssertAuthorizedAsync(RequestUser user, IEnumerable<Guid> geographicUnitIds, CancellationToken cancellationToken = default);
    Task<List<Guid>?> FilterAuthorizedIdsAsync(RequestUser user, IReadOnlyList<Guid>? requestedIds, CancellationToken cancellationToken = default);
    Task<List<GeographicUnit>> ListUnitsForUserAsync(RequestUser user, CancellationToken cancellationToken = default);
}

public sealed class GeographyService(
    IAppDbContext db,
    IOptions<GeographyOptions> geographyOptions) : IGeographyService
{
    public int GetMinAggregationCount() => geographyOptions.Value.MinAggregationCount;

    public async Task<object> GetAuthorizedUnitIdsAsync(RequestUser user, CancellationToken cancellationToken = default)
    {
        if (user.Role == UserRoles.PlatformAdmin)
            return "all";

        var perms = await db.UserGeoPermissions.Where(p => p.UserId == user.UserId).ToListAsync(cancellationToken);
        if (perms.Count == 0)
            return new List<Guid>();

        var authorized = new HashSet<Guid>();
        foreach (var perm in perms)
        {
            authorized.Add(perm.GeographicUnitId);
            if (perm.IncludeDescendants)
            {
                foreach (var id in await CollectDescendantsAsync(perm.GeographicUnitId, cancellationToken))
                    authorized.Add(id);
            }
        }

        return authorized.ToList();
    }

    public async Task AssertAuthorizedAsync(RequestUser user, IEnumerable<Guid> geographicUnitIds, CancellationToken cancellationToken = default)
    {
        var ids = geographicUnitIds.ToList();
        if (ids.Count == 0) return;

        var allowed = await GetAuthorizedUnitIdsAsync(user, cancellationToken);
        if (allowed is string s && s == "all") return;

        var allowedList = (List<Guid>)allowed;
        if (ids.Any(id => !allowedList.Contains(id)))
            throw new ForbiddenAppException("Access denied for one or more geographic units");
    }

    public async Task<List<Guid>?> FilterAuthorizedIdsAsync(
        RequestUser user,
        IReadOnlyList<Guid>? requestedIds,
        CancellationToken cancellationToken = default)
    {
        var allowed = await GetAuthorizedUnitIdsAsync(user, cancellationToken);
        if (allowed is string s && s == "all")
            return requestedIds?.ToList();

        var allowedList = (List<Guid>)allowed;
        if (requestedIds is null || requestedIds.Count == 0)
            return allowedList;

        var filtered = requestedIds.Where(allowedList.Contains).ToList();
        if (filtered.Count == 0)
            throw new ForbiddenAppException("No authorized geography for this query");
        return filtered;
    }

    public async Task<List<GeographicUnit>> ListUnitsForUserAsync(RequestUser user, CancellationToken cancellationToken = default)
    {
        var allowed = await GetAuthorizedUnitIdsAsync(user, cancellationToken);
        if (allowed is string s && s == "all")
            return await db.GeographicUnits.Where(u => u.IsActive).OrderBy(u => u.Name).ToListAsync(cancellationToken);

        var allowedList = (List<Guid>)allowed;
        if (allowedList.Count == 0) return [];

        return await db.GeographicUnits
            .Where(u => u.IsActive && allowedList.Contains(u.Id))
            .OrderBy(u => u.Name)
            .ToListAsync(cancellationToken);
    }

    private async Task<List<Guid>> CollectDescendantsAsync(Guid parentId, CancellationToken cancellationToken)
    {
        var children = await db.GeographicUnits.Where(u => u.ParentId == parentId).ToListAsync(cancellationToken);
        var ids = new List<Guid>();
        foreach (var child in children)
        {
            ids.Add(child.Id);
            ids.AddRange(await CollectDescendantsAsync(child.Id, cancellationToken));
        }
        return ids;
    }
}

public interface IUsersService
{
    Task<object> GetMeAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<User?> FindByWhatsAppPhoneAsync(string phoneE164, CancellationToken cancellationToken = default);
    Task<User> LinkWhatsAppAsync(Guid userId, string phoneE164, CancellationToken cancellationToken = default);
}

public sealed class UsersService(IAppDbContext db) : IUsersService
{
    private const string PayeDisclaimer =
        "This identifier is system-issued for LRP Revenue Intelligence and is not an official tax identifier.";

    public async Task<object> GetMeAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await db.Users
            .Include(u => u.Agency)
            .Include(u => u.PayeProfile)
            .Include(u => u.GeoPermissions).ThenInclude(p => p.GeographicUnit)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundAppException("User not found");

        if (user.Status != UserStatuses.Active)
            throw new ForbiddenAppException("Account is not active");

        return new
        {
            id = user.Id,
            phoneE164 = user.PhoneE164,
            firstName = user.FirstName,
            lastName = user.LastName,
            email = user.Email,
            role = user.Role,
            status = user.Status,
            agency = user.Agency is null ? null : new { id = user.Agency.Id, code = user.Agency.Code, name = user.Agency.Name },
            payeProfile = user.PayeProfile is null ? null : new
            {
                profileId = user.PayeProfile.ProfileId,
                issuedAt = user.PayeProfile.IssuedAt,
                disclaimer = PayeDisclaimer
            },
            geographicPermissions = user.GeoPermissions.Select(p => new
            {
                geographicUnitId = p.GeographicUnitId,
                includeDescendants = p.IncludeDescendants,
                unit = p.GeographicUnit is null ? null : new
                {
                    id = p.GeographicUnit.Id,
                    code = p.GeographicUnit.Code,
                    name = p.GeographicUnit.Name,
                    level = p.GeographicUnit.Level
                }
            }),
            whatsappLinked = !string.IsNullOrEmpty(user.WhatsappPhoneE164),
            whatsappPhoneE164 = user.WhatsappPhoneE164
        };
    }

    public Task<User?> FindByWhatsAppPhoneAsync(string phoneE164, CancellationToken cancellationToken = default) =>
        db.Users.FirstOrDefaultAsync(u => u.WhatsappPhoneE164 == phoneE164, cancellationToken);

    public async Task<User> LinkWhatsAppAsync(Guid userId, string phoneE164, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundAppException("User not found");
        user.WhatsappPhoneE164 = phoneE164;
        user.WhatsappLinkedAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return user;
    }
}

public interface IDashboardService
{
    Task<object> SummaryAsync(RequestUser user, CancellationToken cancellationToken = default);
    Task<object> GeographyBreakdownAsync(RequestUser user, CancellationToken cancellationToken = default);
}

public sealed class DashboardService(
    IGeographyService geography,
    IAuditService audit,
    IAppDbContext db) : IDashboardService
{
    public async Task<object> SummaryAsync(RequestUser user, CancellationToken cancellationToken = default)
    {
        var freshness = await db.DataFreshness.FirstOrDefaultAsync(d => d.DatasetKey == "revenue_collections", cancellationToken);
        var authorized = await geography.GetAuthorizedUnitIdsAsync(user, cancellationToken);
        var start = DateTime.UtcNow.Date.AddDays(-30);

        var baseQuery = db.RevenueCollections.AsNoTracking()
            .Where(r => r.AgencyId == user.AgencyId && r.CollectedAt >= start);

        if (authorized is List<Guid> geoIds)
        {
            if (geoIds.Count == 0)
            {
                baseQuery = baseQuery.Where(_ => false);
            }
            else
            {
                baseQuery = baseQuery.Where(r =>
                    r.GeographicUnitId != null && geoIds.Contains(r.GeographicUnitId.Value));
            }
        }

        var agg = await baseQuery.GroupBy(_ => 1).Select(g => new
        {
            total = g.Sum(x => x.Amount),
            count = g.Count(),
            avg = g.Average(x => (decimal?)x.Amount)
        }).FirstOrDefaultAsync(cancellationToken);

        await audit.RecordAsync(AuditActions.DashboardView, user.UserId, "dashboard", "summary", cancellationToken: cancellationToken);

        var total = agg?.total ?? 0m;
        var count = agg?.count ?? 0;
        var avg = count == 0 ? 0m : Math.Round(agg?.avg ?? 0m, 2);

        return new
        {
            agencyId = user.AgencyId,
            kpis = new object[]
            {
                new { id = "total_revenue_30d", label = "Total revenue (30d)", value = total, currency = "NGN", isForecast = false },
                new { id = "collections_30d", label = "Collections (30d)", value = count, isForecast = false },
                new { id = "avg_payment_30d", label = "Average payment (30d)", value = avg, currency = "NGN", isForecast = false }
            },
            geographyScope = authorized is string
                ? (object)new { mode = "all" }
                : new { mode = "restricted", unitCount = ((List<Guid>)authorized).Count },
            dataSource = new
            {
                kind = freshness?.SourceKind ?? DataSourceKinds.Ebs,
                label = freshness?.SourceLabel ?? "EBS → revenue_collections",
                freshnessAsOf = (freshness?.AsOf ?? DateTime.UtcNow).ToString("O")
            },
            caveats = new[]
            {
                "Figures reflect authorized geography only.",
                "Forecasts are never included in observed KPI cards.",
                "Source is LRP revenue collections (EBS/SQL), not banking core data."
            }
        };
    }

    public async Task<object> GeographyBreakdownAsync(RequestUser user, CancellationToken cancellationToken = default)
    {
        var units = await geography.ListUnitsForUserAsync(user, cancellationToken);
        var freshness = await db.DataFreshness.FirstOrDefaultAsync(d => d.DatasetKey == "revenue_collections", cancellationToken);
        var minCount = geography.GetMinAggregationCount();
        var start = DateTime.UtcNow.Date.AddDays(-30);
        var unitIds = units.Select(u => u.Id).ToList();

        Dictionary<Guid, (decimal Total, int CollectionCount)> aggregates;
        if (unitIds.Count == 0)
        {
            aggregates = new Dictionary<Guid, (decimal Total, int CollectionCount)>();
        }
        else
        {
            var geoLookup = await db.GeographicUnits.AsNoTracking()
                .ToDictionaryAsync(g => g.Id, g => g, cancellationToken);
            var rollupIndex = unitIds.ToDictionary(
                id => id,
                id => GeoRollup.CollectDescendantIds(id, geoLookup));

            var collections = await db.RevenueCollections.AsNoTracking()
                .Where(r => r.AgencyId == user.AgencyId
                            && r.CollectedAt >= start
                            && r.GeographicUnitId != null)
                .Select(r => new { r.GeographicUnitId, r.Amount })
                .ToListAsync(cancellationToken);

            aggregates = unitIds.ToDictionary(id => id, _ => (0m, 0));
            foreach (var row in collections)
            {
                if (row.GeographicUnitId is not Guid geoId)
                    continue;
                foreach (var unitId in unitIds)
                {
                    if (!rollupIndex[unitId].Contains(geoId))
                        continue;
                    var stats = aggregates[unitId];
                    aggregates[unitId] = (stats.Total + row.Amount, stats.CollectionCount + 1);
                }
            }
        }

        await audit.RecordAsync(AuditActions.DashboardView, user.UserId, "dashboard", "geography", cancellationToken: cancellationToken);

        return new
        {
            aggregationThreshold = minCount,
            units = units.Select(u =>
            {
                aggregates.TryGetValue(u.Id, out var stats);
                var suppressed = stats.CollectionCount > 0 && stats.CollectionCount < minCount;
                return new
                {
                    id = u.Id,
                    code = u.Code,
                    name = u.Name,
                    level = u.Level,
                    parentId = u.ParentId,
                    totalRevenue = suppressed ? (decimal?)null : stats.Total,
                    collectionCount = suppressed ? (int?)null : stats.CollectionCount,
                    suppressedForDisclosure = suppressed
                };
            }),
            dataSource = new
            {
                kind = freshness?.SourceKind ?? DataSourceKinds.Ebs,
                label = freshness?.SourceLabel ?? "EBS → revenue_collections",
                freshnessAsOf = (freshness?.AsOf ?? DateTime.UtcNow).ToString("O")
            },
            caveats = new[]
            {
                "Unauthorized geography is excluded at the service layer.",
                $"Areas below {minCount} collections may be suppressed.",
                "Aggregates computed from revenue_collections (EBS ingest)."
            }
        };
    }
}
