using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using LaborPolicy.Core.Constants;
using Microsoft.IdentityModel.Tokens;

namespace LaborPolicy.Tests.Helpers;

public static class MockJwtTokens
{
    public const string TestSecret = "SuperSecretTestKeyThatIsAtLeast32BytesLong123!";
    public const string TestIssuer = "https://test-issuer.com";
    public const string TestAudience = "test-audience";

    public static string GenerateToken(string userId, string role, string[] scopes, int expirationMinutes = 60)
    {
        var claims = new List<Claim>
        {
            new Claim(CustomClaims.UserId, userId),
            new Claim(CustomClaims.Role, role)
        };

        foreach (var scope in scopes)
        {
            claims.Add(new Claim(CustomClaims.DocumentScopeIds, scope));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSecret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = TestIssuer,
            Audience = TestAudience,
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddMinutes(expirationMinutes),
            SigningCredentials = creds
        };

        return new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler().CreateToken(descriptor);
    }
}
