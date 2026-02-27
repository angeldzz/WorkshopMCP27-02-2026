using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Exercise3Server.Models;
using Microsoft.IdentityModel.Tokens;

namespace Exercise3Server.Security;

public class JwtAuthenticationService
{
    private const string SecretKey = "MCP-Workshop-2025-Super-Secret-Key-DO-NOT-USE-IN-PRODUCTION";
    private readonly SymmetricSecurityKey _signingKey;
    private readonly JwtSecurityTokenHandler _tokenHandler;

    public JwtAuthenticationService()
    {
        _signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SecretKey));
        _tokenHandler = new JwtSecurityTokenHandler();
    }

    public AuthenticatedUser? ValidateToken(string token)
    {
        try
        {
            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = _signingKey,
                ValidateIssuer = false,
                ValidateAudience = false,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            };

            var principal = _tokenHandler.ValidateToken(token, validationParameters, out _);

            var userId = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var name = principal.FindFirst(ClaimTypes.Name)?.Value;
            var scopesClaim = principal.FindFirst("scopes")?.Value;
            var tier = principal.FindFirst("tier")?.Value ?? "base";

            if (string.IsNullOrEmpty(userId))
            {
                return null;
            }

            var scopes = scopesClaim?.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList() ?? new List<string>();

            return new AuthenticatedUser
            {
                UserId = userId,
                Name = name ?? "Unknown",
                Scopes = scopes,
                Tier = tier
            };
        }
        catch
        {
            return null;
        }
    }

    public string GenerateToken(string userId, string name, List<string> scopes, string tier, int expirationMinutes = 60)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(ClaimTypes.Name, name),
            new Claim("scopes", string.Join(",", scopes)),
            new Claim("tier", tier)
        };

        var credentials = new SigningCredentials(_signingKey, SecurityAlgorithms.HmacSha256);
        var expires = DateTime.UtcNow.AddMinutes(expirationMinutes);

        var token = new JwtSecurityToken(
            claims: claims,
            expires: expires,
            signingCredentials: credentials
        );

        return _tokenHandler.WriteToken(token);
    }
}