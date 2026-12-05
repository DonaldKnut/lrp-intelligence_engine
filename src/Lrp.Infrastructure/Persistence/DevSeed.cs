using Lrp.Application.Common;
using Lrp.Application.Options;
using Lrp.Domain.Entities;
using Lrp.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Lrp.Infrastructure.Persistence;

public static class DevSeed
{
    public static async Task EnsureSeedAsync(
        AppDbContext db,
        IPasswordHasher passwordHasher,
        IHostEnvironment env,
        ILogger logger,
        DatabaseOptions? databaseOptions = null,
        CancellationToken cancellationToken = default)
    {
        if (env.IsProduction())
        {
            logger.LogWarning("Refusing to seed production database");
            return;
        }

        databaseOptions ??= new DatabaseOptions();

        if (databaseOptions.IsPostgres)
        {
            // SQL Server migrations are T-SQL; Neon/Postgres uses EnsureCreated for demo schema.
            await db.Database.EnsureCreatedAsync(cancellationToken);
            logger.LogInformation("Postgres/Neon schema ensured via EnsureCreated (demo mode)");
        }
        else if ((await db.Database.GetPendingMigrationsAsync(cancellationToken)).Any() ||
                 (await db.Database.GetAppliedMigrationsAsync(cancellationToken)).Any())
        {
            await db.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        var agency = await db.Agencies.FirstOrDefaultAsync(a => a.Code == "DEMO-AGENCY", cancellationToken);
        if (agency is null)
        {
            agency = new Agency
            {
                Id = Guid.Parse("00000000-0000-4000-8000-000000000001"),
                Code = "DEMO-AGENCY",
                Name = "Demo Revenue Agency",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            db.Agencies.Add(agency);
            await db.SaveChangesAsync(cancellationToken);
        }

        var lga = await db.GeographicUnits.FirstOrDefaultAsync(g => g.Code == "LGA-DEMO-01", cancellationToken);
        if (lga is null)
        {
            lga = new GeographicUnit
            {
                Id = Guid.NewGuid(),
                Code = "LGA-DEMO-01",
                Name = "Demo LGA",
                Level = GeographicLevels.Lga,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            db.GeographicUnits.Add(lga);
            await db.SaveChangesAsync(cancellationToken);

            var ward = new GeographicUnit
            {
                Id = Guid.NewGuid(),
                Code = "WARD-DEMO-01",
                Name = "Demo Ward",
                Level = GeographicLevels.Ward,
                ParentId = lga.Id,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            db.GeographicUnits.Add(ward);
            await db.SaveChangesAsync(cancellationToken);

            db.GeographicUnits.Add(new GeographicUnit
            {
                Id = Guid.NewGuid(),
                Code = "STREET-DEMO-01",
                Name = "Demo Street",
                Level = GeographicLevels.Street,
                ParentId = ward.Id,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        const string phone = "+2348000000001";
        var user = await db.Users.FirstOrDefaultAsync(u => u.PhoneE164 == phone, cancellationToken);
        if (user is null)
        {
            user = new User
            {
                Id = Guid.NewGuid(),
                PhoneE164 = phone,
                FirstName = "Demo",
                LastName = "Analyst",
                Email = "demo.analyst@example.com",
                PasswordHash = passwordHasher.Hash("ChangeMe123!"),
                Role = UserRoles.AgencyAdmin,
                Status = UserStatuses.Active,
                AgencyId = agency.Id,
                PhoneVerifiedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            db.Users.Add(user);
            await db.SaveChangesAsync(cancellationToken);

            db.UserGeoPermissions.Add(new UserGeoPermission
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                GeographicUnitId = lga.Id,
                IncludeDescendants = true,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.DataFreshness.AnyAsync(d => d.DatasetKey == "revenue_collections", cancellationToken))
        {
            db.DataFreshness.Add(new DataFreshness
            {
                Id = Guid.NewGuid(),
                DatasetKey = "revenue_collections",
                SourceKind = DataSourceKinds.Reporting,
                SourceLabel = "LRP revenue_collections (SQL Server)",
                AsOf = DateTime.UtcNow,
                Notes = "Synthetic seed freshness",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        await EnsureRevenueCollectionsAsync(db, agency.Id, cancellationToken);

        logger.LogInformation("Dev seed ready. Demo user {Phone} / ChangeMe123! agency DEMO-AGENCY", phone);
    }

    private static async Task EnsureRevenueCollectionsAsync(
        AppDbContext db,
        Guid agencyId,
        CancellationToken cancellationToken)
    {
        if (await db.RevenueCollections.AnyAsync(r => r.AgencyId == agencyId, cancellationToken))
            return;

        var geos = await db.GeographicUnits
            .Where(g => g.Code.StartsWith("LGA-DEMO") || g.Code.StartsWith("WARD-DEMO") || g.Code.StartsWith("STREET-DEMO"))
            .ToListAsync(cancellationToken);
        if (geos.Count == 0)
            return;

        var rng = new Random(42);
        var now = DateTime.UtcNow;
        var rows = new List<RevenueCollection>();
        for (var day = 0; day < 30; day++)
        {
            var collectedDay = now.Date.AddDays(-day);
            foreach (var geo in geos)
            {
                var payments = geo.Level == GeographicLevels.Street ? 6 : geo.Level == GeographicLevels.Ward ? 4 : 3;
                for (var i = 0; i < payments; i++)
                {
                    var amount = 2500m + rng.Next(0, 20) * 500m + (geo.Level == GeographicLevels.Lga ? 1000m : 0);
                    rows.Add(new RevenueCollection
                    {
                        Id = Guid.NewGuid(),
                        AgencyId = agencyId,
                        GeographicUnitId = geo.Id,
                        Amount = amount,
                        Currency = "NGN",
                        CollectedAt = collectedDay.AddHours(9 + i).ToUniversalTime(),
                        ExternalRef = $"SEED-{collectedDay:yyyyMMdd}-{geo.Code}-{i}",
                        SourceKind = DataSourceKinds.Reporting,
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }
        }

        db.RevenueCollections.AddRange(rows);
        await db.SaveChangesAsync(cancellationToken);

        var freshness = await db.DataFreshness.FirstOrDefaultAsync(d => d.DatasetKey == "revenue_collections", cancellationToken);
        if (freshness is not null)
        {
            freshness.AsOf = now;
            freshness.UpdatedAt = now;
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
