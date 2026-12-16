using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using SecureWallet.Api.Data;
using SecureWallet.Api.Models;
using SecureWallet.Api.Services;

namespace SecureWallet.Api.Tests.Infrastructure;

public sealed record TestUser(int UserId, int WalletId, string FullName, string Email, string Phone);

/// <summary>Testler için kullanıcı/cüzdan oluşturma ve servis kurma yardımcıları.</summary>
public static class TestData
{
    /// <summary>Benzersiz isimli kullanıcı + istenen bakiyeli cüzdan oluşturur (testler birbirini etkilemez).</summary>
    public static async Task<TestUser> CreateUserWithWalletAsync(
        PostgresFixture fx, decimal balance = 0m, string currency = "TRY")
    {
        var user = await CreateUserAsync(fx);

        await using var db = fx.CreateDbContext();
        var wallet = new Wallet { UserId = user.Id, Balance = balance, Currency = currency };
        db.Wallets.Add(wallet);
        await db.SaveChangesAsync();

        return new TestUser(user.Id, wallet.Id, user.FullName, user.Email, user.Phone!);
    }

    public static async Task<User> CreateUserAsync(PostgresFixture fx)
    {
        await using var db = fx.CreateDbContext();
        var name = "u" + Guid.NewGuid().ToString("N")[..12];
        var user = new User
        {
            FirstName = name,
            LastName = "Test",
            Email = $"{name}@test.local",
            Phone = AuthTestData.NewPhone(),
            PasswordHash = "test-hash"
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    public static async Task<decimal> GetBalanceAsync(PostgresFixture fx, int walletId)
    {
        await using var db = fx.CreateDbContext();
        return (await db.Wallets.FindAsync(walletId))!.Balance;
    }

    private static AuditService Audit(AppDbContext db) => new(db, new HttpContextAccessor());

    private static IOptions<WalletLimitOptions> Limits(decimal? dailyLimit) =>
        Options.Create(new WalletLimitOptions
        {
            DailyOutgoingLimit = dailyLimit ?? WalletLimitOptions.DefaultDailyOutgoingLimit
        });

    /// <summary>Test için cüzdan servisi kurar.</summary>
    /// <param name="db">Testin veritabanı bağlantısı.</param>
    /// <param name="dailyLimit">Günlük çıkış limiti; verilmezse varsayılan (100.000).</param>
    public static WalletService CreateWalletService(AppDbContext db, decimal? dailyLimit = null) =>
        new(db, Audit(db), Limits(dailyLimit));

    /// <summary>Test için transfer servisi kurar.</summary>
    /// <param name="db">Testin veritabanı bağlantısı.</param>
    /// <param name="dailyLimit">Günlük çıkış limiti; verilmezse varsayılan (100.000).</param>
    public static TransferService CreateTransferService(AppDbContext db, decimal? dailyLimit = null) =>
        new(db, Audit(db), Limits(dailyLimit));

    public static PaymentService CreatePaymentService(AppDbContext db) => new(db, Audit(db));

    /// <summary>
    /// Demo kuralına uyan, testler arasında çakışmayan abone no üretir (testler aynı veritabanını paylaşır;
    /// ödenen fatura bir sonraki testi etkilemesin).
    /// Son hane: '1' tek güncel fatura, '2' iki gecikmiş + bir güncel, '3' borç yok, '9' kayıt yok.
    /// </summary>
    /// <param name="lastDigit">Senaryoyu belirleyen son hane.</param>
    /// <param name="length">7 (elektrik/su/doğalgaz/internet), 10 (GSM), 8 (öğrenci no).</param>
    /// <param name="firstDigit">GSM için '5'.</param>
    public static string DemoSubscriberNo(char lastDigit, int length = 7, char firstDigit = '1')
    {
        var middle = new char[length - 2];
        for (var i = 0; i < middle.Length; i++)
            middle[i] = (char)('0' + Random.Shared.Next(10));
        return firstDigit + new string(middle) + lastDigit;
    }
}
