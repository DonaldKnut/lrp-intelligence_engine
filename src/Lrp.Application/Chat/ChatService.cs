using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Lrp.Application.Analytics;
using Lrp.Application.Auth;
using Lrp.Application.Common;
using Lrp.Application.Options;
using Lrp.Application.Ports;
using Lrp.Application.Services;
using Lrp.Domain.Entities;
using Lrp.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Lrp.Application.Chat;

public sealed class ChatService(
    IAppDbContext db,
    IChatLlmClient llm,
    IAnalyticsService analytics,
    IAuditService audit,
    IOptions<LlmOptions> llmOptions,
    ILogger<ChatService> logger) : IChatService
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    public async Task<ChatResponse> ChatAsync(RequestUser user, ChatRequest request, CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();
        var opts = llmOptions.Value;
        var message = opts.AllowPii ? request.Message.Trim() : StripLikelyPii(request.Message.Trim());
        if (message.Length < 2)
            throw new BadRequestAppException("Message is required");

        var conversation = await GetOrCreateConversationAsync(user.UserId, request.ConversationId, message, cancellationToken);
        db.ChatMessages.Add(new ChatMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversation.Id,
            Role = "user",
            Content = message,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);

        var knowledge = NigeriaTaxKnowledgeBase.Retrieve(message, take: 6);
        var history = await db.ChatMessages
            .Where(m => m.ConversationId == conversation.Id)
            .OrderByDescending(m => m.CreatedAt)
            .Take(12)
            .ToListAsync(cancellationToken);
        var historyMessages = history
            .OrderBy(m => m.CreatedAt)
            .Select(m => new ChatLlmMessage { Role = m.Role, Content = m.Content })
            .ToList();

        var route = await RouteAsync(message, request.Mode, knowledge, cancellationToken);
        object? analyticsPayload = null;
        var usedRevenue = false;

        if (route.NeedsRevenueData && string.IsNullOrWhiteSpace(route.Clarification))
        {
            try
            {
                var metricId = route.MetricId ?? "total_revenue";
                if (MetricCatalog.ApprovedMetrics.All(m => m.Id != metricId))
                    metricId = "total_revenue";

                analyticsPayload = await analytics.QueryAsync(
                    user,
                    new AnalyticsQueryRequest
                    {
                        Question = message,
                        GeographicUnitIds = request.GeographicUnitIds
                    },
                    cancellationToken);
                usedRevenue = true;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Chat analytics enrichment failed; continuing with tax knowledge only");
            }
        }

        ChatResponse response;
        if (!string.IsNullOrWhiteSpace(route.Clarification) && route.Intent == "clarification")
        {
            response = new ChatResponse
            {
                ConversationId = conversation.Id,
                Kind = "clarification",
                Answer = route.Clarification!,
                DidYouKnow = knowledge.Select(k => k.DidYouKnow).Where(x => !string.IsNullOrWhiteSpace(x)).Cast<string>().Take(2).ToList(),
                ComplianceNotes = ["Clarify the tax type, period, and geography before applying controls."],
                Effects = [],
                Sources = knowledge.Select(ToSource).ToList(),
                Analytics = analyticsPayload,
                Caveats = DefaultCaveats(),
                Meta = BuildMeta(route.Intent, usedRevenue, knowledge.Count, sw.ElapsedMilliseconds)
            };
        }
        else if (llm.IsConfigured)
        {
            response = await GenerateWithLlmAsync(
                conversation.Id, message, historyMessages, knowledge, route, analyticsPayload, usedRevenue, sw.ElapsedMilliseconds, cancellationToken);
        }
        else
        {
            response = GenerateGroundedFallback(
                conversation.Id, message, knowledge, route, analyticsPayload, usedRevenue, sw.ElapsedMilliseconds);
        }

        db.ChatMessages.Add(new ChatMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversation.Id,
            Role = "assistant",
            Content = response.Answer,
            MetadataJson = JsonSerializer.Serialize(new
            {
                response.Kind,
                response.Meta,
                response.DidYouKnow,
                response.ComplianceNotes,
                response.Effects,
                sources = response.Sources.Select(s => s.Id)
            }, JsonOpts),
            CreatedAt = DateTime.UtcNow
        });
        conversation.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        await audit.RecordAsync(
            AuditActions.ChatMessage,
            user.UserId,
            "chat_conversation",
            conversation.Id.ToString(),
            new { response.Kind, response.Meta.Intent, response.Meta.Provider, usedRevenue },
            cancellationToken: cancellationToken);

        return response;
    }

    public async Task<IReadOnlyList<ChatConversationSummary>> ListConversationsAsync(
        Guid userId, CancellationToken cancellationToken = default)
    {
        return await db.ChatConversations
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.UpdatedAt)
            .Select(c => new ChatConversationSummary
            {
                Id = c.Id,
                Title = c.Title,
                CreatedAt = c.CreatedAt,
                UpdatedAt = c.UpdatedAt,
                MessageCount = c.Messages.Count
            })
            .Take(50)
            .ToListAsync(cancellationToken);
    }

    public async Task<ChatConversationDetail> GetConversationAsync(
        Guid userId, Guid conversationId, CancellationToken cancellationToken = default)
    {
        var conversation = await db.ChatConversations
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == conversationId && c.UserId == userId, cancellationToken)
            ?? throw new NotFoundAppException("Conversation not found");

        var messages = await db.ChatMessages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync(cancellationToken);

        return new ChatConversationDetail
        {
            Id = conversation.Id,
            Title = conversation.Title,
            CreatedAt = conversation.CreatedAt,
            UpdatedAt = conversation.UpdatedAt,
            Messages = messages.Select(m => new ChatMessageDto
            {
                Id = m.Id,
                Role = m.Role,
                Content = m.Content,
                Metadata = TryParseMetadata(m.MetadataJson),
                CreatedAt = m.CreatedAt
            }).ToList()
        };
    }

    public async Task DeleteConversationAsync(
        Guid userId, Guid conversationId, CancellationToken cancellationToken = default)
    {
        var conversation = await db.ChatConversations
            .FirstOrDefaultAsync(c => c.Id == conversationId && c.UserId == userId, cancellationToken)
            ?? throw new NotFoundAppException("Conversation not found");

        db.ChatConversations.Remove(conversation);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<ChatConversation> GetOrCreateConversationAsync(
        Guid userId, Guid? conversationId, string firstMessage, CancellationToken cancellationToken)
    {
        if (conversationId is Guid id)
        {
            var existing = await db.ChatConversations
                .FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, cancellationToken)
                ?? throw new NotFoundAppException("Conversation not found");
            return existing;
        }

        var created = new ChatConversation
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = firstMessage.Length <= 80 ? firstMessage : firstMessage[..80] + "…",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.ChatConversations.Add(created);
        await db.SaveChangesAsync(cancellationToken);
        return created;
    }

    private static object? TryParseMetadata(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<JsonElement>(json); }
        catch { return null; }
    }

    private async Task<ChatRoutePlan> RouteAsync(
        string message,
        string mode,
        IReadOnlyList<TaxKnowledgeChunk> knowledge,
        CancellationToken cancellationToken)
    {
        if (string.Equals(mode, "tax_law", StringComparison.OrdinalIgnoreCase))
            return new ChatRoutePlan { Intent = "tax_law", NeedsRevenueData = false, Topics = knowledge.Select(k => k.Id).ToList() };
        if (string.Equals(mode, "revenue", StringComparison.OrdinalIgnoreCase))
            return new ChatRoutePlan { Intent = "revenue_ops", NeedsRevenueData = true, MetricId = "total_revenue" };

        var heuristic = HeuristicRoute(message);
        if (!llm.IsConfigured)
            return heuristic;

        try
        {
            var catalog = string.Join(", ", MetricCatalog.ApprovedMetrics.Select(m => m.Id));
            var completion = await llm.CompleteAsync(new ChatCompletionRequest
            {
                Temperature = 0.1,
                MaxTokens = 400,
                JsonMode = true,
                Messages =
                [
                    new ChatLlmMessage
                    {
                        Role = "system",
                        Content = """
You are a router for LRP Revenue Intelligence (Nigeria). Return ONLY JSON:
{"intent":"tax_law|compliance|revenue_ops|mixed|clarification","needs_revenue_data":true|false,"metric_id":"optional approved metric","dimensions":["optional"],"clarification":"optional question","topics":["optional knowledge ids"]}
Rules:
- needs_revenue_data=true only if the user asks about collections, KPIs, trends, LGA/ward totals, or agency performance numbers.
- For pure law/compliance/did-you-know questions, needs_revenue_data=false.
- metric_id must be one of the approved catalog ids when needs_revenue_data is true.
- If the question is too vague to answer well, intent=clarification.
"""
                    },
                    new ChatLlmMessage
                    {
                        Role = "user",
                        Content = $"Approved metrics: {catalog}\nKnowledge ids: {string.Join(", ", knowledge.Select(k => k.Id))}\nUser: {message}"
                    }
                ]
            }, cancellationToken);

            var json = ExtractJson(completion.Content);
            var plan = JsonSerializer.Deserialize<ChatRoutePlan>(json, JsonOpts);
            if (plan is not null)
                return plan;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "LLM routing failed; using heuristic route");
        }

        return heuristic;
    }

    private static ChatRoutePlan HeuristicRoute(string message)
    {
        var q = message.ToLowerInvariant();
        var revenueHints = new[] { "collection", "revenue", "kpi", "dashboard", "how much", "total", "lga", "ward", "street", "trend", "anomaly", "forecast" };
        var lawHints = new[] { "law", "act", "vat", "paye", "cit", "wht", "compliance", "penalty", "firs", "tin", "levy", "finance act", "employer", "remit" };

        var wantsRevenue = revenueHints.Count(h => q.Contains(h)) >= 1;
        var wantsLaw = lawHints.Count(h => q.Contains(h)) >= 1;

        if (wantsRevenue && wantsLaw)
            return new ChatRoutePlan { Intent = "mixed", NeedsRevenueData = true, MetricId = q.Contains("lga") ? "revenue_by_lga" : "total_revenue" };
        if (wantsRevenue)
            return new ChatRoutePlan { Intent = "revenue_ops", NeedsRevenueData = true, MetricId = q.Contains("lga") ? "revenue_by_lga" : "total_revenue" };
        if (q.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length < 3)
            return new ChatRoutePlan { Intent = "clarification", Clarification = "Which Nigerian tax topic should we cover (PAYE, VAT, CIT, WHT, LGA levies), and do you also want live collection figures for your authorized geography?" };

        return new ChatRoutePlan { Intent = "tax_law", NeedsRevenueData = false };
    }

    private async Task<ChatResponse> GenerateWithLlmAsync(
        Guid conversationId,
        string message,
        List<ChatLlmMessage> history,
        IReadOnlyList<TaxKnowledgeChunk> knowledge,
        ChatRoutePlan route,
        object? analyticsPayload,
        bool usedRevenue,
        long latencySoFar,
        CancellationToken cancellationToken)
    {
        var knowledgeBlock = string.Join("\n\n", knowledge.Select(k =>
            $"### {k.Title} ({k.Id})\nCategory: {k.Category}\nOfficial hint: {k.OfficialHint}\nDid you know: {k.DidYouKnow}\n{k.Body}"));

        var analyticsBlock = analyticsPayload is null
            ? "(no live revenue payload)"
            : JsonSerializer.Serialize(analyticsPayload, JsonOpts);

        var system = """
You are LRP Tax Intelligence — a senior Nigerian tax, IGR, and compliance advisor embedded in a revenue intelligence platform for agencies.

Mission:
- Be incredibly useful on Nigerian tax law concepts, compliance controls, effects of non-compliance, and "did you know" insights.
- Be precise about multi-tier taxation (FIRS vs State IRS vs LGA approved levies).
- When live analytics JSON is provided, treat those numbers as the ONLY source of agency collection figures. Never invent Naira amounts.
- If analytics are absent, still give excellent legal/compliance guidance and say live figures were not queried.
- Prefer actionable controls for employers/agencies over rote statute quoting.
- Flag that Finance Acts change rates/thresholds; advise verifying current FIRS/State IRS notices.
- Do NOT provide criminal evasion advice. Do NOT bypass authorization or ask for taxpayer secrets.

Return ONLY JSON with this shape:
{
  "answer": "markdown string with depth: overview, legal framing, practical compliance, effects",
  "did_you_know": ["...", "..."],
  "compliance_notes": ["...", "..."],
  "effects": ["...", "..."],
  "caveats": ["..."]
}
""";

        var messages = new List<ChatLlmMessage>
        {
            new() { Role = "system", Content = system },
            new()
            {
                Role = "user",
                Content = $"""
Intent: {route.Intent}
Needs revenue data: {route.NeedsRevenueData}

GROUNDING — Nigerian tax knowledge chunks:
{knowledgeBlock}

GROUNDING — live analytics JSON (authorization already enforced server-side):
{analyticsBlock}

Conversation so far (may be truncated):
{string.Join("\n", history.TakeLast(8).Select(h => $"{h.Role}: {h.Content}"))}

Current user question:
{message}
"""
            }
        };

        var completion = await llm.CompleteAsync(new ChatCompletionRequest
        {
            Messages = messages,
            Temperature = llmOptions.Value.Temperature,
            MaxTokens = llmOptions.Value.MaxOutputTokens,
            JsonMode = true
        }, cancellationToken);

        try
        {
            var json = ExtractJson(completion.Content);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            return new ChatResponse
            {
                ConversationId = conversationId,
                Kind = usedRevenue ? "analytics_backed" : "answer",
                Answer = root.GetProperty("answer").GetString() ?? completion.Content,
                DidYouKnow = ReadStringArray(root, "did_you_know"),
                ComplianceNotes = ReadStringArray(root, "compliance_notes"),
                Effects = ReadStringArray(root, "effects"),
                Sources = knowledge.Select(ToSource).ToList(),
                Analytics = analyticsPayload,
                Caveats = ReadStringArray(root, "caveats").Concat(DefaultCaveats()).Distinct().ToList(),
                Meta = new ChatMeta
                {
                    Provider = completion.Provider,
                    Model = completion.Model,
                    Intent = route.Intent,
                    UsedLiveRevenueData = usedRevenue,
                    KnowledgeChunksUsed = knowledge.Count,
                    LatencyMs = latencySoFar
                }
            };
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to parse structured chat JSON; returning prose");
            return new ChatResponse
            {
                ConversationId = conversationId,
                Kind = usedRevenue ? "analytics_backed" : "answer",
                Answer = completion.Content,
                DidYouKnow = knowledge.Select(k => k.DidYouKnow!).Where(x => !string.IsNullOrWhiteSpace(x)).Take(3).ToList()!,
                ComplianceNotes = ["Verify current Finance Act / FIRS / State IRS circulars before acting."],
                Effects = ["Outdated rate assumptions can create under-/over-remittance risk."],
                Sources = knowledge.Select(ToSource).ToList(),
                Analytics = analyticsPayload,
                Caveats = DefaultCaveats(),
                Meta = BuildMeta(route.Intent, usedRevenue, knowledge.Count, latencySoFar, completion.Provider, completion.Model)
            };
        }
    }

    private ChatResponse GenerateGroundedFallback(
        Guid conversationId,
        string message,
        IReadOnlyList<TaxKnowledgeChunk> knowledge,
        ChatRoutePlan route,
        object? analyticsPayload,
        bool usedRevenue,
        long latencyMs)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("### LRP Tax Intelligence (grounded local mode)");
        sb.AppendLine();
        sb.AppendLine($"You asked: *{message}*");
        sb.AppendLine();
        sb.AppendLine("Configure `Llm:Provider=openrouter` (or `gemini`) and `Llm:ApiKey` for full model reasoning. Meanwhile, here is curated Nigerian tax grounding:");
        sb.AppendLine();
        foreach (var chunk in knowledge)
        {
            sb.AppendLine($"#### {chunk.Title}");
            sb.AppendLine(chunk.Body.Trim());
            sb.AppendLine();
        }

        if (analyticsPayload is not null)
        {
            sb.AppendLine("#### Live authorized revenue snapshot");
            sb.AppendLine("```json");
            sb.AppendLine(JsonSerializer.Serialize(analyticsPayload, JsonOpts));
            sb.AppendLine("```");
        }

        return new ChatResponse
        {
            ConversationId = conversationId,
            Kind = usedRevenue ? "analytics_backed" : "answer",
            Answer = sb.ToString(),
            DidYouKnow = knowledge.Select(k => k.DidYouKnow!).Where(x => !string.IsNullOrWhiteSpace(x)).Take(3).ToList()!,
            ComplianceNotes = knowledge
                .Where(k => k.Category is "compliance" or "enforcement" or "employer")
                .Select(k => $"{k.Title}: follow statutory remittance/filing calendars and keep evidence.")
                .Distinct()
                .Take(4)
                .DefaultIfEmpty("Maintain registration, correct authority routing (FIRS vs State IRS), and remittance evidence.")
                .ToList(),
            Effects = [
                "Late remittance typically attracts penalties and interest.",
                "Ultra vires LGA levies undermine sustainable IGR and taxpayer trust.",
                "Weak PAYE controls create back-duty exposure for employers as collecting agents."
            ],
            Sources = knowledge.Select(ToSource).ToList(),
            Analytics = analyticsPayload,
            Caveats = DefaultCaveats().Append("LLM API key not configured — response is retrieval-grounded without generative synthesis.").ToList(),
            Meta = BuildMeta(route.Intent, usedRevenue, knowledge.Count, latencyMs, "grounded-fallback", "local-kb")
        };
    }

    private ChatMeta BuildMeta(
        string intent,
        bool usedRevenue,
        int chunks,
        long latencyMs,
        string? provider = null,
        string? model = null) => new()
    {
        Provider = provider ?? (llm.IsConfigured ? llm.ProviderName : "grounded-fallback"),
        Model = model ?? (llm.IsConfigured ? llmOptions.Value.Model : "local-kb"),
        Intent = intent,
        UsedLiveRevenueData = usedRevenue,
        KnowledgeChunksUsed = chunks,
        LatencyMs = latencyMs
    };

    private static ChatSource ToSource(TaxKnowledgeChunk k) => new()
    {
        Id = k.Id,
        Title = k.Title,
        OfficialHint = k.OfficialHint
    };

    private static List<string> DefaultCaveats() =>
    [
        "This is decision-support for revenue/compliance teams — not formal legal advice.",
        "Nigerian tax rules change via Finance Acts and circulars; verify current official positions.",
        "Agency collection figures (if shown) come only from authorized SQL/EBS analytics — never model invention.",
        "Internal LRP PAYE profile IDs are not official tax identifiers unless an authorized issuer says so."
    ];

    private static List<string> ReadStringArray(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var arr) || arr.ValueKind != JsonValueKind.Array)
            return [];
        return arr.EnumerateArray().Select(e => e.GetString()).Where(s => !string.IsNullOrWhiteSpace(s)).Cast<string>().ToList();
    }

    private static string ExtractJson(string content)
    {
        var trimmed = content.Trim();
        if (trimmed.StartsWith("```"))
        {
            var start = trimmed.IndexOf('{');
            var end = trimmed.LastIndexOf('}');
            if (start >= 0 && end > start)
                return trimmed[start..(end + 1)];
        }

        var s = trimmed.IndexOf('{');
        var e = trimmed.LastIndexOf('}');
        if (s >= 0 && e > s)
            return trimmed[s..(e + 1)];
        return trimmed;
    }

    private static string StripLikelyPii(string question) =>
        Regex.Replace(
            Regex.Replace(question, @"\+?\d[\d\s\-()]{7,}\d", "[PHONE]"),
            @"[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}",
            "[EMAIL]",
            RegexOptions.IgnoreCase);
}
