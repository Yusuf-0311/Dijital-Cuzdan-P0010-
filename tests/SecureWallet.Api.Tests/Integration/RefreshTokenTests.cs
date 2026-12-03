using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SecureWallet.Api.Controllers;
using SecureWallet.Api.Dtos;
using SecureWallet.Api.Services;
using SecureWallet.Api.Tests.Infrastructure;

namespace SecureWallet.Api.Tests.Integration;

[Collection(PostgresCollection.Name)]
public class RefreshTokenTests
{
    private const string Password = "Sifre1234";
    private readonly PostgresFixture _fx;

    public RefreshTokenTests(PostgresFixture fx) => _fx = fx;

    [Fact]
    public async Task Login_ReturnsRefreshToken_StoredOnlyAsHash()
    {
        var (_, email) = await RegisterAsync();

        var login = await LoginAsync(email);

        Assert.False(string.IsNullOrWhiteSpace(login.RefreshToken));
        Assert.True(login.RefreshTokenExpiresAt > DateTime.UtcNow.AddDays(6));

        var hash = Hash(login.RefreshToken);
        await using var db = _fx.CreateDbContext();
        Assert.False(await db.RefreshTokens.AnyAsync(r => r.TokenHash == login.RefreshToken)); // düz hali yok
        Assert.True(await db.RefreshTokens.AnyAsync(r => r.TokenHash == hash)); // özeti var
    }

    [Fact]
    public async Task Refresh_ReturnsNewTokens_AndOldRefreshTokenIsRevoked()
    {
        var (userId, email) = await RegisterAsync();
        var login = await LoginAsync(email);

        var refreshed = await RefreshAsync(login.RefreshToken);

        Assert.True(refreshed.Success, refreshed.Message);
        Assert.Equal(userId, refreshed.Data!.UserId);
        Assert.NotEqual(login.RefreshToken, refreshed.Data.RefreshToken); // rotation: her seferinde yeni bilet
        Assert.False(string.IsNullOrWhiteSpace(refreshed.Data.AccessToken));

        var oldHash = Hash(login.RefreshToken);
        await using var db = _fx.CreateDbContext();
        var old = await db.RefreshTokens.SingleAsync(r => r.TokenHash == oldHash);
        Assert.NotNull(old.RevokedAt);
        Assert.Equal(Hash(refreshed.Data.RefreshToken), old.ReplacedByTokenHash); // hangi biletten türediği izlenebilir
    }

    [Fact]
    public async Task ReusingRevokedToken_RevokesAllTokensOfUser()
    {
        var (_, email) = await RegisterAsync();
        var login = await LoginAsync(email);
        var refreshed = await RefreshAsync(login.RefreshToken);
        Assert.True(refreshed.Success, refreshed.Message);

        // Eski bilet tekrar geldi: çalınmış sayılır.
        var reuse = await RefreshAsync(login.RefreshToken);
        Assert.Equal(ErrorCode.InvalidCredentials, reuse.Error);

        // Gerçek kullanıcının elindeki YENİ bilet de artık geçersiz: herkes yeniden giriş yapmalı.
        var newest = await RefreshAsync(refreshed.Data!.RefreshToken);
        Assert.Equal(ErrorCode.InvalidCredentials, newest.Error);

        await using var db = _fx.CreateDbContext();
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "Refresh Token Tekrar Kullanıldı"));
    }

    [Fact]
    public async Task ExpiredToken_IsRejected()
    {
        var (_, email) = await RegisterAsync();
        var login = await LoginAsync(email);

        // 7 gün beklemek yerine süresinin dolduğu durumu veritabanında kuruyoruz.
        var hash = Hash(login.RefreshToken);
        await using (var db = _fx.CreateDbContext())
        {
            await db.RefreshTokens.Where(r => r.TokenHash == hash)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.ExpiresAt, DateTime.UtcNow.AddMinutes(-1)));
        }

        var result = await RefreshAsync(login.RefreshToken);

        Assert.Equal(ErrorCode.InvalidCredentials, result.Error);
    }

    [Fact]
    public async Task UnknownToken_IsRejected()
    {
        var result = await RefreshAsync("boyle-bir-bilet-yok");

        Assert.Equal(ErrorCode.InvalidCredentials, result.Error);
    }

    [Fact]
    public async Task ChangePassword_RevokesAllRefreshTokens()
    {
        var (userId, email) = await RegisterAsync();
        var first = await LoginAsync(email);  // ör. telefon
        var second = await LoginAsync(email); // ör. bilgisayar

        await using (var db = _fx.CreateDbContext())
        {
            var change = await AuthTestData.CreateAuthService(db).ChangePasswordAsync(
                userId, new ChangePasswordRequest { CurrentPassword = Password, NewPassword = "YeniSifre2" });
            Assert.True(change.Success, change.Message);
        }

        Assert.Equal(ErrorCode.InvalidCredentials, (await RefreshAsync(first.RefreshToken)).Error);
        Assert.Equal(ErrorCode.InvalidCredentials, (await RefreshAsync(second.RefreshToken)).Error);
    }

    [Fact]
    public async Task Logout_RevokesAllRefreshTokens_OfThatUserOnly()
    {
        var (userId, email) = await RegisterAsync();
        var (_, otherEmail) = await RegisterAsync();
        var mine = await LoginAsync(email);
        var others = await LoginAsync(otherEmail);

        await using (var db = _fx.CreateDbContext())
        {
            var logout = await AuthTestData.CreateAuthService(db).LogoutAsync(userId);
            Assert.True(logout.Success);
        }

        Assert.Equal(ErrorCode.InvalidCredentials, (await RefreshAsync(mine.RefreshToken)).Error);
        Assert.True((await RefreshAsync(others.RefreshToken)).Success); // başka kullanıcının oturumu etkilenmez
    }

    [Fact]
    public async Task Controller_Refresh_Success_Returns200_InvalidToken_Returns401()
    {
        var (_, email) = await RegisterAsync();
        var login = await LoginAsync(email);

        await using var db = _fx.CreateDbContext();
        var controller = new AuthController(AuthTestData.CreateAuthService(db)).WithUser(null); // token gerekmez

        var ok = await controller.Refresh(new RefreshRequest { RefreshToken = login.RefreshToken }, CancellationToken.None);
        ControllerTestHelper.OkValue<LoginResponse>(ok);

        var reused = await controller.Refresh(new RefreshRequest { RefreshToken = login.RefreshToken }, CancellationToken.None);
        ControllerTestHelper.Problem(reused, StatusCodes.Status401Unauthorized);
    }

    [Fact]
    public async Task Controller_Logout_Returns204_WithoutUser_Returns401()
    {
        var (userId, _) = await RegisterAsync();

        await using var db = _fx.CreateDbContext();
        var service = AuthTestData.CreateAuthService(db);

        Assert.IsType<NoContentResult>(await new AuthController(service).WithUser(userId).Logout(CancellationToken.None));
        Assert.IsType<UnauthorizedResult>(await new AuthController(service).WithUser(null).Logout(CancellationToken.None));
    }

    private static string Hash(string token) =>
        new TokenService(Options.Create(AuthTestData.Jwt)).HashRefreshToken(token);

    private async Task<ServiceResult<LoginResponse>> RefreshAsync(string refreshToken)
    {
        await using var db = _fx.CreateDbContext();
        return await AuthTestData.CreateAuthService(db)
            .RefreshAsync(new RefreshRequest { RefreshToken = refreshToken });
    }

    private async Task<LoginResponse> LoginAsync(string email)
    {
        await using var db = _fx.CreateDbContext();
        var result = await AuthTestData.CreateAuthService(db)
            .LoginAsync(new LoginRequest { Email = email, Password = Password });
        Assert.True(result.Success, result.Message);
        return result.Data!;
    }

    private async Task<(int UserId, string Email)> RegisterAsync()
    {
        var id = Guid.NewGuid().ToString("N")[..12];
        var email = $"yenile_{id}@ornek.com";

        await using var db = _fx.CreateDbContext();
        var result = await AuthTestData.CreateAuthService(db)
            .RegisterAsync(new RegisterRequest { Username = $"yenile_{id}", Email = email, Password = Password });
        Assert.True(result.Success, result.Message);

        return (result.Data!.Id, email);
    }
}
