using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Lrp.Application.Options;
using Lrp.Application.Ports;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Lrp.Infrastructure.Integrations;

/// <summary>Meta Cloud API text messages via Graph <c>/{phone-number-id}/messages</c>.</summary>
public sealed class MetaWhatsAppOutboundSender(
    HttpClient http,
    IOptions<WhatsAppOptions> options,
    ILogger<MetaWhatsAppOutboundSender> logger) : IWhatsAppOutboundSender
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public bool IsConfigured
    {
        get
        {
            var o = options.Value;
            return !IsPlaceholder(o.AccessToken) && !IsPlaceholder(o.PhoneNumberId);
        }
    }

    public async Task SendTextAsync(string toPhoneE164, string text, CancellationToken cancellationToken = default)
    {
        var o = options.Value;
        if (!IsConfigured)
            throw new InvalidOperationException("WhatsApp Meta credentials are not configured (AccessToken / PhoneNumberId).");

        var to = toPhoneE164.TrimStart('+');
        var url = $"{o.GraphBaseUrl.TrimEnd('/')}/{o.ApiVersion}/{o.PhoneNumberId}/messages";

        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", o.AccessToken);
        req.Content = new StringContent(JsonSerializer.Serialize(new
        {
            messaging_product = "whatsapp",
            recipient_type = "individual",
            to,
            type = "text",
            text = new { preview_url = false, body = text }
        }, JsonOpts), Encoding.UTF8, "application/json");

        using var res = await http.SendAsync(req, cancellationToken);
        var body = await res.Content.ReadAsStringAsync(cancellationToken);
        if (!res.IsSuccessStatusCode)
        {
            logger.LogError("WhatsApp Graph send failed ({Status}): {Body}", (int)res.StatusCode, body);
            throw new HttpRequestException($"WhatsApp Graph failed ({(int)res.StatusCode}): {body}");
        }

        logger.LogInformation("WhatsApp Graph message accepted for {To}", toPhoneE164);
    }

    private static bool IsPlaceholder(string? value) =>
        string.IsNullOrWhiteSpace(value) ||
        string.Equals(value, "replace-me", StringComparison.OrdinalIgnoreCase);
}

public sealed class LoggingWhatsAppOutboundSender(ILogger<LoggingWhatsAppOutboundSender> logger) : IWhatsAppOutboundSender
{
    public Task SendTextAsync(string toPhoneE164, string text, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("STUB WhatsApp outbound to {To}: {Text}", toPhoneE164, text);
        return Task.CompletedTask;
    }
}

/// <summary>Uses Meta Graph when Provider=meta and credentials are set; otherwise logs.</summary>
public sealed class ConfigurableWhatsAppOutboundSender(
    IOptions<WhatsAppOptions> options,
    MetaWhatsAppOutboundSender meta,
    LoggingWhatsAppOutboundSender stub) : IWhatsAppOutboundSender
{
    private IWhatsAppOutboundSender Active
    {
        get
        {
            var provider = options.Value.Provider;
            if (string.Equals(provider, "meta", StringComparison.OrdinalIgnoreCase) && meta.IsConfigured)
                return meta;
            return stub;
        }
    }

    public Task SendTextAsync(string toPhoneE164, string text, CancellationToken cancellationToken = default) =>
        Active.SendTextAsync(toPhoneE164, text, cancellationToken);
}
