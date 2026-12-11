using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using PersonalFinanceManager.Application.Services;
using PersonalFinanceManager.Core.Configurations;
using PersonalFinanceManager.Core.Entities;

namespace PersonalFinanceManager.UnitTests;

public class TokenServiceTests
{
    private const string TestKey = "unit-test-signing-key-that-is-at-least-32-bytes-long";

    private static JwtSettings Settings(string key = TestKey) => new()
    {
        SecretKey = key,
        Issuer = "PersonalFinanceManager",
        Audience = "PersonalFinanceManager",
        TokenExpirationMinutes = 60,
        RefreshTokenExpirationDays = 7
    };

    private static TokenService CreateService(string key = TestKey) => new(Options.Create(Settings(key)));

    private static ApplicationUser User() => new()
    {
        Id = "user-1",
        Email = "jane@example.com",
        FirstName = "Jane",
        LastName = "Doe"
    };

    [Fact]
    public void GenerateAccessToken_puts_user_and_role_claims_in_the_token()
    {
        var token = CreateService().GenerateAccessToken(User(), ["Admin", "User"]);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.Equal("PersonalFinanceManager", jwt.Issuer);
        Assert.Contains("PersonalFinanceManager", jwt.Audiences);
        Assert.Equal("user-1", jwt.Claims.Single(c => c.Type == ClaimTypes.NameIdentifier).Value);
        Assert.Equal("jane@example.com", jwt.Claims.Single(c => c.Type == ClaimTypes.Email).Value);
        Assert.Equal("Jane Doe", jwt.Claims.Single(c => c.Type == ClaimTypes.Name).Value);
        Assert.Equal(["Admin", "User"], jwt.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value));
    }

    [Fact]
    public void GenerateAccessToken_expires_after_the_configured_minutes()
    {
        var before = DateTime.UtcNow;

        var token = CreateService().GenerateAccessToken(User(), []);

        var expires = new JwtSecurityTokenHandler().ReadJwtToken(token).ValidTo;
        Assert.InRange(expires, before.AddMinutes(59), before.AddMinutes(61));
    }

    [Fact]
    public void GetPrincipalFromExpiredToken_accepts_an_expired_token_signed_with_the_same_key()
    {
        var expired = SignToken(TestKey, expires: DateTime.UtcNow.AddMinutes(-30));

        var principal = CreateService().GetPrincipalFromExpiredToken(expired);

        Assert.NotNull(principal);
        Assert.Equal("user-1", principal!.FindFirstValue(ClaimTypes.NameIdentifier));
    }

    [Fact]
    public void GetPrincipalFromExpiredToken_rejects_a_token_signed_with_another_key()
    {
        var forged = SignToken("a-different-signing-key-that-is-also-32-bytes-long!", DateTime.UtcNow.AddMinutes(30));

        Assert.Null(CreateService().GetPrincipalFromExpiredToken(forged));
    }

    [Fact]
    public void GetPrincipalFromExpiredToken_returns_null_for_garbage()
    {
        Assert.Null(CreateService().GetPrincipalFromExpiredToken("not-a-jwt"));
    }

    [Fact]
    public void GenerateRefreshToken_returns_64_random_bytes_each_time()
    {
        var service = CreateService();

        var first = service.GenerateRefreshToken();
        var second = service.GenerateRefreshToken();

        Assert.Equal(64, Convert.FromBase64String(first).Length);
        Assert.NotEqual(first, second);
    }

    private static string SignToken(string key, DateTime expires)
    {
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: "PersonalFinanceManager",
            audience: "PersonalFinanceManager",
            claims: [new Claim(ClaimTypes.NameIdentifier, "user-1")],
            notBefore: expires.AddHours(-2),
            expires: expires,
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
