using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Lrp.Application.Chat;

public sealed class ChatRequest
{
    [Required, MinLength(2), MaxLength(4000)]
    public string Message { get; set; } = string.Empty;

    public Guid? ConversationId { get; set; }

    public List<Guid>? GeographicUnitIds { get; set; }

    /// <summary>Optional: force mode tax_law | revenue | auto</summary>
    public string Mode { get; set; } = "auto";
}

public sealed class ChatResponse
{
    public required Guid ConversationId { get; init; }
    public required string Kind { get; init; }
    public required string Answer { get; init; }
    public IReadOnlyList<string> DidYouKnow { get; init; } = [];
    public IReadOnlyList<string> ComplianceNotes { get; init; } = [];
    public IReadOnlyList<string> Effects { get; init; } = [];
    public IReadOnlyList<ChatSource> Sources { get; init; } = [];
    public object? Analytics { get; init; }
    public IReadOnlyList<string> Caveats { get; init; } = [];
    public ChatMeta Meta { get; init; } = new();
}

public sealed class ChatSource
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public string? OfficialHint { get; init; }
}

public sealed class ChatMeta
{
    public string Provider { get; init; } = "stub";
    public string Model { get; init; } = "local";
    public string Intent { get; init; } = "general";
    public bool UsedLiveRevenueData { get; init; }
    public int KnowledgeChunksUsed { get; init; }
    public long LatencyMs { get; init; }
}

public sealed class ChatLlmMessage
{
    public required string Role { get; init; }
    public required string Content { get; init; }
}

public sealed class ChatCompletionRequest
{
    public required IReadOnlyList<ChatLlmMessage> Messages { get; init; }
    public double Temperature { get; init; } = 0.35;
    public int MaxTokens { get; init; } = 2500;
    public bool JsonMode { get; init; }
}

public sealed class ChatCompletionResult
{
    public required string Content { get; init; }
    public required string Provider { get; init; }
    public required string Model { get; init; }
}

public interface IChatLlmClient
{
    string ProviderName { get; }
    bool IsConfigured { get; }
    Task<ChatCompletionResult> CompleteAsync(ChatCompletionRequest request, CancellationToken cancellationToken = default);
}

public sealed class ChatRoutePlan
{
    [JsonPropertyName("intent")]
    public string Intent { get; set; } = "tax_law";

    [JsonPropertyName("needs_revenue_data")]
    public bool NeedsRevenueData { get; set; }

    [JsonPropertyName("metric_id")]
    public string? MetricId { get; set; }

    [JsonPropertyName("dimensions")]
    public List<string>? Dimensions { get; set; }

    [JsonPropertyName("clarification")]
    public string? Clarification { get; set; }

    [JsonPropertyName("topics")]
    public List<string>? Topics { get; set; }
}

public sealed class ChatConversationSummary
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required DateTime CreatedAt { get; init; }
    public required DateTime UpdatedAt { get; init; }
    public int MessageCount { get; init; }
}

public sealed class ChatMessageDto
{
    public required Guid Id { get; init; }
    public required string Role { get; init; }
    public required string Content { get; init; }
    public object? Metadata { get; init; }
    public required DateTime CreatedAt { get; init; }
}

public sealed class ChatConversationDetail
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required DateTime CreatedAt { get; init; }
    public required DateTime UpdatedAt { get; init; }
    public IReadOnlyList<ChatMessageDto> Messages { get; init; } = [];
}

public interface IChatService
{
    Task<ChatResponse> ChatAsync(Common.RequestUser user, ChatRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ChatConversationSummary>> ListConversationsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<ChatConversationDetail> GetConversationAsync(Guid userId, Guid conversationId, CancellationToken cancellationToken = default);
    Task DeleteConversationAsync(Guid userId, Guid conversationId, CancellationToken cancellationToken = default);
}
