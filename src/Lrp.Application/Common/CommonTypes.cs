using Lrp.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lrp.Application.Common;

public sealed class RequestUser
{
    public required Guid UserId { get; init; }
    public required Guid AgencyId { get; init; }
    public required string Role { get; init; }
    public required string Status { get; init; }
    public required string PhoneE164 { get; init; }
}

public sealed class RequestMeta
{
    public string? IpAddress { get; init; }
    public string? UserAgent { get; init; }
}

public class AppException : Exception
{
    public int StatusCode { get; }
    public string Error { get; }

    public AppException(string message, int statusCode = 400, string? error = null)
        : base(message)
    {
        StatusCode = statusCode;
        Error = error ?? (statusCode switch
        {
            401 => "Unauthorized",
            403 => "Forbidden",
            404 => "Not Found",
            409 => "Conflict",
            429 => "Too Many Requests",
            _ => "Bad Request"
        });
    }
}

public sealed class ConflictAppException(string message) : AppException(message, 409);
public sealed class UnauthorizedAppException(string message) : AppException(message, 401);
public sealed class ForbiddenAppException(string message) : AppException(message, 403);
public sealed class NotFoundAppException(string message) : AppException(message, 404);
public sealed class BadRequestAppException(string message) : AppException(message, 400);

public interface IAppDbContext
{
    DbSet<Agency> Agencies { get; }
    DbSet<User> Users { get; }
    DbSet<PayeProfile> PayeProfiles { get; }
    DbSet<PhoneVerification> PhoneVerifications { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<GeographicUnit> GeographicUnits { get; }
    DbSet<UserGeoPermission> UserGeoPermissions { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<WhatsAppWebhookEvent> WhatsAppWebhookEvents { get; }
    DbSet<AnalyticsRun> AnalyticsRuns { get; }
    DbSet<DataFreshness> DataFreshness { get; }
    DbSet<RevenueCollection> RevenueCollections { get; }
    DbSet<EbsSyncCheckpoint> EbsSyncCheckpoints { get; }
    DbSet<ChatConversation> ChatConversations { get; }
    DbSet<ChatMessage> ChatMessages { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

public interface ICryptoService
{
    string Sha256(string input);
    string GenerateNumericOtp(int length);
    string GenerateOpaqueToken();
    string GeneratePayeProfileId(string prefix, int year);
}

public interface IPhoneNormalizer
{
    string NormalizeToE164(string phone, string defaultRegion = "NG");
}

public interface IJwtTokenService
{
    string CreateAccessToken(RequestUser user, int expiresInSeconds);
}

public interface IAuditService
{
    Task RecordAsync(
        string action,
        Guid? actorUserId = null,
        string? resourceType = null,
        string? resourceId = null,
        object? metadata = null,
        string? ipAddress = null,
        string? userAgent = null,
        CancellationToken cancellationToken = default);
}
