using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using SecureWallet.Api.Data;
using SecureWallet.Api.Dtos;
using SecureWallet.Api.Models;
using SecureWallet.Api.Services;

namespace SecureWallet.Api.Tests.Infrastructure;

public static class AuthTestData
{
    public static readonly JwtOptions Jwt = new()
    {
        Issuer = "SecureWallet",
        Audience = "SecureWallet.Client",
        Key = new string('k', 48),
        ExpiryMinutes = 15
    };

    public static readonly NationalIdProtector NationalIds =
        new(Options.Create(new NationalIdOptions { NationalIdKey = new string('n', 48) }));

    public static AuthService CreateAuthService(AppDbContext db) =>
        new(db,
            TestData.CreateWalletService(db),
            new PasswordHasher<User>(),
            new TokenService(Options.Create(Jwt)),
            new AuditService(db, new HttpContextAccessor()),
            NationalIds);

    /// <summary>TC algoritmasına uyan rastgele bir kimlik numarası üretir (testler birbirini etkilemesin diye).</summary>
    public static string NewNationalId()
    {
        var d = new int[11];
        d[0] = Random.Shared.Next(1, 10); // ilk hane 0 olamaz
        for (var i = 1; i < 9; i++)
            d[i] = Random.Shared.Next(10);

        var oddSum = d[0] + d[2] + d[4] + d[6] + d[8];
        var evenSum = d[1] + d[3] + d[5] + d[7];
        d[9] = ((oddSum * 7 - evenSum) % 10 + 10) % 10;
        d[10] = d.Take(10).Sum() % 10;
        return string.Concat(d);
    }

    /// <summary>Rastgele bir cep telefonu ("5XXXXXXXXX").</summary>
    public static string NewPhone() => "5" + Random.Shared.NextInt64(0, 1_000_000_000).ToString("D9");

    /// <summary>Bütün alanları geçerli, benzersiz bir kayıt isteği.</summary>
    public static RegisterRequest NewRegisterRequest(string password = "Sifre1234", string? email = null) => new()
    {
        FirstName = "Test",
        LastName = "Kullanıcı",
        NationalId = NewNationalId(),
        BirthDate = new DateOnly(1995, 5, 17),
        Phone = NewPhone(),
        Email = email ?? $"k{Guid.NewGuid():N}@test.local",
        Password = password
    };
}
