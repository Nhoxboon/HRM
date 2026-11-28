using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Tokens;

namespace backend_dotnet.Security;

public sealed class JwtSettings
{
    public string SigningKey { get; init; } = "";
    public string Issuer { get; init; } = "hrm-backend";
    public string Audience { get; init; } = "hrm-api";
    public int LifetimeMinutes { get; init; } = 60;

    public bool IsValid() =>
        !string.IsNullOrWhiteSpace(Issuer) && !string.IsNullOrWhiteSpace(Audience) &&
        LifetimeMinutes is >= 1 and <= 1440 &&
        Convert.TryFromBase64String(SigningKey, new byte[SigningKey.Length], out var length) && length >= 32;

    public SymmetricSecurityKey GetKey() => new(Convert.FromBase64String(SigningKey));

    // Cả API và Gateway dùng cùng quy tắc kiểm tra chữ ký, issuer, audience và thời hạn.
    public TokenValidationParameters GetValidationParameters() => new()
    {
        ValidIssuer = Issuer,
        ValidAudience = Audience,
        IssuerSigningKey = GetKey(),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateIssuerSigningKey = true,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = JwtRegisteredClaimNames.Sub,
        RoleClaimType = "roles"
    };
}
