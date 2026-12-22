using Microsoft.EntityFrameworkCore;
using SecureWallet.Api.Models;
using SecureWallet.Api.Tests.Infrastructure;

namespace SecureWallet.Api.Tests.Integration;

/// <summary>
/// Servis katmanı atlansa bile veritabanının hatalı veriyi reddettiğini doğrular
/// (savunma derinliği: CHECK kısıtları ve unique index'ler).
/// </summary>
[Collection(PostgresCollection.Name)]
public class DatabaseConstraintTests
{
    private readonly PostgresFixture _fx;

    public DatabaseConstraintTests(PostgresFixture fx) => _fx = fx;

    [Fact]
    public async Task NegativeBalance_IsRejectedByDatabase()
    {
        var user = await TestData.CreateUserWithWalletAsync(_fx, balance: 10m);

        await using var db = _fx.CreateDbContext();
        var wallet = await db.Wallets.SingleAsync(w => w.Id == user.WalletId);
        wallet.Balance = -1m;

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task NonPositiveAmount_IsRejectedByDatabase()
    {
        var user = await TestData.CreateUserWithWalletAsync(_fx);

        await using var db = _fx.CreateDbContext();
        db.Transactions.Add(NewTransaction(TransactionType.Deposit, receiverWalletId: user.WalletId, amount: 0m));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task TransferWithoutReceiver_IsRejectedByDatabase()
    {
        var user = await TestData.CreateUserWithWalletAsync(_fx);

        await using var db = _fx.CreateDbContext();
        db.Transactions.Add(NewTransaction(TransactionType.Transfer, senderWalletId: user.WalletId));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task PaymentWithoutBiller_IsRejectedByDatabase()
    {
        var user = await TestData.CreateUserWithWalletAsync(_fx);

        await using var db = _fx.CreateDbContext();
        db.Transactions.Add(NewTransaction(TransactionType.Payment, senderWalletId: user.WalletId));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task DuplicateEmail_IsRejectedByDatabase()
    {
        var existing = await TestData.CreateUserAsync(_fx);

        await using var db = _fx.CreateDbContext();
        db.Users.Add(new User { FirstName = "Baska", LastName = "Kisi", Email = existing.Email, PasswordHash = "x" });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task DuplicatePhone_And_DuplicateNationalIdHash_AreRejectedByDatabase()
    {
        var existing = await TestData.CreateUserAsync(_fx);
        var hash = AuthTestData.NationalIds.Hash(AuthTestData.NewNationalId());

        await using (var db = _fx.CreateDbContext())
        {
            db.Users.Add(new User { FirstName = "A", LastName = "B", Email = $"{Guid.NewGuid():N}@x.local", Phone = existing.Phone, PasswordHash = "x" });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        await using (var db = _fx.CreateDbContext())
        {
            db.Users.Add(new User { FirstName = "A", LastName = "B", Email = $"{Guid.NewGuid():N}@x.local", NationalIdHash = hash, PasswordHash = "x" });
            await db.SaveChangesAsync();
        }

        await using var db2 = _fx.CreateDbContext();
        db2.Users.Add(new User { FirstName = "C", LastName = "D", Email = $"{Guid.NewGuid():N}@x.local", NationalIdHash = hash, PasswordHash = "x" });
        await Assert.ThrowsAsync<DbUpdateException>(() => db2.SaveChangesAsync());
    }

    [Fact]
    public async Task UsersWithoutNationalIdOrPhone_DoNotConflict()
    {
        // Eski (TC'siz, telefonsuz) hesaplar: unique index NULL'ları birbirinden farklı sayar.
        await using var db = _fx.CreateDbContext();
        db.Users.Add(new User { FirstName = "Eski", LastName = "Bir", Email = $"{Guid.NewGuid():N}@x.local", PasswordHash = "x" });
        db.Users.Add(new User { FirstName = "Eski", LastName = "Iki", Email = $"{Guid.NewGuid():N}@x.local", PasswordHash = "x" });

        var savedCount = await db.SaveChangesAsync();

        Assert.Equal(2, savedCount); // ikisi de kaydedildi, unique index hata vermedi
    }

    private static Transaction NewTransaction(
        TransactionType type, int? senderWalletId = null, int? receiverWalletId = null, decimal amount = 10m) => new()
    {
        ReferenceNo = "TST" + Guid.NewGuid().ToString("N")[..16].ToUpperInvariant(),
        Type = type,
        Status = TransactionStatus.Completed,
        SenderWalletId = senderWalletId,
        ReceiverWalletId = receiverWalletId,
        Amount = amount,
        Currency = "TRY"
    };
}
