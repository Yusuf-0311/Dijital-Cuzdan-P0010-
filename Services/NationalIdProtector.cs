using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace SecureWallet.Api.Services;

/// <summary>TC kimlik no özetinin gizli anahtarı. Anahtar appsettings'te DEĞİL, user-secrets / .env'de tutulur.</summary>
public class NationalIdOptions
{
    public const string SectionName = "Security";

    [Required, MinLength(32)] public string NationalIdKey { get; set; } = string.Empty;
}

public interface INationalIdProtector
{
    /// <summary>TC kimlik numarasının aranabilir, geri çevrilemez özeti (64 onaltılık karakter).</summary>
    string Hash(string nationalId);
}

/// <summary>
/// TC kimlik no veritabanında düz metin saklanmaz (KVKK). Aramak için HMAC-SHA256 özeti saklanır.
/// Neden sadece SHA-256 değil? TC 11 haneli bir sayıdır ve algoritmaya uyan numara sayısı azdır:
/// saldırgan veritabanını ele geçirirse bütün olası numaraların SHA-256'sını kısa sürede hesaplayıp
/// özetleri geri çözebilir. HMAC'te gizli anahtar da gerekir; anahtar veritabanında olmadığı için
/// sızan özetler tek başına işe yaramaz.
/// Neden PBKDF2 gibi tuzlu, yavaş bir hash değil? Tuz her kayıtta farklı olur ve girişte TC ile
/// kullanıcıyı ARAYAMAYIZ; aynı TC'nin hep aynı özeti vermesi gerekiyor.
/// </summary>
public class NationalIdProtector : INationalIdProtector
{
    private readonly byte[] _key;

    public NationalIdProtector(IOptions<NationalIdOptions> options) =>
        _key = Encoding.UTF8.GetBytes(options.Value.NationalIdKey);

    public string Hash(string nationalId) =>
        Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(nationalId.Trim())));
}
