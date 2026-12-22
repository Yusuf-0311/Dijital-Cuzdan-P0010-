using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SecureWallet.Api.Data;
using SecureWallet.Api.Dtos;
using SecureWallet.Api.Models;
using SecureWallet.Api.Services;
using SecureWallet.Api.Tests.Infrastructure;

namespace SecureWallet.Api.Tests.Integration;

[Collection(PostgresCollection.Name)]
public class AuthServiceTests
{
    private readonly PostgresFixture _fx;

    public AuthServiceTests(PostgresFixture fx) => _fx = fx;

    private static AuthService CreateService(AppDbContext db) => AuthTestData.CreateAuthService(db);

    private static RegisterRequest NewRequest(string password = "Sifre1234")
    {
        var name = "k" + Guid.NewGuid().ToString("N")[..10];
        return AuthTestData.NewRegisterRequest(password, $"{name}@test.local");
    }

    [Fact]
    public async Task Register_CreatesUserAndZeroBalanceWallet()
    {
        var request = NewRequest();
        request.Email = request.Email.ToUpperInvariant(); // büyük harfle gönder

        await using var db = _fx.CreateDbContext();
        var result = await CreateService(db).RegisterAsync(request);

        Assert.True(result.Success, result.Message);
        Assert.Equal(request.Email.ToLowerInvariant(), result.Data!.Email); // küçük harfe çevrildi

        await using var check = _fx.CreateDbContext();
        var wallet = await check.Wallets.SingleAsync(w => w.UserId == result.Data.Id);
        Assert.Equal(result.Data.WalletId, wallet.Id);
        Assert.Equal(0m, wallet.Balance);
    }

    [Fact]
    public async Task Register_StoresHashedPassword_NotPlainText()
    {
        var request = NewRequest(password: "GizliSifre99");

        await using var db = _fx.CreateDbContext();
        var result = await CreateService(db).RegisterAsync(request);

        await using var check = _fx.CreateDbContext();
        var user = await check.Users.SingleAsync(u => u.Id == result.Data!.Id);

        Assert.DoesNotContain("GizliSifre99", user.PasswordHash);
        Assert.Equal(PasswordVerificationResult.Success,
            new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, "GizliSifre99"));
    }

    [Fact]
    public async Task Register_SamePasswordForTwoUsers_ProducesDifferentHashes()
    {
        await using var db = _fx.CreateDbContext();
        var service = CreateService(db);
        var a = await service.RegisterAsync(NewRequest("AyniSifre1"));
        var b = await service.RegisterAsync(NewRequest("AyniSifre1"));

        await using var check = _fx.CreateDbContext();
        var hashA = (await check.Users.SingleAsync(u => u.Id == a.Data!.Id)).PasswordHash;
        var hashB = (await check.Users.SingleAsync(u => u.Id == b.Data!.Id)).PasswordHash;

        Assert.NotEqual(hashA, hashB); // her kullanıcıya ayrı salt
    }

    [Fact]
    public async Task Register_DuplicateEmail_InDifferentCase_IsRejected()
    {
        var first = NewRequest();
        await using (var db = _fx.CreateDbContext())
            Assert.True((await CreateService(db).RegisterAsync(first)).Success);

        var second = NewRequest();
        second.Email = first.Email.ToUpperInvariant();

        await using var db2 = _fx.CreateDbContext();
        var result = await CreateService(db2).RegisterAsync(second);

        Assert.False(result.Success);
        Assert.Equal(ErrorCode.Duplicate, result.Error);
    }

    [Fact]
    public async Task Register_SameNationalId_OrSamePhone_IsRejected_AndCreatesNothing()
    {
        var first = NewRequest();
        await using (var db = _fx.CreateDbContext())
            Assert.True((await CreateService(db).RegisterAsync(first)).Success);

        var sameNationalId = NewRequest();
        sameNationalId.NationalId = first.NationalId;
        var samePhone = NewRequest();
        samePhone.Phone = "+90 " + first.Phone; // farklı yazılmış aynı numara

        foreach (var request in new[] { sameNationalId, samePhone })
        {
            await using var db = _fx.CreateDbContext();
            var result = await CreateService(db).RegisterAsync(request);

            Assert.Equal(ErrorCode.Duplicate, result.Error);
            await using var check = _fx.CreateDbContext();
            Assert.False(await check.Users.AnyAsync(u => u.Email == request.Email)); // yarım kayıt kalmadı
        }
    }

    [Fact]
    public async Task Register_StoresOnlyNationalIdHashAndLastTwoDigits_AndNormalizesPhoneAndNames()
    {
        var request = NewRequest();
        var p = request.Phone;
        request.Phone = $"0{p[..3]} {p[3..6]} {p[6..8]} {p[8..]}"; // "0532 123 45 67"
        request.FirstName = "  Ali   Rıza ";
        request.LastName = "Öztürk";

        await using var db = _fx.CreateDbContext();
        var result = await CreateService(db).RegisterAsync(request);
        Assert.True(result.Success, result.Message);
        Assert.Equal("Ali Rıza Öztürk", result.Data!.FullName);

        await using var check = _fx.CreateDbContext();
        var user = await check.Users.SingleAsync(u => u.Id == result.Data.Id);

        Assert.Equal(AuthTestData.NationalIds.Hash(request.NationalId), user.NationalIdHash);
        Assert.NotEqual(request.NationalId, user.NationalIdHash);
        Assert.Equal(64, user.NationalIdHash!.Length);
        Assert.Equal(request.NationalId[^2..], user.NationalIdLast2);
        Assert.Equal(p, user.Phone);
        Assert.Equal(request.BirthDate, user.BirthDate);

        // TC'nin tamamı hiçbir sütunda ve denetim kaydında geçmez.
        var auditDetails = await check.AuditLogs.Where(a => a.UserId == user.Id).Select(a => a.Details).ToListAsync();
        Assert.DoesNotContain(auditDetails, d => d != null && d.Contains(request.NationalId));
    }

    [Theory]
    [InlineData("10000000147")] // kontrol hanesi yanlış
    [InlineData("00000000146")] // 0 ile başlıyor
    [InlineData("1000000014")]  // 10 hane
    public async Task Register_InvalidNationalId_IsRejected(string nationalId)
    {
        var request = NewRequest();
        request.NationalId = nationalId;

        await using var db = _fx.CreateDbContext();
        var result = await CreateService(db).RegisterAsync(request);

        Assert.Equal(ErrorCode.Validation, result.Error);
    }

    [Theory]
    [InlineData("4321234567")]   // 5 ile başlamıyor (sabit hat)
    [InlineData("532123456")]    // eksik hane
    [InlineData("532-ABC-4567")] // harf
    public async Task Register_InvalidPhone_IsRejected(string phone)
    {
        var request = NewRequest();
        request.Phone = phone;

        await using var db = _fx.CreateDbContext();
        Assert.Equal(ErrorCode.Validation, (await CreateService(db).RegisterAsync(request)).Error);
    }

    [Fact]
    public async Task Register_Under18_OrWithoutBirthDate_IsRejected()
    {
        var minor = NewRequest();
        minor.BirthDate = AgeRule.TodayInTurkey().AddYears(-17);
        var noBirthDate = NewRequest();
        noBirthDate.BirthDate = null;

        foreach (var request in new[] { minor, noBirthDate })
        {
            await using var db = _fx.CreateDbContext();
            var result = await CreateService(db).RegisterAsync(request);
            Assert.Equal(ErrorCode.Validation, result.Error);
            Assert.Contains("18", result.Message);
        }
    }
}
