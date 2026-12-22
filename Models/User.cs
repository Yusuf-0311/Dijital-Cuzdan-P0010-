namespace SecureWallet.Api.Models;

public class User
{
    public int Id { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;

    // TC kimlik no düz metin saklanmaz (KVKK): aramak için HMAC-SHA256 özeti, ekranda göstermek için
    // sadece son 2 hane tutulur (bkz. NationalIdProtector). TC, telefon ve doğum tarihi yeni kayıtta
    // zorunludur; bu özellikten önce açılmış eski hesaplarda boş olabilir (o hesaplar e-postayla girer).
    public string? NationalIdHash { get; set; }
    public string? NationalIdLast2 { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? Phone { get; set; } // "5XXXXXXXXX" biçiminde (bkz. PhoneNumber.Normalize)
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty; 
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Hesap kilitleme: art arda hatalı giriş sayısı ve kilidin açılacağı an (UTC).
    // Başarılı girişte sayaç sıfırlanır; LockedUntil null ise hesap kilitli değildir.
    public int FailedLoginCount { get; set; }
    public DateTime? LockedUntil { get; set; }
    
    /// <summary>Ekranda, token'da ve dekontta kullanılan ad soyad. Veritabanı sütunu değildir.</summary>
    public string FullName => $"{FirstName} {LastName}".Trim();

    // İlişki: Bir kullanıcının bir cüzdanı olur
    public Wallet? Wallet { get; set; }
}
