using System.ComponentModel.DataAnnotations;

namespace SecureWallet.Api.Dtos;

/// <summary>
/// Kayıt isteği. Kurallar [ApiController] tarafından otomatik kontrol edilir;
/// biri tutmazsa controller'a hiç girilmeden 400 döner.
/// </summary>
public class RegisterRequest
{
    [Required(ErrorMessage = "Kullanıcı adı zorunludur.")]
    [RegularExpression("^[a-zA-Z0-9_]{3,50}$",
        ErrorMessage = "Kullanıcı adı 3-50 karakter olmalı; sadece harf, rakam ve alt çizgi içerebilir.")]
    public string Username { get; set; } = string.Empty;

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
public record AuthUserDto(int Id, string Username, string Email, int WalletId);

/// <summary>Giriş isteği. Girişte şifre kuralları uygulanmaz, sadece boş olmamalı.</summary>
public class LoginRequest
{
    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre zorunludur.")]
    [StringLength(128, ErrorMessage = "Şifre en fazla 128 karakter olabilir.")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>
/// Giriş ve oturum yenileme yanıtı. AccessToken 15 dakika, RefreshToken 7 gün geçerlidir.
/// RefreshToken her yenilemede DEĞİŞİR: arayüz her seferinde yeni geleni saklamalıdır.
/// </summary>
public record LoginResponse(string AccessToken, DateTime ExpiresAt, int UserId, string Username,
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