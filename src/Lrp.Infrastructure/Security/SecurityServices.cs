using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Lrp.Application.Common;
using Lrp.Application.Options;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using PhoneNumbers;

namespace Lrp.Infrastructure.Security;

public sealed class BcryptPasswordHasher : IPasswordHasher
{
    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, workFactor: 12);
    public bool Verify(string password, string hash) => BCrypt.Net.BCrypt.Verify(password, hash);
}

public sealed class CryptoService : ICryptoService
{
    public string Sha256(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public string GenerateNumericOtp(int length)
    {
        length = Math.Clamp(length, 4, 12);
        var max = (int)Math.Pow(10, length);
        var value = RandomNumberGenerator.GetInt32(0, max);
        return value.ToString($"D{length}");
    }

    public string GenerateOpaqueToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public string GeneratePayeProfileId(string prefix, int year)
    {
        var suffix = Convert.ToHexString(RandomNumberGenerator.GetBytes(4));
        return $"{prefix}-{year}-{suffix}";
    }
}

public sealed class PhoneNormalizer : IPhoneNormalizer
{
    private readonly PhoneNumberUtil _util = PhoneNumberUtil.GetInstance();

    public string NormalizeToE164(string phone, string defaultRegion = "NG")
    {
        if (string.IsNullOrWhiteSpace(phone))
            throw new BadRequestAppException("Phone number is required");

        try
        {
            var parsed = _util.Parse(phone.Trim(), defaultRegion);
            if (!_util.IsValidNumber(parsed))
                throw new BadRequestAppException("Invalid phone number (use E.164 like +2348012345678 or local NG format)");
            return _util.Format(parsed, PhoneNumberFormat.E164);
        }
        catch (NumberParseException)
        {
            throw new BadRequestAppException("Invalid phone number (use E.164 like +2348012345678 or local NG format)");
        }
    }
}

public sealed class JwtTokenService(IOptions<JwtOptions> jwtOptions) : IJwtTokenService
{
    public string CreateAccessToken(RequestUser user, int expiresInSeconds)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Value.AccessSecret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.UserId.ToString()),
            new Claim("agencyId", user.AgencyId.ToString()),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim("role", user.Role),
            new Claim("status", user.Status),
            new Claim("phoneE164", user.PhoneE164)
        };

        var token = new JwtSecurityToken(
            claims: claims,
            expires: DateTime.UtcNow.AddSeconds(expiresInSeconds),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
