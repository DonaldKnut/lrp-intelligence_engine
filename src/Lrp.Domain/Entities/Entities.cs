using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Lrp.Domain.Entities;

[Table("agencies")]
public class Agency
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("code")]
    [MaxLength(200)]
    public string Code { get; set; } = string.Empty;

    [Column("name")]
    [MaxLength(300)]
    public string Name { get; set; } = string.Empty;

    [Column("isActive")]
    public bool IsActive { get; set; } = true;

    [Column("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updatedAt")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<User> Users { get; set; } = new List<User>();
}

[Table("users")]
public class User
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("phoneE164")]
    [MaxLength(20)]
    public string PhoneE164 { get; set; } = string.Empty;

    [Column("firstName")]
    [MaxLength(120)]
    public string FirstName { get; set; } = string.Empty;

    [Column("lastName")]
    [MaxLength(120)]
    public string LastName { get; set; } = string.Empty;

    [Column("email")]
    [MaxLength(255)]
    public string? Email { get; set; }

    [Column("passwordHash")]
    [MaxLength(255)]
    public string PasswordHash { get; set; } = string.Empty;

    [Column("role")]
    [MaxLength(40)]
    public string Role { get; set; } = string.Empty;

    [Column("status")]
    [MaxLength(40)]
    public string Status { get; set; } = string.Empty;

    [Column("agencyId")]
    public Guid AgencyId { get; set; }

    public Agency? Agency { get; set; }
    public PayeProfile? PayeProfile { get; set; }
    public ICollection<UserGeoPermission> GeoPermissions { get; set; } = new List<UserGeoPermission>();

    [Column("whatsappPhoneE164")]
    [MaxLength(20)]
    public string? WhatsappPhoneE164 { get; set; }

    [Column("whatsappLinkedAt")]
    public DateTime? WhatsappLinkedAt { get; set; }

    [Column("phoneVerifiedAt")]
    public DateTime? PhoneVerifiedAt { get; set; }

    [Column("lastLoginAt")]
    public DateTime? LastLoginAt { get; set; }

    [Column("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updatedAt")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

[Table("paye_profiles")]
public class PayeProfile
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("profileId")]
    [MaxLength(64)]
    public string ProfileId { get; set; } = string.Empty;

    [Column("userId")]
    public Guid UserId { get; set; }

    public User? User { get; set; }

    [Column("issuerMode")]
    [MaxLength(40)]
    public string IssuerMode { get; set; } = "internal";

    [Column("externalIssuerRef")]
    [MaxLength(100)]
    public string? ExternalIssuerRef { get; set; }

    [Column("immutable")]
    public bool Immutable { get; set; } = true;

    [Column("issuedAt")]
    public DateTime IssuedAt { get; set; } = DateTime.UtcNow;
}

[Table("phone_verifications")]
public class PhoneVerification
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("userId")]
    public Guid UserId { get; set; }

    [Column("phoneE164")]
    [MaxLength(20)]
    public string PhoneE164 { get; set; } = string.Empty;

    [Column("codeHash")]
    [MaxLength(128)]
    public string CodeHash { get; set; } = string.Empty;

    [Column("expiresAt")]
    public DateTime ExpiresAt { get; set; }

    [Column("attemptCount")]
    public int AttemptCount { get; set; }

    [Column("maxAttempts")]
    public int MaxAttempts { get; set; } = 5;

    [Column("lastSentAt")]
    public DateTime? LastSentAt { get; set; }

    [Column("sendCount")]
    public int SendCount { get; set; }

    [Column("consumed")]
    public bool Consumed { get; set; }

    [Column("purpose")]
    [MaxLength(40)]
    public string Purpose { get; set; } = "registration";

    [Column("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

[Table("refresh_tokens")]
public class RefreshToken
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("userId")]
    public Guid UserId { get; set; }

    [Column("tokenHash")]
    [MaxLength(128)]
    public string TokenHash { get; set; } = string.Empty;

    [Column("expiresAt")]
    public DateTime ExpiresAt { get; set; }

    [Column("revokedAt")]
    public DateTime? RevokedAt { get; set; }

    [Column("replacedByTokenId")]
    public Guid? ReplacedByTokenId { get; set; }

    [Column("userAgent")]
    [MaxLength(255)]
    public string? UserAgent { get; set; }

    [Column("ipAddress")]
    [MaxLength(64)]
    public string? IpAddress { get; set; }

    [Column("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

[Table("geographic_units")]
public class GeographicUnit
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("code")]
    [MaxLength(64)]
    public string Code { get; set; } = string.Empty;

    [Column("name")]
    [MaxLength(300)]
    public string Name { get; set; } = string.Empty;

    [Column("level")]
    [MaxLength(20)]
    public string Level { get; set; } = string.Empty;

    [Column("parentId")]
    public Guid? ParentId { get; set; }

    public GeographicUnit? Parent { get; set; }
    public ICollection<GeographicUnit> Children { get; set; } = new List<GeographicUnit>();

    [Column("isActive")]
    public bool IsActive { get; set; } = true;

    [Column("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updatedAt")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

[Table("user_geo_permissions")]
public class UserGeoPermission
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("userId")]
    public Guid UserId { get; set; }

    public User? User { get; set; }

    [Column("geographicUnitId")]
    public Guid GeographicUnitId { get; set; }

    public GeographicUnit? GeographicUnit { get; set; }

    [Column("includeDescendants")]
    public bool IncludeDescendants { get; set; } = true;

    [Column("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

[Table("audit_logs")]
public class AuditLog
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("actorUserId")]
    public Guid? ActorUserId { get; set; }

    [Column("action")]
    [MaxLength(80)]
    public string Action { get; set; } = string.Empty;

    [Column("resourceType")]
    [MaxLength(80)]
    public string? ResourceType { get; set; }

    [Column("resourceId")]
    [MaxLength(120)]
    public string? ResourceId { get; set; }

    [Column("ipAddress")]
    [MaxLength(64)]
    public string? IpAddress { get; set; }

    [Column("userAgent")]
    [MaxLength(255)]
    public string? UserAgent { get; set; }

    [Column("metadataJson")]
    public string? MetadataJson { get; set; }

    [Column("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

[Table("whatsapp_webhook_events")]
public class WhatsAppWebhookEvent
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("idempotencyKey")]
    [MaxLength(200)]
    public string IdempotencyKey { get; set; } = string.Empty;

    [Column("eventType")]
    [MaxLength(40)]
    public string EventType { get; set; } = string.Empty;

    [Column("fromPhoneE164")]
    [MaxLength(20)]
    public string? FromPhoneE164 { get; set; }

    [Column("status")]
    [MaxLength(40)]
    public string Status { get; set; } = "received";

    [Column("payloadSummaryJson")]
    public string? PayloadSummaryJson { get; set; }

    [Column("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("processedAt")]
    public DateTime? ProcessedAt { get; set; }
}

[Table("analytics_runs")]
public class AnalyticsRun
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("kind")]
    [MaxLength(40)]
    public string Kind { get; set; } = string.Empty;

    [Column("modelName")]
    [MaxLength(80)]
    public string ModelName { get; set; } = string.Empty;

    [Column("modelVersion")]
    [MaxLength(40)]
    public string ModelVersion { get; set; } = string.Empty;

    [Column("status")]
    [MaxLength(40)]
    public string Status { get; set; } = string.Empty;

    [Column("parametersJson")]
    public string? ParametersJson { get; set; }

    [Column("resultSummaryJson")]
    public string? ResultSummaryJson { get; set; }

    [Column("periodStart")]
    public DateTime? PeriodStart { get; set; }

    [Column("periodEnd")]
    public DateTime? PeriodEnd { get; set; }

    [Column("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("completedAt")]
    public DateTime? CompletedAt { get; set; }
}

/// <summary>
/// Canonical revenue fact table fed by EBS ingest (and optional reporting warehouse sync).
/// Analytics/dashboard query this — not banking core ledgers.
/// </summary>
[Table("revenue_collections")]
public class RevenueCollection
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("agencyId")]
    public Guid AgencyId { get; set; }

    [Column("geographicUnitId")]
    public Guid? GeographicUnitId { get; set; }

    public GeographicUnit? GeographicUnit { get; set; }

    [Column("collectedAt")]
    public DateTime CollectedAt { get; set; }

    [Column("amount")]
    public decimal Amount { get; set; }

    [Column("currency")]
    [MaxLength(3)]
    public string Currency { get; set; } = "NGN";

    [Column("externalRef")]
    [MaxLength(100)]
    public string? ExternalRef { get; set; }

    [Column("sourceKind")]
    [MaxLength(40)]
    public string SourceKind { get; set; } = "ebs";

    [Column("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

[Table("ebs_sync_checkpoints")]
public class EbsSyncCheckpoint
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("adapterName")]
    [MaxLength(80)]
    public string AdapterName { get; set; } = string.Empty;

    [Column("cursorUtc")]
    public DateTime CursorUtc { get; set; }

    [Column("lastRecords")]
    public int LastRecords { get; set; }

    [Column("updatedAt")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

[Table("data_freshness")]
public class DataFreshness
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("datasetKey")]
    [MaxLength(80)]
    public string DatasetKey { get; set; } = string.Empty;

    [Column("sourceKind")]
    [MaxLength(40)]
    public string SourceKind { get; set; } = string.Empty;

    [Column("sourceLabel")]
    [MaxLength(200)]
    public string SourceLabel { get; set; } = string.Empty;

    [Column("asOf")]
    public DateTime AsOf { get; set; }

    [Column("notes")]
    [MaxLength(500)]
    public string? Notes { get; set; }

    [Column("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updatedAt")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

[Table("chat_conversations")]
public class ChatConversation
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("userId")]
    public Guid UserId { get; set; }

    [Column("title")]
    [MaxLength(200)]
    public string Title { get; set; } = "Tax intelligence chat";

    [Column("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updatedAt")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ChatMessage> Messages { get; set; } = new List<ChatMessage>();
}

[Table("chat_messages")]
public class ChatMessage
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("conversationId")]
    public Guid ConversationId { get; set; }

    public ChatConversation? Conversation { get; set; }

    [Column("role")]
    [MaxLength(20)]
    public string Role { get; set; } = "user";

    [Column("content")]
    public string Content { get; set; } = string.Empty;

    [Column("metadataJson")]
    public string? MetadataJson { get; set; }

    [Column("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
