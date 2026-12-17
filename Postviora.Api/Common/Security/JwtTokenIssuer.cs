using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Postviora.Api.Common.Entities;
using Microsoft.IdentityModel.Tokens;

namespace Postviora.Api.Common.Security;

public record JwtTokenResult(string AccessToken, DateTimeOffset ExpiresAt);

public sealed class JwtTokenIssuer(IConfiguration configuration)
{
    public JwtTokenResult Create(User user)
    {
        var secretKey = configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(secretKey) || System.Text.Encoding.UTF8.GetByteCount(secretKey) < 32)
            throw new InvalidOperationException("Configure Jwt:Key with at least 32 bytes before starting Postviora.");
        var issuer = configuration["Jwt:Issuer"] ?? "https://api.postviora.com";
        var audience = configuration["Jwt:Audience"] ?? "https://app.postviora.com";
        var expiryMinutes = int.TryParse(configuration["Jwt:ExpiryMinutes"], out var exp) ? exp : 60;

        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(expiryMinutes);
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(JwtRegisteredClaimNames.Name, $"{user.FirstName} {user.LastName}".Trim()),
            new(ClaimTypes.Role, user.IsAdmin ? "Admin" : "User"),
            new("is_admin", user.IsAdmin ? "true" : "false")
        };

        if (!string.IsNullOrEmpty(user.SecurityStamp))
        {
            claims.Add(new Claim("security_stamp", user.SecurityStamp));
        }

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);

        return new JwtTokenResult(new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}
