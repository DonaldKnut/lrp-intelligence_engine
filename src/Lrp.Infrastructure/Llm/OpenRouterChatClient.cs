using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Lrp.Application.Chat;
using Lrp.Application.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Lrp.Infrastructure.Llm;

public sealed class OpenRouterChatClient(
    HttpClient http,
    IOptions<LlmOptions> options,
    ILogger<OpenRouterChatClient> logger) : IChatLlmClient
{
    public string ProviderName => "openrouter";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.Value.ApiKey);

    public async Task<ChatCompletionResult> CompleteAsync(ChatCompletionRequest request, CancellationToken cancellationToken = default)
    {
        var opts = options.Value;
        if (!IsConfigured)
            throw new InvalidOperationException("OpenRouter API key is not configured (Llm:ApiKey).");

        var baseUrl = string.IsNullOrWhiteSpace(opts.BaseUrl) ? "https://openrouter.ai/api/v1" : opts.BaseUrl.TrimEnd('/');
        var model = string.IsNullOrWhiteSpace(opts.Model) ? "google/gemini-2.0-flash-001" : opts.Model;

        async Task<ChatCompletionResult> CallAsync(string modelId)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/chat/completions");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", opts.ApiKey);
            if (!string.IsNullOrWhiteSpace(opts.HttpReferer))
                req.Headers.TryAddWithoutValidation("HTTP-Referer", opts.HttpReferer);
            if (!string.IsNullOrWhiteSpace(opts.AppTitle))
                req.Headers.TryAddWithoutValidation("X-Title", opts.AppTitle);

            var payload = new Dictionary<string, object?>
            {
                ["model"] = modelId,
                ["temperature"] = request.Temperature,
                ["max_tokens"] = request.MaxTokens,
                ["messages"] = request.Messages.Select(m => new { role = m.Role, content = m.Content }).ToArray()
            };
            if (request.JsonMode)
            {
                payload["response_format"] = new { type = "json_object" };
            }

            req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var res = await http.SendAsync(req, cancellationToken);
            var body = await res.Content.ReadAsStringAsync(cancellationToken);
            if (!res.IsSuccessStatusCode)
            {
                logger.LogWarning("OpenRouter error {Status}: {Body}", (int)res.StatusCode, body[..Math.Min(body.Length, 500)]);
                throw new HttpRequestException($"OpenRouter failed ({(int)res.StatusCode}): {body}");
            }

            using var doc = JsonDocument.Parse(body);
            var content = doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString() ?? string.Empty;

            return new ChatCompletionResult
            {
                Content = content,
                Provider = ProviderName,
                Model = modelId
            };
        }

        try
        {
            return await CallAsync(model);
        }
        catch (Exception ex) when (!string.IsNullOrWhiteSpace(opts.FallbackModel) &&
                                   !string.Equals(opts.FallbackModel, model, StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning(ex, "Primary model {Model} failed; trying fallback {Fallback}", model, opts.FallbackModel);
            return await CallAsync(opts.FallbackModel);
        }
    }
}

public sealed class GeminiChatClient(
    HttpClient http,
    IOptions<LlmOptions> options,
    ILogger<GeminiChatClient> logger) : IChatLlmClient
{
    public string ProviderName => "gemini";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.Value.ApiKey);

    public async Task<ChatCompletionResult> CompleteAsync(ChatCompletionRequest request, CancellationToken cancellationToken = default)
    {
        var opts = options.Value;
        if (!IsConfigured)
            throw new InvalidOperationException("Gemini API key is not configured (Llm:ApiKey).");

        // Prefer OpenAI-compatible Gemini endpoint when BaseUrl set; else Google Generative Language API.
        var model = string.IsNullOrWhiteSpace(opts.Model) ? "gemini-2.0-flash" : opts.Model.Replace("google/", "");
        if (!string.IsNullOrWhiteSpace(opts.BaseUrl) &&
            opts.BaseUrl.Contains("openrouter", StringComparison.OrdinalIgnoreCase))
        {
            // Misconfigured — Gemini client shouldn't use OpenRouter URL.
            logger.LogWarning("Gemini client ignoring OpenRouter BaseUrl; using Google Generative Language API");
        }

        var url =
            $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={opts.ApiKey}";

        var contents = request.Messages
            .Where(m => m.Role is not "system")
            .Select(m => new
            {
                role = m.Role == "assistant" ? "model" : "user",
                parts = new[] { new { text = m.Content } }
            })
            .ToArray();

        var system = string.Join("\n", request.Messages.Where(m => m.Role == "system").Select(m => m.Content));
        var payload = new Dictionary<string, object?>
        {
            ["contents"] = contents,
            ["generationConfig"] = new
            {
                temperature = request.Temperature,
                maxOutputTokens = request.MaxTokens,
                responseMimeType = request.JsonMode ? "application/json" : "text/plain"
            }
        };
        if (!string.IsNullOrWhiteSpace(system))
            payload["systemInstruction"] = new { parts = new[] { new { text = system } } };

        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        using var res = await http.SendAsync(req, cancellationToken);
        var body = await res.Content.ReadAsStringAsync(cancellationToken);
        if (!res.IsSuccessStatusCode)
        {
            logger.LogWarning("Gemini error {Status}: {Body}", (int)res.StatusCode, body[..Math.Min(body.Length, 500)]);
            throw new HttpRequestException($"Gemini failed ({(int)res.StatusCode}): {body}");
        }

        using var doc = JsonDocument.Parse(body);
        var text = doc.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString() ?? string.Empty;

        return new ChatCompletionResult
        {
            Content = text,
            Provider = ProviderName,
            Model = model
        };
    }
}

/// <summary>Selects OpenRouter / Gemini based on Llm:Provider; reports IsConfigured from the active provider.</summary>
public sealed class ConfigurableChatLlmClient(
    IOptions<LlmOptions> options,
    OpenRouterChatClient openRouter,
    GeminiChatClient gemini) : IChatLlmClient
{
    private IChatLlmClient Active =>
        string.Equals(options.Value.Provider, "gemini", StringComparison.OrdinalIgnoreCase)
            ? gemini
            : openRouter;

    public string ProviderName => Active.ProviderName;
    public bool IsConfigured =>
        !string.Equals(options.Value.Provider, "stub", StringComparison.OrdinalIgnoreCase) && Active.IsConfigured;

    public Task<ChatCompletionResult> CompleteAsync(ChatCompletionRequest request, CancellationToken cancellationToken = default) =>
        Active.CompleteAsync(request, cancellationToken);
}
