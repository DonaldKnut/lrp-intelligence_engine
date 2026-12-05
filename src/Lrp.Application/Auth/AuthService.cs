using Lrp.Application.Common;
using Lrp.Application.Options;
using Lrp.Application.Ports;
using Lrp.Domain.Entities;
using Lrp.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Lrp.Application.Auth;

public interface IAuthService
{
    Task<object> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    Task<object> VerifyPhoneAsync(VerifyPhoneRequest request, CancellationToken cancellationToken = default);
    Task<object> ResendCodeAsync(ResendCodeRequest request, CancellationToken cancellationToken = default);
    Task<object> LoginAsync(LoginRequest request, RequestMeta? meta = null, CancellationToken cancellationToken = default);
    Task<object> RefreshAsync(string refreshToken, RequestMeta? meta = null, CancellationToken cancellationToken = default);
    Task<object> LogoutAsync(string refreshToken, Guid? userId = null, CancellationToken cancellationToken = default);
}

public sealed class AuthService(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    ICryptoService crypto,
    IPhoneNormalizer phoneNormalizer,
    IJwtTokenService jwtTokenService,
    ISmsSender smsSender,
    IPayeIssuer payeIssuer,
    IAuditService audit,
    IOptions<JwtOptions> jwtOptions,
    IOptions<AuthOptions> authOptions,
    IOptions<OtpOptions> otpOptions,
    IHostEnvironment environment,
    ILogger<AuthService> logger) : IAuthService
{
    public async Task<object> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Register attempt phoneLen={PhoneLen} hasEmail={HasEmail}",
            request.Phone?.Length ?? 0,
            !string.IsNullOrWhiteSpace(request.Email));

        try
        {
            var phoneE164 = phoneNormalizer.NormalizeToE164(request.Phone ?? string.Empty);
            if (await db.Users.AnyAsync(u => u.PhoneE164 == phoneE164, cancellationToken))
            {
                logger.LogWarning("Register rejected: phone already registered {PhoneE164}", phoneE164);
                throw new ConflictAppException("Phone number already registered");
            }

            var agency = await ResolveDefaultAgencyAsync(cancellationToken);
            var requireVerify = authOptions.Value.RequirePhoneVerification;

            var user = new User
            {
                Id = Guid.NewGuid(),
                PhoneE164 = phoneE164,
                FirstName = request.FirstName.Trim(),
                LastName = request.LastName.Trim(),
                Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant(),
                PasswordHash = passwordHasher.Hash(request.Password),
                Role = UserRoles.AgencyUser,
                Status = requireVerify ? UserStatuses.PendingPhoneVerification : UserStatuses.Active,
                PhoneVerifiedAt = requireVerify ? null : DateTime.UtcNow,
                AgencyId = agency.Id,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            db.Users.Add(user);
            await db.SaveChangesAsync(cancellationToken);

            await audit.RecordAsync(
                AuditActions.UserRegistered,
                user.Id,
                "user",
                user.Id.ToString(),
                new { agencyId = agency.Id, requirePhoneVerification = requireVerify },
                cancellationToken: cancellationToken);

            if (requireVerify)
            {
                await IssuePhoneVerificationAsync(user, "registration", cancellationToken);
                logger.LogInformation("Register ok (pending verify) userId={UserId} phone={Phone}", user.Id, phoneE164);
                return new
                {
                    userId = user.Id,
                    phoneE164,
                    status = user.Status,
                    message = "Registration successful. Verify phone with the one-time code."
                };
            }

            var paye = await payeIssuer.IssueProfileIdAsync(user.Id, cancellationToken);
            await audit.RecordAsync(
                AuditActions.PayeProfileIssued,
                user.Id,
                "paye_profile",
                paye.ProfileId,
                new { issuerMode = paye.IssuerMode, note = "System-issued profile ID; not an official tax identifier" },
                cancellationToken: cancellationToken);

            var tokens = await IssueTokenPairAsync(user, null, cancellationToken);
            logger.LogInformation(
                "Register ok (active+tokens) userId={UserId} phone={Phone} agencyId={AgencyId}",
                user.Id,
                phoneE164,
                agency.Id);
            return new
            {
                userId = user.Id,
                phoneE164,
                status = user.Status,
                payeProfileId = paye.ProfileId,
                payeDisclaimer = "This identifier is system-issued for LRP Revenue Intelligence and is not an official tax identifier.",
                accessToken = tokens.AccessToken,
                refreshToken = tokens.RefreshToken,
                tokenType = tokens.TokenType,
                expiresIn = tokens.ExpiresIn,
                message = "Registration successful. You can also login with phone and password."
            };
        }
        catch (AppException ex)
        {
            logger.LogWarning(ex, "Register failed status={Status} message={Message}", ex.StatusCode, ex.Message);
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Register unexpected failure");
            throw;
        }
    }

    /// <summary>Demo/default: assign the first active agency (seed DEMO-AGENCY). No agency field on the form.</summary>
    private async Task<Agency> ResolveDefaultAgencyAsync(CancellationToken cancellationToken)
    {
        var agency = await db.Agencies.FirstOrDefaultAsync(a => a.Code == "DEMO-AGENCY" && a.IsActive, cancellationToken)
            ?? await db.Agencies.Where(a => a.IsActive).OrderBy(a => a.CreatedAt).FirstOrDefaultAsync(cancellationToken);

        return agency ?? throw new BadRequestAppException("No active agency is configured. Run seed / contact admin.");
    }

    public async Task<object> VerifyPhoneAsync(VerifyPhoneRequest request, CancellationToken cancellationToken = default)
    {
        var phoneE164 = phoneNormalizer.NormalizeToE164(request.Phone);
        var user = await db.Users.FirstOrDefaultAsync(u => u.PhoneE164 == phoneE164, cancellationToken)
            ?? throw new BadRequestAppException("Invalid verification request");

        if (user.Status == UserStatuses.Active && user.PhoneVerifiedAt is not null)
            throw new BadRequestAppException("Phone already verified");

        var verification = await db.PhoneVerifications
            .Where(v => v.UserId == user.Id && v.PhoneE164 == phoneE164 && !v.Consumed && v.Purpose == "registration")
            .OrderByDescending(v => v.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new BadRequestAppException("No active verification code");

        if (verification.ExpiresAt < DateTime.UtcNow)
            throw new BadRequestAppException("Verification code expired");
        if (verification.AttemptCount >= verification.MaxAttempts)
            throw new ForbiddenAppException("Too many verification attempts");

        verification.AttemptCount += 1;
        await db.SaveChangesAsync(cancellationToken);

        if (crypto.Sha256(request.Code.Trim()) != verification.CodeHash)
            throw new UnauthorizedAppException("Invalid verification code");

        verification.Consumed = true;
        user.Status = UserStatuses.Active;
        user.PhoneVerifiedAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        var paye = await payeIssuer.IssueProfileIdAsync(user.Id, cancellationToken);

        await audit.RecordAsync(AuditActions.PhoneVerified, user.Id, "user", user.Id.ToString(), cancellationToken: cancellationToken);
        await audit.RecordAsync(
            AuditActions.PayeProfileIssued,
            user.Id,
            "paye_profile",
            paye.ProfileId,
            new { issuerMode = paye.IssuerMode, note = "System-issued profile ID; not an official tax identifier" },
            cancellationToken: cancellationToken);

        return new
        {
            userId = user.Id,
            status = user.Status,
            payeProfileId = paye.ProfileId,
            payeDisclaimer = "This identifier is system-issued for LRP Revenue Intelligence and is not an official tax identifier."
        };
    }

    public async Task<object> ResendCodeAsync(ResendCodeRequest request, CancellationToken cancellationToken = default)
    {
        var phoneE164 = phoneNormalizer.NormalizeToE164(request.Phone);
        var user = await db.Users.FirstOrDefaultAsync(u => u.PhoneE164 == phoneE164, cancellationToken);
        if (user is null || user.Status != UserStatuses.PendingPhoneVerification)
            return new { message = "If eligible, a new code has been sent." };

        var otp = otpOptions.Value;
        var latest = await db.PhoneVerifications
            .Where(v => v.UserId == user.Id && v.Purpose == "registration")
            .OrderByDescending(v => v.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (latest?.LastSentAt is not null &&
            DateTime.UtcNow - latest.LastSentAt.Value < TimeSpan.FromSeconds(otp.ResendCooldownSeconds))
        {
            throw new BadRequestAppException(
                $"Please wait {otp.ResendCooldownSeconds} seconds before requesting another code");
        }

        var oneHourAgo = DateTime.UtcNow.AddHours(-1);
        var recentCount = await db.PhoneVerifications.CountAsync(
            v => v.UserId == user.Id && v.Purpose == "registration" && v.CreatedAt > oneHourAgo,
            cancellationToken);
        if (recentCount >= otp.MaxSendsPerHour)
            throw new ForbiddenAppException("OTP send rate limit exceeded");

        await IssuePhoneVerificationAsync(user, "registration", cancellationToken);
        return new { message = "If eligible, a new code has been sent." };
    }

    public async Task<object> LoginAsync(LoginRequest request, RequestMeta? meta = null, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Login attempt phoneLen={PhoneLen} ip={Ip}", request.Phone?.Length ?? 0, meta?.IpAddress);

        string phoneE164;
        try
        {
            phoneE164 = phoneNormalizer.NormalizeToE164(request.Phone ?? string.Empty);
        }
        catch (AppException ex)
        {
            logger.LogWarning(ex, "Login failed: invalid phone format");
            throw;
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.PhoneE164 == phoneE164, cancellationToken);
        if (user is null)
        {
            logger.LogWarning("Login failed: unknown user phone={Phone}", phoneE164);
            await audit.RecordAsync(AuditActions.LoginFailure, metadata: new { reason = "unknown_user" }, ipAddress: meta?.IpAddress, userAgent: meta?.UserAgent, cancellationToken: cancellationToken);
            throw new UnauthorizedAppException("Invalid credentials");
        }

        if (!passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            logger.LogWarning("Login failed: bad password userId={UserId} phone={Phone}", user.Id, phoneE164);
            await audit.RecordAsync(AuditActions.LoginFailure, user.Id, metadata: new { reason = "bad_password" }, ipAddress: meta?.IpAddress, userAgent: meta?.UserAgent, cancellationToken: cancellationToken);
            throw new UnauthorizedAppException("Invalid credentials");
        }

        if (user.Status == UserStatuses.PendingPhoneVerification)
        {
            if (authOptions.Value.RequirePhoneVerification)
                throw new ForbiddenAppException("Phone verification required before login");

            // Soften prior pending accounts when OTP gate is off.
            user.Status = UserStatuses.Active;
            user.PhoneVerifiedAt ??= DateTime.UtcNow;
            if (!await db.PayeProfiles.AnyAsync(p => p.UserId == user.Id, cancellationToken))
                await payeIssuer.IssueProfileIdAsync(user.Id, cancellationToken);
        }
        else if (user.Status != UserStatuses.Active)
        {
            throw new ForbiddenAppException("Account is not active");
        }

        user.LastLoginAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        var tokens = await IssueTokenPairAsync(user, meta, cancellationToken);
        await audit.RecordAsync(AuditActions.LoginSuccess, user.Id, "user", user.Id.ToString(), ipAddress: meta?.IpAddress, userAgent: meta?.UserAgent, cancellationToken: cancellationToken);
        logger.LogInformation("Login ok userId={UserId} phone={Phone} role={Role}", user.Id, phoneE164, user.Role);

        return new
        {
            accessToken = tokens.AccessToken,
            refreshToken = tokens.RefreshToken,
            tokenType = tokens.TokenType,
            expiresIn = tokens.ExpiresIn,
            user = new
            {
                id = user.Id,
                role = user.Role,
                agencyId = user.AgencyId,
                phoneE164 = user.PhoneE164
            }
        };
    }

    public async Task<object> RefreshAsync(string refreshToken, RequestMeta? meta = null, CancellationToken cancellationToken = default)
    {
        var tokenHash = crypto.Sha256(refreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);
        if (stored is null || stored.RevokedAt is not null || stored.ExpiresAt < DateTime.UtcNow)
            throw new UnauthorizedAppException("Invalid refresh token");

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == stored.UserId, cancellationToken);
        if (user is null || user.Status != UserStatuses.Active)
            throw new UnauthorizedAppException("Invalid refresh token");

        stored.RevokedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        var tokens = await IssueTokenPairAsync(user, meta, cancellationToken);
        var newHash = crypto.Sha256(tokens.RefreshToken);
        var newRow = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == newHash, cancellationToken);
        if (newRow is not null)
        {
            stored.ReplacedByTokenId = newRow.Id;
            await db.SaveChangesAsync(cancellationToken);
        }

        await audit.RecordAsync(AuditActions.TokenRefreshed, user.Id, "refresh_token", stored.Id.ToString(), ipAddress: meta?.IpAddress, userAgent: meta?.UserAgent, cancellationToken: cancellationToken);
        return new
        {
            accessToken = tokens.AccessToken,
            refreshToken = tokens.RefreshToken,
            tokenType = tokens.TokenType,
            expiresIn = tokens.ExpiresIn
        };
    }

    public async Task<object> LogoutAsync(string refreshToken, Guid? userId = null, CancellationToken cancellationToken = default)
    {
        var tokenHash = crypto.Sha256(refreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);
        if (stored is not null && stored.RevokedAt is null)
        {
            stored.RevokedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            await audit.RecordAsync(AuditActions.Logout, userId ?? stored.UserId, "refresh_token", stored.Id.ToString(), cancellationToken: cancellationToken);
        }

        return new { message = "Logged out" };
    }

    private async Task IssuePhoneVerificationAsync(User user, string purpose, CancellationToken cancellationToken)
    {
        var otp = otpOptions.Value;
        var code = crypto.GenerateNumericOtp(otp.Length);
        db.PhoneVerifications.Add(new PhoneVerification
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            PhoneE164 = user.PhoneE164,
            CodeHash = crypto.Sha256(code),
            ExpiresAt = DateTime.UtcNow.AddSeconds(otp.TtlSeconds),
            AttemptCount = 0,
            MaxAttempts = otp.MaxAttempts,
            LastSentAt = DateTime.UtcNow,
            SendCount = 1,
            Consumed = false,
            Purpose = purpose,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);

        await smsSender.SendOtpAsync(
            user.PhoneE164,
            $"Your LRP verification code expires in {otp.TtlSeconds / 60} minutes.",
            cancellationToken);

        if (environment.IsDevelopment())
        {
            // Dev helper: OTP is logged by stub SMS; never return in API responses.
        }
    }

    private async Task<TokenPair> IssueTokenPairAsync(User user, RequestMeta? meta, CancellationToken cancellationToken)
    {
        var jwt = jwtOptions.Value;
        var requestUser = new RequestUser
        {
            UserId = user.Id,
            AgencyId = user.AgencyId,
            Role = user.Role,
            Status = user.Status,
            PhoneE164 = user.PhoneE164
        };

        var accessToken = jwtTokenService.CreateAccessToken(requestUser, jwt.AccessTtlSeconds);
        var refreshToken = crypto.GenerateOpaqueToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = crypto.Sha256(refreshToken),
            ExpiresAt = DateTime.UtcNow.AddSeconds(jwt.RefreshTtlSeconds),
            UserAgent = meta?.UserAgent,
            IpAddress = meta?.IpAddress,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);

        return new TokenPair(accessToken, refreshToken, "Bearer", jwt.AccessTtlSeconds);
    }

    private sealed record TokenPair(string AccessToken, string RefreshToken, string TokenType, int ExpiresIn);
}
