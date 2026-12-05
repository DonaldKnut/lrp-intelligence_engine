namespace Lrp.Application.Options;

public sealed class AppOptions
{
    public const string SectionName = "App";
    public string Name { get; set; } = "LRP Revenue Intelligence";
    public string PublicUrl { get; set; } = "http://localhost:5080";
    public string ApiPrefix { get; set; } = "api/v1";
    public string[] CorsOrigins { get; set; } = ["http://localhost:5173"];
}

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>
    /// SqlServer (default / bank / Azure SQL) or Postgres | PostgreSQL | Neon (demo / Render).
    /// </summary>
    public string Provider { get; set; } = "SqlServer";

    /// <summary>
    /// Optional full connection string. For Neon, paste the pooled URI or Npgsql string here.
    /// Also reads env <c>DATABASE_URL</c> when Provider is Postgres/Neon.
    /// </summary>
    public string? ConnectionString { get; set; }

    public string Host { get; set; } = "localhost\\SQLEXPRESS";
    /// <summary>SQL Server default 1433; Postgres/Neon default 5432.</summary>
    public int Port { get; set; } = 1433;
    public string Username { get; set; } = "sa";
    public string Password { get; set; } = "Your_strong_Password123";
    public string Database { get; set; } = "lrp_revenue";
    public bool Encrypt { get; set; } = true;
    public bool TrustServerCertificate { get; set; } = true;
    public bool Logging { get; set; }
    /// <summary>SQL Server only: Windows auth.</summary>
    public bool IntegratedSecurity { get; set; }

    public bool IsPostgres =>
        Provider.Equals("Postgres", StringComparison.OrdinalIgnoreCase)
        || Provider.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase)
        || Provider.Equals("Neon", StringComparison.OrdinalIgnoreCase);

    public bool IsSqlServer => !IsPostgres;

    public string BuildConnectionString()
    {
        if (!string.IsNullOrWhiteSpace(ConnectionString))
            return NormalizeConnectionString(ConnectionString);

        var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
        if (IsPostgres && !string.IsNullOrWhiteSpace(databaseUrl))
            return NormalizeConnectionString(databaseUrl);

        if (IsPostgres)
        {
            var port = Port == 1433 ? 5432 : Port;
            return $"Host={Host};Port={port};Database={Database};Username={Username};Password={Password};SSL Mode=Require;Trust Server Certificate=true";
        }

        var isNamedOrLocalDb = Host.Contains('\\', StringComparison.Ordinal)
            || Host.Contains("(localdb)", StringComparison.OrdinalIgnoreCase);
        var server = isNamedOrLocalDb ? Host : $"{Host},{Port}";
        var auth = IntegratedSecurity
            ? "Integrated Security=True;"
            : $"User Id={Username};Password={Password};";
        return $"Server={server};Database={Database};{auth}Encrypt={(Encrypt ? "True" : "False")};TrustServerCertificate={(TrustServerCertificate ? "True" : "False")};MultipleActiveResultSets=true";
    }

    /// <summary>Accepts Neon <c>postgresql://...</c> URIs or Npgsql key=value strings.</summary>
    public static string NormalizeConnectionString(string value)
    {
        var trimmed = value.Trim().Trim('"');
        if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            && !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            return trimmed;

        // Convert URI → Npgsql key/value (handles userinfo + sslmode query).
        var uri = new Uri(trimmed.Replace("postgresql://", "http://", StringComparison.OrdinalIgnoreCase)
            .Replace("postgres://", "http://", StringComparison.OrdinalIgnoreCase));
        var userInfo = uri.UserInfo.Split(':', 2);
        var user = Uri.UnescapeDataString(userInfo[0]);
        var pass = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "";
        var dbName = uri.AbsolutePath.Trim('/');
        var ssl = "Require";
        var query = uri.Query.TrimStart('?');
        foreach (var part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=', 2);
            if (kv.Length == 2 && kv[0].Equals("sslmode", StringComparison.OrdinalIgnoreCase))
            {
                ssl = kv[1] switch
                {
                    "disable" => "Disable",
                    "prefer" => "Prefer",
                    "verify-full" => "VerifyFull",
                    _ => "Require"
                };
            }
        }

        var port = uri.Port > 0 ? uri.Port : 5432;
        return $"Host={uri.Host};Port={port};Database={dbName};Username={user};Password={pass};SSL Mode={ssl};Trust Server Certificate=true";
    }
}

public sealed class ReportingDatabaseOptions
{
    public const string SectionName = "ReportingDatabase";
    public bool Enabled { get; set; }
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1433;
    public string Username { get; set; } = "lrp_readonly";
    public string Password { get; set; } = "replace-me";
    public string Database { get; set; } = "lrp_reporting";
    public bool Encrypt { get; set; } = true;
    public bool TrustServerCertificate { get; set; } = true;

    public string BuildConnectionString()
    {
        var isNamedOrLocalDb = Host.Contains('\\', StringComparison.Ordinal)
            || Host.Contains("(localdb)", StringComparison.OrdinalIgnoreCase);
        var server = isNamedOrLocalDb ? Host : $"{Host},{Port}";
        return $"Server={server};Database={Database};User Id={Username};Password={Password};Encrypt={(Encrypt ? "True" : "False")};TrustServerCertificate={(TrustServerCertificate ? "True" : "False")};ApplicationIntent=ReadOnly";
    }
}

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public string AccessSecret { get; set; } = "replace-with-long-random-access-secret";
    public string RefreshSecret { get; set; } = "replace-with-long-random-refresh-secret";
    public int AccessTtlSeconds { get; set; } = 900;
    public int RefreshTtlSeconds { get; set; } = 604800;
}

public sealed class AuthOptions
{
    public const string SectionName = "Auth";
    /// <summary>
    /// When false (default), register activates the user immediately so login works without OTP.
    /// Set true to require POST /auth/verify-phone before login.
    /// </summary>
    public bool RequirePhoneVerification { get; set; }
}

public sealed class OtpOptions
{
    public const string SectionName = "Otp";
    public int Length { get; set; } = 6;
    public int TtlSeconds { get; set; } = 600;
    public int MaxAttempts { get; set; } = 5;
    public int ResendCooldownSeconds { get; set; } = 60;
    public int MaxSendsPerHour { get; set; } = 5;
}

public sealed class PayeOptions
{
    public const string SectionName = "Paye";
    public string IdPrefix { get; set; } = "LRP-PAYE";
    public string IssuerMode { get; set; } = "internal";
}

public sealed class ThrottleOptions
{
    public const string SectionName = "Throttle";
    public int TtlMs { get; set; } = 60000;
    public int Limit { get; set; } = 100;
    public int AuthLimit { get; set; } = 20;
}

public sealed class QueueOptions
{
    public const string SectionName = "Queue";
    public bool Enabled { get; set; }
    public string RedisHost { get; set; } = "localhost";
    public int RedisPort { get; set; } = 6379;
    public string? RedisPassword { get; set; }
}

public sealed class LlmOptions
{
    public const string SectionName = "Llm";
    /// <summary>stub | openrouter | gemini</summary>
    public string Provider { get; set; } = "openrouter";
    public string? ApiKey { get; set; }
    /// <summary>OpenRouter default: https://openrouter.ai/api/v1</summary>
    public string? BaseUrl { get; set; }
    /// <summary>e.g. google/gemini-2.0-flash-001 or google/gemini-2.5-pro-preview</summary>
    public string Model { get; set; } = "google/gemini-2.0-flash-001";
    public string FallbackModel { get; set; } = "openai/gpt-4o-mini";
    public bool AllowPii { get; set; }
    public int MaxOutputTokens { get; set; } = 2500;
    public double Temperature { get; set; } = 0.35;
    public int TimeoutSeconds { get; set; } = 90;
    public string? HttpReferer { get; set; } = "https://lrp.local";
    public string? AppTitle { get; set; } = "LRP Revenue Intelligence";
}

public sealed class SmsOptions
{
    public const string SectionName = "Sms";
    public string Provider { get; set; } = "stub";
    public string? FromNumber { get; set; }
}

public sealed class WhatsAppOptions
{
    public const string SectionName = "WhatsApp";
    /// <summary>stub | meta</summary>
    public string Provider { get; set; } = "stub";
    public string VerifyToken { get; set; } = "replace-me";
    public string AppSecret { get; set; } = "replace-me";
    public string AccessToken { get; set; } = "replace-me";
    public string PhoneNumberId { get; set; } = "replace-me";
    public string ApiVersion { get; set; } = "v21.0";
    public string GraphBaseUrl { get; set; } = "https://graph.facebook.com";
}

public sealed class GeographyOptions
{
    public const string SectionName = "Geography";
    public int MinAggregationCount { get; set; } = 5;
}

public sealed class SecretsOptions
{
    public const string SectionName = "Secrets";
    public string Provider { get; set; } = "env";
    public string? AwsRegion { get; set; }
    public string? AwsSecretId { get; set; }
}

public sealed class EbsOptions
{
    public const string SectionName = "Ebs";
    public string Adapter { get; set; } = "stub";
    public string? BaseUrl { get; set; }
    public string? ApiKey { get; set; }
}
