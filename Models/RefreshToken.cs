namespace SecureWallet.Api.Models;

/// <summary>
/// Oturum yenileme bileti. Access token (JWT) 15 dakikada dolar; arayüz bu biletle kullanıcıya
/// tekrar şifre sordurmadan yeni bir access token alır.
/// Veritabanında biletin kendisi DEĞİL, SHA-256 özeti saklanır: veritabanı sızsa bile buradaki
/// değerlerle oturum açılamaz (şifrelerin hash'lenerek saklanmasıyla aynı mantık).
/// </summary>
public class RefreshToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }

    public string TokenHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }

    // Doluysa bilet artık kullanılamaz: yenilendi, çıkış yapıldı veya şifre değişti.
    public DateTime? RevokedAt { get; set; }

    // Bilet yenilendiyse yerine verilen biletin özeti: hangi biletin hangisinden türediği izlenebilir.
    public string? ReplacedByTokenHash { get; set; }
}
