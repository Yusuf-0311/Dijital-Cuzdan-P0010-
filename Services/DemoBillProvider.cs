using System.Text;
using SecureWallet.Api.Models;

namespace SecureWallet.Api.Services;

/// <summary>Kurumun sisteminde kayıtlı bir fatura.</summary>
/// <param name="Id">Dönem, yyyyMM (örn. 202610).</param>
internal sealed record DemoBill(int Id, DateOnly Period, string Description, decimal Amount, DateOnly DueDate);

/// <summary>Kurumun sisteminde kayıtlı abone: adı ve dönem faturaları (ödenmiş olanlar dahil).</summary>
internal sealed record DemoAccount(string HolderName, IReadOnlyList<DemoBill> Bills);

/// <summary>
/// Kurumların fatura sistemini taklit eder (DEMO VERİSİ). Gerçek bir uygulamada bu bilgi
/// kurumun kendi servisinden sorgulanırdı; cüzdan sadece hangi faturaların ödendiğini tutar.
///
/// Kural (README'deki "Demo verisi" tablosu):
///   - Abone no biçimi kategoriye göre: elektrik/su/doğalgaz/internet 7 hane,
///     GSM 5 ile başlayan 10 hane, üniversite 8 hane öğrenci no.
///   - Son hane 1 → 1 güncel fatura, 2 → 2 gecikmiş + 1 güncel fatura, 3 → borç yok,
///     diğerleri → kayıt yok.
///   - Fatura dönemi bir önceki aydır, son ödeme tarihi dönemden sonraki ayın 26'sıdır.
///   - Tutarlar ve abone adı, kurum + abone no + dönemden hesaplanır: her sorguda aynı çıkar.
/// </summary>
internal static class DemoBillProvider
{
    private const int DueDay = 26;

    // Ay adları elle yazıldı: Docker imajında kültür verisi yoksa (invariant mod) "November" çıkmasın.
    private static readonly string[] MonthNames =
    {
        "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran",
        "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"
    };

    private static readonly string[] Holders =
    {
        "Ayşe Yılmaz", "Mehmet Kaya", "Zeynep Demir", "Mustafa Çelik", "Elif Şahin",
        "Ahmet Yıldız", "Fatma Aydın", "Emre Öztürk", "Merve Arslan", "Burak Doğan"
    };

    /// <summary>Abone no kategorinin biçimine uyuyorsa null, uymuyorsa hata mesajı döndürür.</summary>
    public static string? ValidateFormat(BillerCategory category, string subscriberNo)
    {
        var digitsOnly = subscriberNo.Length > 0 && subscriberNo.All(char.IsAsciiDigit);

        return category switch
        {
            BillerCategory.MobilePhone when !(digitsOnly && subscriberNo.Length == 10 && subscriberNo[0] == '5')
                => "Telefon numarası 5 ile başlayan 10 haneli olmalıdır (örn. 5321000001).",
            BillerCategory.Education when !(digitsOnly && subscriberNo.Length == 8)
                => "Öğrenci numarası 8 haneli olmalıdır (örn. 20231001).",
            BillerCategory.MobilePhone or BillerCategory.Education
                => null,
            _ when !(digitsOnly && subscriberNo.Length == 7)
                => "Abone numarası 7 haneli olmalıdır (örn. 1000001).",
            _ => null
        };
    }

    /// <summary>Abone kaydı yoksa null döner. Biçim önceden <see cref="ValidateFormat"/> ile kontrol edilmelidir.</summary>
    public static DemoAccount? Find(Biller biller, string subscriberNo, DateOnly today)
    {
        int[]? monthsAgo = subscriberNo[^1] switch
        {
            '1' => new[] { 1 },
            '2' => new[] { 3, 2, 1 },
            '3' => Array.Empty<int>(),
            _ => null
        };
        if (monthsAgo is null)
            return null;

        var thisMonth = new DateOnly(today.Year, today.Month, 1);
        var bills = monthsAgo
            .Select(ago => CreateBill(biller, subscriberNo, thisMonth.AddMonths(-ago)))
            .ToList();

        var holder = Holders[Hash($"{biller.Id}:{subscriberNo}") % (uint)Holders.Length];
        return new DemoAccount(holder, bills);
    }

    /// <summary>"Ayşe Yılmaz" → "Ay*** Yı***". Sorgu ekranında abone adını tam göstermemek için.</summary>
    public static string MaskHolder(string fullName) =>
        string.Join(' ', fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(NameMasker.Mask));

    private static DemoBill CreateBill(Biller biller, string subscriberNo, DateOnly period)
    {
        var id = period.Year * 100 + period.Month;
        var monthName = MonthNames[period.Month - 1];
        var description = biller.Category == BillerCategory.Education
            ? $"{monthName} {period.Year} öğrenim taksiti"
            : $"{monthName} {period.Year} faturası";

        var due = period.AddMonths(1);
        return new DemoBill(id, period, description, Amount(biller, subscriberNo, id), new DateOnly(due.Year, due.Month, DueDay));
    }

    private static decimal Amount(Biller biller, string subscriberNo, int periodId)
    {
        // İnternet paketi her ay aynı tutardır; diğerleri tüketime göre değişir.
        var key = biller.Category == BillerCategory.Internet
            ? $"{biller.Id}:{subscriberNo}"
            : $"{biller.Id}:{subscriberNo}:{periodId}";
        var h = Hash(key);

        return biller.Category switch
        {
            BillerCategory.Electricity => Range(h, 250m, 1200m),
            BillerCategory.Water => Range(h, 120m, 450m),
            BillerCategory.NaturalGas => Range(h, 400m, 2200m),
            BillerCategory.Internet => 349.90m + (h % 5) * 100m,   // 349,90 – 749,90
            BillerCategory.MobilePhone => Range(h, 180m, 650m),
            BillerCategory.Education => 12_000m + (h % 10_001),    // tam lira, 12.000 – 22.000
            _ => Range(h, 100m, 500m)
        };
    }

    /// <summary>min ile max arasında kuruşlu tutar.</summary>
    private static decimal Range(uint hash, decimal min, decimal max)
    {
        var cents = (uint)((max - min) * 100m);
        return min + (hash % (cents + 1)) / 100m;
    }

    /// <summary>
    /// FNV-1a: her çalıştırmada aynı sonucu verir (string.GetHashCode süreç başına değişir,
    /// o yüzden kullanılmadı).
    /// </summary>
    internal static uint Hash(string value)
    {
        var hash = 2166136261u;
        foreach (var b in Encoding.UTF8.GetBytes(value))
        {
            hash ^= b;
            hash *= 16777619u;
        }
        return hash;
    }
}
