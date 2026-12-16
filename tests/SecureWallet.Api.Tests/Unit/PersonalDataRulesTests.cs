using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SecureWallet.Api.Extensions;
using SecureWallet.Api.Services;
using SecureWallet.Api.Tests.Infrastructure;

namespace SecureWallet.Api.Tests.Unit;

/// <summary>TC kimlik no, telefon, yaş ve ad maskeleme kuralları.</summary>
public class PersonalDataRulesTests
{
    [Theory]
    [InlineData("10000000146", true)]
    [InlineData("10000000147", false)] // 11. hane yanlış
    [InlineData("10000000136", false)] // 10. hane yanlış
    [InlineData("00000000146", false)] // 0 ile başlıyor
    [InlineData("1000000014", false)]  // 10 hane
    [InlineData("1000000014a", false)] // harf
    [InlineData("", false)]
    [InlineData(null, false)]
    public void NationalId_Algorithm(string? value, bool expected)
    {
        Assert.Equal(expected, NationalId.IsValid(value));
    }

    [Fact]
    public void TestGenerator_AlwaysProducesValidNationalIds()
    {
        for (var i = 0; i < 1000; i++)
            Assert.True(NationalId.IsValid(AuthTestData.NewNationalId()));
    }

    [Theory]
    [InlineData("12345678901", true)]
    [InlineData("ali@x.com", false)]
    [InlineData("1234567890", false)]
    public void LooksLikeNationalId_SeparatesNationalIdFromEmail(string value, bool expected)
    {
        Assert.Equal(expected, NationalId.LooksLikeNationalId(value));
    }

    [Fact]
    public void NationalId_Mask_ShowsOnlyLastTwoDigits()
    {
        Assert.Equal("*********46", NationalId.Mask("46"));
    }

    [Theory]
    [InlineData("5321234567", "5321234567")]
    [InlineData("05321234567", "5321234567")]
    [InlineData("+90 532 123 45 67", "5321234567")]
    [InlineData("905321234567", "5321234567")]
    [InlineData("0 (532) 123-45-67", "5321234567")]
    [InlineData("4321234567", null)]  // cep telefonu değil
    [InlineData("532123456", null)]   // eksik
    [InlineData("53212345678", null)] // fazla
    [InlineData("532ABC4567", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Phone_IsNormalized(string? input, string? expected)
    {
        Assert.Equal(expected, PhoneNumber.Normalize(input));
    }

    [Fact]
    public void Phone_Mask_ShowsFirstAndLastTwoDigits()
    {
        Assert.Equal("5** *** ** 67", PhoneNumber.Mask("5321234567"));
    }

    [Fact]
    public void Age_MustBeAtLeast18_OnThatDay()
    {
        var today = new DateOnly(2026, 12, 16);

        Assert.True(AgeRule.IsAdult(new DateOnly(2008, 12, 16), today));   // bugün 18 oldu
        Assert.False(AgeRule.IsAdult(new DateOnly(2008, 12, 17), today));  // yarın 18 olacak
        Assert.False(AgeRule.IsAdult(new DateOnly(2030, 1, 1), today));    // gelecek
        Assert.False(AgeRule.IsAdult(new DateOnly(1899, 12, 31), today));  // gerçek dışı
    }

    [Theory]
    [InlineData("yusuf", "yu***")]
    [InlineData("Yusuf Bıyıklı", "Yu*** Bı***")]
    [InlineData("Ali  Rıza Öz", "Al*** Rı*** Ö***")]
    [InlineData("", "***")]
    public void NameMasker_MasksEveryWord(string name, string expected)
    {
        Assert.Equal(expected, NameMasker.Mask(name));
    }

    [Fact]
    public void NationalIdHash_IsDeterministic_KeyDependent_AndNotPlainSha256()
    {
        var a = AuthTestData.NationalIds;
        var b = new NationalIdProtector(Options.Create(new NationalIdOptions { NationalIdKey = new string('x', 48) }));
        const string id = "10000000146";

        Assert.Equal(a.Hash(id), a.Hash(" " + id + " "));                // aynı TC, aynı özet: aranabilir
        Assert.NotEqual(a.Hash(id), b.Hash(id));                           // anahtar olmadan aynı özet üretilemez
        Assert.NotEqual(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id))), a.Hash(id));
        Assert.DoesNotContain(id, a.Hash(id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("kisa-anahtar")]
    public void MissingOrShortNationalIdKey_StopsTheApplication(string? key)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Security:NationalIdKey"] = key })
            .Build();

        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddNationalIdProtection(configuration));
    }

    [Fact]
    public void ValidNationalIdKey_IsRegistered()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Security:NationalIdKey"] = new string('n', 48) })
            .Build();
        var services = new ServiceCollection();
        services.AddNationalIdProtection(configuration);
        services.AddSingleton<INationalIdProtector, NationalIdProtector>();

        using var provider = services.BuildServiceProvider();
        Assert.Equal(AuthTestData.NationalIds.Hash("10000000146"), provider.GetRequiredService<INationalIdProtector>().Hash("10000000146"));
    }
}
