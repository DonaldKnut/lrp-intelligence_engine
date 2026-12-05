using System.Threading.RateLimiting;
using Lrp.Api.Middleware;
using Lrp.Application;
using Lrp.Application.Common;
using Lrp.Application.Options;
using Lrp.Infrastructure;
using Lrp.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Render (and most PaaS) inject PORT — bind 0.0.0.0 so the proxy can reach the app.
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port))
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

builder.Host.UseSerilog((ctx, cfg) =>
    cfg.ReadFrom.Configuration(ctx.Configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console());

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<Lrp.Api.Controllers.AppDbContextHealth>();
builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var logger = context.HttpContext.RequestServices
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger("ModelValidation");

            var errors = context.ModelState
                .Where(kv => kv.Value is { Errors.Count: > 0 })
                .SelectMany(kv => kv.Value!.Errors.Select(e => new
                {
                    field = kv.Key,
                    error = string.IsNullOrWhiteSpace(e.ErrorMessage) ? e.Exception?.Message ?? "Invalid" : e.ErrorMessage
                }))
                .ToList();

            var path = context.HttpContext.Request.Path.Value ?? "";
            var method = context.HttpContext.Request.Method;
            logger.LogWarning(
                "AUTH/API validation failed {Method} {Path}: {Errors}",
                method,
                path,
                string.Join("; ", errors.Select(e => $"{e.field}: {e.error}")));

            var message = errors.Count == 0
                ? "Validation failed"
                : string.Join("; ", errors.Select(e => $"{e.field}: {e.error}"));

            return new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(new
            {
                statusCode = 400,
                message,
                error = "Bad Request",
                details = errors,
                timestamp = DateTime.UtcNow.ToString("O")
            });
        };
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "LRP Revenue Intelligence API",
        Version = "1.0.0",
        Description = "ASP.NET Core equivalent: dashboards, geographic analytics, NL queries, forecasts/anomalies, WhatsApp."
    });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme.",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var throttle = builder.Configuration.GetSection(ThrottleOptions.SectionName).Get<ThrottleOptions>() ?? new ThrottleOptions();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("auth", opt =>
    {
        opt.Window = TimeSpan.FromMilliseconds(throttle.TtlMs);
        opt.PermitLimit = throttle.AuthLimit;
        opt.QueueLimit = 0;
    });
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                Window = TimeSpan.FromMilliseconds(throttle.TtlMs),
                PermitLimit = throttle.Limit
            }));
});

var dbOpts = builder.Configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new DatabaseOptions();
var health = builder.Services.AddHealthChecks();
if (dbOpts.IsPostgres)
    health.AddNpgSql(dbOpts.BuildConnectionString());
else
    health.AddSqlServer(dbOpts.BuildConnectionString());

var appOptions = builder.Configuration.GetSection(AppOptions.SectionName).Get<AppOptions>() ?? new AppOptions();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(appOptions.CorsOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

var app = builder.Build();

app.UseMiddleware<ExceptionMiddleware>();
app.UseSerilogRequestLogging();
app.UseSwagger();
app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "LRP API v1"));
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapGet("/", () => Results.Redirect("/swagger"));
app.MapGet("/docs", () => Results.Redirect("/swagger"));

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
    var env = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
    try
    {
        await DevSeed.EnsureSeedAsync(db, hasher, env, logger, dbOpts);
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Database migrate/seed skipped (is the database reachable?). API will still start.");
    }
}

app.Run();

public partial class Program;
