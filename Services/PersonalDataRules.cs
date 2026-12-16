namespace SecureWallet.Api.Services;

/// <summary>TC kimlik numarası kuralları.</summary>
internal static class NationalId
{
    /// <summary>
    /// TC kimlik no algoritması: 11 hane ve ilk hane 0 olamaz.
    /// 10. hane = ((1, 3, 5, 7, 9. hanelerin toplamı) × 7 − (2, 4, 6, 8. hanelerin toplamı)) mod 10
    /// 11. hane = ilk 10 hanenin toplamı mod 10
    /// Bu kontrol, yanlış yazılmış veya uydurulmuş numaraların büyük kısmını kayıtta yakalar.
    /// </summary>
    public static bool IsValid(string? value)
    {
        if (value is null || !LooksLikeNationalId(value) || value[0] == '0')
            return false;

        var d = value.Select(c => c - '0').ToArray();
        var oddSum = d[0] + d[2] + d[4] + d[6] + d[8];
        var evenSum = d[1] + d[3] + d[5] + d[7];
        var tenth = ((oddSum * 7 - evenSum) % 10 + 10) % 10; // C#'ta % negatif sonuç verebilir
        var eleventh = d.Take(10).Sum() % 10;

        return d[9] == tenth && d[10] == eleventh;
    }

    /// <summary>11 haneli bir sayı mı? Girişte kutuya yazılanın TC mi e-posta mı olduğunu ayırmak için.</summary>
    public static bool LooksLikeNationalId(string value) =>
        value.Length == 11 && value.All(char.IsAsciiDigit);

    /// <summary>"12345678934" → "*********34". Ekranda ve loglarda TC'nin tamamı hiç görünmez.</summary>
    public static string Mask(string last2) => new string('*', 9) + last2;
}

/// <summary>Cep telefonu numarası kuralları.</summary>
internal static class PhoneNumber
{
    /// <summary>
    /// "0532 123 45 67", "+90 532 123 45 67", "905321234567" gibi yazımları "5321234567" biçimine çevirir.
    /// Türkiye cep telefonu değilse null döner. Hep aynı biçimde saklandığı için aramada ve
    /// "bu numara zaten kayıtlı" kontrolünde yazım farkı sorun olmaz.
    /// </summary>
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var digits = new string(value.Where(c => !char.IsWhiteSpace(c) && c is not ('-' or '(' or ')' or '+')).ToArray());
        if (!digits.All(char.IsAsciiDigit))
            return null;

        if (digits.Length == 12 && digits.StartsWith("90", StringComparison.Ordinal))
            digits = digits[2..];
        else if (digits.Length == 11 && digits[0] == '0')
            digits = digits[1..];

        return digits.Length == 10 && digits[0] == '5' ? digits : null;
    }

    /// <summary>"5321234567" → "5** *** ** 67".</summary>
    public static string Mask(string phone) => $"{phone[0]}** *** ** {phone[^2..]}";
}

/// <summary>Yaş kuralı: kayıt için 18 yaşından büyük olmak gerekir.</summary>
internal static class AgeRule
{
    public const int MinimumAge = 18;
    private static readonly DateOnly Earliest = new(1900, 1, 1);

    /// <summary>Doğum tarihi geçerli mi (1900 sonrası, gelecekte değil) ve kişi bugün en az 18 yaşında mı?</summary>
    public static bool IsAdult(DateOnly birthDate, DateOnly today) =>
        birthDate >= Earliest && birthDate <= today.AddYears(-MinimumAge);

    /// <summary>Bugünün tarihi Türkiye saatine göre (UTC'de saat 21:00'den sonra Türkiye'de ertesi gündür).</summary>
    public static DateOnly TodayInTurkey() => DateOnly.FromDateTime(TurkeyTime.FromUtc(DateTime.UtcNow));
}
