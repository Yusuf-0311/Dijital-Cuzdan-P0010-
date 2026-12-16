using System.ComponentModel.DataAnnotations;

namespace SecureWallet.Api.Dtos;

/// <summary>
/// Kayıt isteği. Biçim kuralları [ApiController] tarafından otomatik kontrol edilir; biri tutmazsa
/// controller'a hiç girilmeden 400 döner. TC algoritması, telefonun biçimi ve 18 yaş kuralı
/// AuthService'te ayrıca kontrol edilir (servis doğrudan çağrılsa bile kural atlanamasın).
/// </summary>
public class RegisterRequest
{
    // Harf (Türkçe dahil), kelimeler arasında tek boşluk veya kesme işareti: "Ayşe", "Ali Rıza", "O'Brien"
    internal const string NamePattern = @"^\p{L}+(?:[ '’]\p{L}+)*$";

    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Ad 2-50 karakter olmalıdır.")]
    [RegularExpression(NamePattern, ErrorMessage = "Ad sadece harf, boşluk ve kesme işareti içerebilir.")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Soyad zorunludur.")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Soyad 2-50 karakter olmalıdır.")]
    [RegularExpression(NamePattern, ErrorMessage = "Soyad sadece harf, boşluk ve kesme işareti içerebilir.")]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage = "TC kimlik no zorunludur.")]
    [RegularExpression("^[1-9][0-9]{10}$", ErrorMessage = "TC kimlik no 11 haneli olmalı ve 0 ile başlamamalıdır.")]
    public string NationalId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
    public DateOnly? BirthDate { get; set; }

    [Required(ErrorMessage = "Telefon zorunludur.")]
    [StringLength(20, ErrorMessage = "Telefon en fazla 20 karakter olabilir.")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    [StringLength(256, ErrorMessage = "E-posta en fazla 256 karakter olabilir.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre zorunludur.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "Şifre 8-128 karakter olmalıdır.")]
    [RegularExpression("^(?=.*[A-Za-z])(?=.*\\d).+$",
        ErrorMessage = "Şifre en az bir harf ve bir rakam içermelidir.")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>Kayıt başarılı olunca dönen bilgi. Şifre veya hash ASLA dönülmez.</summary>
public record AuthUserDto(int Id, string FullName, string Email, int WalletId);

/// <summary>
/// Giriş isteği: TC kimlik no veya e-posta + şifre. 11 haneli sayıysa TC, değilse e-posta kabul edilir.
/// Girişte şifre kuralları uygulanmaz, sadece boş olmamalı.
/// </summary>
public class LoginRequest
{
    [Required(ErrorMessage = "TC kimlik no veya e-posta zorunludur.")]
    [StringLength(256, ErrorMessage = "TC kimlik no veya e-posta en fazla 256 karakter olabilir.")]
    public string Identifier { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre zorunludur.")]
    [StringLength(128, ErrorMessage = "Şifre en fazla 128 karakter olabilir.")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>
/// Giriş ve oturum yenileme yanıtı. AccessToken 15 dakika, RefreshToken 7 gün geçerlidir.
/// RefreshToken her yenilemede DEĞİŞİR: arayüz her seferinde yeni geleni saklamalıdır.
/// </summary>
public record LoginResponse(string AccessToken, DateTime ExpiresAt, int UserId, string FullName,
    string RefreshToken, DateTime RefreshTokenExpiresAt);

/// <summary>Oturum yenileme isteği: girişte veya son yenilemede alınan refresh token.</summary>
public class RefreshRequest
{
    [Required(ErrorMessage = "Refresh token zorunludur.")]
    [StringLength(128, ErrorMessage = "Geçersiz refresh token.")]
    public string RefreshToken { get; set; } = string.Empty;
}

/// <summary>
/// Şifre değiştirme isteği. Yeni şifre, kayıttaki kurallarla aynı kontrollerden geçer;
/// mevcut şifrede sadece boş olmaması ve uzunluk sınırı aranır.
/// </summary>
public class ChangePasswordRequest
{
    [Required(ErrorMessage = "Mevcut şifre zorunludur.")]
    [StringLength(128, ErrorMessage = "Şifre en fazla 128 karakter olabilir.")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Yeni şifre zorunludur.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "Yeni şifre 8-128 karakter olmalıdır.")]
    [RegularExpression("^(?=.*[A-Za-z])(?=.*\\d).+$",
        ErrorMessage = "Yeni şifre en az bir harf ve bir rakam içermelidir.")]
    public string NewPassword { get; set; } = string.Empty;
}