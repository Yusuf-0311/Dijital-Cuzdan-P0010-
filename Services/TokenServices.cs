using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SecureWallet.Api.Models;

namespace SecureWallet.Api.Services;

/// <summary>JWT ayarları. Key appsettings'te DEĞİL, user-secrets'ta tutulur.</summary>
public class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required] public string Issuer { get; set; } = string.Empty;
    [Required] public string Audience { get; set; } = string.Empty;
    [Required, MinLength(32)] public string Key { get; set; } = string.Empty;
    [Range(1, 1440)] public int ExpiryMinutes { get; set; } = 15;
    [Range(1, 30)] public int RefreshTokenDays { get; set; } = 7;
}

public record AccessToken(string Token, DateTime ExpiresAt);

/// <summary>Yeni üretilmiş refresh token: düz hali kullanıcıya gider, özeti veritabanına yazılır.</summary>
public record NewRefreshToken(string Token, string TokenHash, DateTime ExpiresAt);

public interface ITokenService
{
    AccessToken CreateAccessToken(User user);
    NewRefreshToken CreateRefreshToken();
    string HashRefreshToken(string token);
}

public class TokenService : ITokenService
{
    private readonly JwtOptions _options;

    public TokenService(IOptions<JwtOptions> options) => _options = options.Value;

    public AccessToken CreateAccessToken(User user)
    {
        var expiresAt = DateTime.UtcNow.AddMinutes(_options.ExpiryMinutes);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,       // bileti kim verdi
            Audience = _options.Audience,   // bilet kimin için
            Expires = expiresAt,
            Subject = new ClaimsIdentity(new[]
            {
                // "sub" = kullanıcı Id'si. ASP.NET bunu okurken ClaimTypes.NameIdentifier'a çevirir;
                // Yusuf'un GetUserId() metodu ikisini de okuyor.
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                // Ad soyad: arayüzde ve PDF dekontta "Sayın ..." satırında gösterilir.
                new Claim(JwtRegisteredClaimNames.UniqueName, user.FullName),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()) // her biletin benzersiz numarası
                // E-posta ve şifre bilgisi BİLİNÇLİ OLARAK yok: token'ın içi herkes tarafından okunabilir.
            }),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Key)),
                SecurityAlgorithms.HmacSha256)
        };

        return new AccessToken(new JsonWebTokenHandler().CreateToken(descriptor), expiresAt);
    }

    public NewRefreshToken CreateRefreshToken()
    {
        // 32 bayt (256 bit) kriptografik rastgele değer: tahmin edilemez, kaba kuvvetle bulunamaz.
        // JWT'nin aksine içinde hiçbir bilgi yok; anlamı sadece veritabanındaki kayıttan gelir.
        var token = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        return new NewRefreshToken(token, HashRefreshToken(token), DateTime.UtcNow.AddDays(_options.RefreshTokenDays));
    }

    // Şifrelerdeki gibi yavaş ve tuzlu bir hash'e (PBKDF2) gerek yok: şifreler kısa ve tahmin
    // edilebilir olduğu için yavaşlatılır, bu bilet ise 256 bit rastgele. Tuzsuz SHA-256 olması
    // aynı bilet için hep aynı özeti verir; böylece bilet veritabanında doğrudan özetiyle aranabilir.
    public string HashRefreshToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}