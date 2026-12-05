using System.ComponentModel.DataAnnotations;

namespace Lrp.Application.Auth;

public sealed class RegisterRequest
{
    [Required, MinLength(7)]
    public string Phone { get; set; } = string.Empty;

    [Required, MaxLength(120)]
    public string FirstName { get; set; } = string.Empty;

    [Required, MaxLength(120)]
    public string LastName { get; set; } = string.Empty;

    [EmailAddress]
    public string? Email { get; set; }

    /// <summary>Agency GUID. Prefer this or <see cref="AgencyCode"/>.</summary>
    public Guid? AgencyId { get; set; }

    /// <summary>Agency code e.g. DEMO-AGENCY when AgencyId is omitted.</summary>
    [MaxLength(200)]
    public string? AgencyCode { get; set; }

    [Required, MinLength(8)]
    public string Password { get; set; } = string.Empty;
}

public sealed class VerifyPhoneRequest
{
    [Required]
    public string Phone { get; set; } = string.Empty;

    [Required, MinLength(4)]
    public string Code { get; set; } = string.Empty;
}

public sealed class ResendCodeRequest
{
    [Required]
    public string Phone { get; set; } = string.Empty;
}

public sealed class LoginRequest
{
    [Required]
    public string Phone { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}

public sealed class RefreshRequest
{
    [Required]
    public string RefreshToken { get; set; } = string.Empty;
}

public sealed class LogoutRequest
{
    [Required]
    public string RefreshToken { get; set; } = string.Empty;
}

public sealed class AnalyticsQueryRequest
{
    [Required, MinLength(3), MaxLength(1000)]
    public string Question { get; set; } = string.Empty;

    public List<Guid>? GeographicUnitIds { get; set; }
}

public sealed class LinkWhatsAppRequest
{
    [Required]
    public string Phone { get; set; } = string.Empty;

    [Required, MinLength(4)]
    public string Code { get; set; } = string.Empty;
}
