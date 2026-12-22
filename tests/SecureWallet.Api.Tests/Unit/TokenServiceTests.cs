using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SecureWallet.Api.Models;
using SecureWallet.Api.Services;

namespace SecureWallet.Api.Tests.Unit;

public class TokenServiceTests
{
    private static readonly JwtOptions Settings = new()
    {
        Issuer = "SecureWallet",
        Audience = "SecureWallet.Client",
        Key = new string('k', 48),
        ExpiryMinutes = 15
    };

    private static TokenService CreateService() => new(Options.Create(Settings));

    private static TokenValidationParameters ValidationWith(string key) => new()
    {
        ValidIssuer = Settings.Issuer,
        ValidAudience = Settings.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
        ValidateLifetime = true
    };

    [Fact]
    public async Task Token_IsValid_AndCarriesUserId()
    {
        var token = CreateService().CreateAccessToken(new User { Id = 42, FirstName = "Kadir", LastName = "Temiz" });

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Token, ValidationWith(Settings.Key));

        Assert.True(result.IsValid);
        Assert.Equal("42", ((JsonWebToken)result.SecurityToken).Subject);
    }

    [Fact]
    public void Token_ExpiresAfterConfiguredMinutes()
    {
        var before = DateTime.UtcNow;
        var token = CreateService().CreateAccessToken(new User { Id = 1, FirstName = "Kadir", LastName = "Temiz" });

        Assert.InRange(token.ExpiresAt, before.AddMinutes(14), before.AddMinutes(16));
    }

    [Fact]
    public async Task Token_SignedWithAnotherKey_IsRejected()
    {
        var token = CreateService().CreateAccessToken(new User { Id = 42, FirstName = "Kadir", LastName = "Temiz" });

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Token, ValidationWith(new string('x', 48)));

        Assert.False(result.IsValid); // anahtarı bilmeyen sahte bilet üretemez / doğrulatamaz
    }

    [Fact]
    public void Token_DoesNotContainEmailOrPasswordHash()
    {
        var user = new User { Id = 7, FirstName = "Kadir", LastName = "Temiz", Email = "kadir@ornek.com", PasswordHash = "GIZLI_HASH", NationalIdHash = "GIZLI_TC_OZETI" };

        var jwt = new JsonWebToken(CreateService().CreateAccessToken(user).Token);

        Assert.DoesNotContain(jwt.Claims, c => c.Value.Contains("kadir@ornek.com") || c.Value.Contains("GIZLI_HASH") || c.Value.Contains("GIZLI_TC_OZETI"));
        Assert.Equal("Kadir Temiz", jwt.GetClaim(JwtRegisteredClaimNames.UniqueName).Value); // PDF'teki "Sayın ..." için
    }

    [Fact]
    public void RefreshToken_IsRandom_AndExpiresAfterConfiguredDays()
    {
        var service = CreateService();
        var before = DateTime.UtcNow;

        var a = service.CreateRefreshToken();
        var b = service.CreateRefreshToken();

        Assert.NotEqual(a.Token, b.Token);
        Assert.True(a.Token.Length >= 43); // 32 bayt = 256 bit, Base64Url ile 43 karakter
        Assert.InRange(a.ExpiresAt, before.AddDays(Settings.RefreshTokenDays).AddMinutes(-1), before.AddDays(Settings.RefreshTokenDays).AddMinutes(1));
    }

    [Fact]
    public void RefreshTokenHash_IsDeterministic_AndDiffersFromToken()
    {
        var service = CreateService();
        var token = service.CreateRefreshToken();

        Assert.Equal(token.TokenHash, service.HashRefreshToken(token.Token)); // aynı bilet hep aynı özet: arama yapılabilir
        Assert.NotEqual(token.Token, token.TokenHash);
        Assert.Equal(64, token.TokenHash.Length); // SHA-256, onaltılık
    }
}