using System.Text;
using Hangfire;
using Hangfire.SqlServer;
using Lrp.Application.Common;
using Lrp.Application.Options;
using Lrp.Application.Ports;
using Lrp.Application.Chat;
using Lrp.Infrastructure.Integrations;
using Lrp.Infrastructure.Llm;
using Lrp.Infrastructure.Persistence;
using Lrp.Infrastructure.Providers;
using Lrp.Infrastructure.Reporting;
using Lrp.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Lrp.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AppOptions>(configuration.GetSection(AppOptions.SectionName));
        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));
        services.Configure<ReportingDatabaseOptions>(configuration.GetSection(ReportingDatabaseOptions.SectionName));
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.SectionName));
        services.Configure<OtpOptions>(configuration.GetSection(OtpOptions.SectionName));
        services.Configure<PayeOptions>(configuration.GetSection(PayeOptions.SectionName));
        services.Configure<ThrottleOptions>(configuration.GetSection(ThrottleOptions.SectionName));
        services.Configure<QueueOptions>(configuration.GetSection(QueueOptions.SectionName));
        services.Configure<LlmOptions>(configuration.GetSection(LlmOptions.SectionName));
        services.Configure<SmsOptions>(configuration.GetSection(SmsOptions.SectionName));
        services.Configure<WhatsAppOptions>(configuration.GetSection(WhatsAppOptions.SectionName));
        services.Configure<GeographyOptions>(configuration.GetSection(GeographyOptions.SectionName));
        services.Configure<SecretsOptions>(configuration.GetSection(SecretsOptions.SectionName));
        services.Configure<EbsOptions>(configuration.GetSection(EbsOptions.SectionName));

        var db = configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new DatabaseOptions();
        var connectionString = db.BuildConnectionString();
        services.AddDbContext<AppDbContext>(options =>
        {
            if (db.IsPostgres)
                options.UseNpgsql(connectionString);
            else
                options.UseSqlServer(connectionString);
            if (db.Logging) options.EnableSensitiveDataLogging();
        });
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddSingleton<ICryptoService, CryptoService>();
        services.AddSingleton<IPhoneNormalizer, PhoneNormalizer>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();

        services.AddScoped<IPayeIssuer, InternalPayeIssuer>();
        services.AddScoped<ISmsSender, StubSmsSender>();
        services.AddScoped<ILlmIntentMapper, StubLlmIntentMapper>();
        services.AddScoped<IReportingQueryExecutor, SqlReportingQueryExecutor>();
        services.AddScoped<ISecretsProvider, EnvSecretsProvider>();
        services.AddScoped<IEbsClient, StubEbsClient>();
        services.AddScoped<IAnalyticsJobScheduler, HangfireAnalyticsJobScheduler>();

        var llmOpts = configuration.GetSection(LlmOptions.SectionName).Get<LlmOptions>() ?? new LlmOptions();
        services.AddHttpClient<OpenRouterChatClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(llmOpts.TimeoutSeconds, 15, 180));
        });
        services.AddHttpClient<GeminiChatClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(llmOpts.TimeoutSeconds, 15, 180));
        });
        services.AddScoped<IChatLlmClient, ConfigurableChatLlmClient>();

        services.AddHttpClient<MetaWhatsAppOutboundSender>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
        });
        services.AddScoped<LoggingWhatsAppOutboundSender>();
        services.AddScoped<IWhatsAppOutboundSender, ConfigurableWhatsAppOutboundSender>();

        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = false,
                    ValidateAudience = false,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.AccessSecret)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "sub",
                    RoleClaimType = "role"
                };
            });
        services.AddAuthorization();

        var queue = configuration.GetSection(QueueOptions.SectionName).Get<QueueOptions>() ?? new QueueOptions();
        if (queue.Enabled && db.IsSqlServer)
        {
            services.AddHangfire(config => config
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UseSqlServerStorage(connectionString, new SqlServerStorageOptions
                {
                    PrepareSchemaIfNecessary = true
                }));
            services.AddHangfireServer();
        }
        // Neon/Postgres demos: leave Queue:Enabled=false (Hangfire storage is SQL Server-only).

        return services;
    }
}
