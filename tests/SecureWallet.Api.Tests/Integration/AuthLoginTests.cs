using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using SecureWallet.Api.Controllers;
using SecureWallet.Api.Dtos;
using SecureWallet.Api.Services;
using SecureWallet.Api.Tests.Infrastructure;

namespace SecureWallet.Api.Tests.Integration;

[Collection(PostgresCollection.Name)]
public class AuthLoginTests
{
    private readonly PostgresFixture _fx;

    public AuthLoginTests(PostgresFixture fx) => _fx = fx;

    private async Task<(AuthUserDto User, string Password)> RegisterAsync()
    {
        var name = "k" + Guid.NewGuid().ToString("N")[..10];
        const string password = "Sifre1234";

        await using var db = _fx.CreateDbContext();
        var result = await AuthTestData.CreateAuthService(db).RegisterAsync(
            AuthTestData.NewRegisterRequest(password, $"{name}@test.local"));

        return (result.Data!, password);
    }

    [Fact]
    public async Task Login_WithCorrectPassword_ReturnsTokenForThatUser()
    {
        var (user, password) = await RegisterAsync();

        await using var db = _fx.CreateDbContext();
        var result = await AuthTestData.CreateAuthService(db).LoginAsync(
            new LoginRequest { Identifier = user.Email.ToUpperInvariant(), Password = password }); // e-posta büyük harfle

        Assert.True(result.Success, result.Message);
        Assert.Equal(user.Id, result.Data!.UserId);
        Assert.Equal(user.Id.ToString(), new JsonWebToken(result.Data.AccessToken).Subject);
    }

    [Fact]
    public async Task Login_WrongPassword_And_UnknownEmail_GiveTheSameAnswer()
    {
        var (user, _) = await RegisterAsync();

        await using var db = _fx.CreateDbContext();
        var service = AuthTestData.CreateAuthService(db);

        var wrongPassword = await service.LoginAsync(new LoginRequest { Identifier = user.Email, Password = "Yanlis1234" });
        var unknownEmail = await service.LoginAsync(new LoginRequest { Identifier = "yok@test.local", Password = "Sifre1234" });

        Assert.Equal(ErrorCode.InvalidCredentials, wrongPassword.Error);
        Assert.Equal(ErrorCode.InvalidCredentials, unknownEmail.Error);
        Assert.Equal(wrongPassword.Message, unknownEmail.Message); // hangisinin yanlış olduğu belli olmaz
    }

    [Fact]
    public async Task Login_Failure_IsWrittenToAuditLog()
    {
        var (user, _) = await RegisterAsync();

        await using (var db = _fx.CreateDbContext())
            await AuthTestData.CreateAuthService(db).LoginAsync(new LoginRequest { Identifier = user.Email, Password = "Yanlis1234" });

        await using var check = _fx.CreateDbContext();
        Assert.True(await check.AuditLogs.AnyAsync(a => a.UserId == user.Id && a.Action == "Başarısız Giriş"));
    }

    [Fact]
    public async Task LoginEndpoint_Returns200WithToken_Or401()
    {
        var (user, password) = await RegisterAsync();

        await using var db = _fx.CreateDbContext();
        var controller = new AuthController(AuthTestData.CreateAuthService(db)).WithUser(null);

        var ok = await controller.Login(new LoginRequest { Identifier = user.Email, Password = password }, CancellationToken.None);
        Assert.False(string.IsNullOrEmpty(ControllerTestHelper.OkValue<LoginResponse>(ok).AccessToken));

        var denied = await controller.Login(new LoginRequest { Identifier = user.Email, Password = "Yanlis1234" }, CancellationToken.None);
        ControllerTestHelper.Problem(denied, 401);
    }

    [Fact]
    public async Task Login_WithNationalId_Works_AndAuditNeverContainsFullNationalId()
    {
        var request = AuthTestData.NewRegisterRequest();
        await using (var db = _fx.CreateDbContext())
            Assert.True((await AuthTestData.CreateAuthService(db).RegisterAsync(request)).Success);

        await using (var db = _fx.CreateDbContext())
        {
            var service = AuthTestData.CreateAuthService(db);
            var ok = await service.LoginAsync(new LoginRequest { Identifier = " " + request.NationalId + " ", Password = request.Password });
            Assert.True(ok.Success, ok.Message);
            Assert.Equal("Test Kullanıcı", ok.Data!.FullName);

            var wrong = await service.LoginAsync(new LoginRequest { Identifier = request.NationalId, Password = "Yanlis1234" });
            Assert.Equal(ErrorCode.InvalidCredentials, wrong.Error);
        }

        await using var check = _fx.CreateDbContext();
        var details = await check.AuditLogs.Select(a => a.Details).ToListAsync();
        Assert.DoesNotContain(details, d => d != null && d.Contains(request.NationalId));
        Assert.Contains(details, d => d != null && d.Contains("*********" + request.NationalId[^2..]));
    }

    [Fact]
    public async Task Login_WithUnknownNationalId_GivesSameAnswerAsWrongPassword()
    {
        var (user, _) = await RegisterAsync();

        await using var db = _fx.CreateDbContext();
        var service = AuthTestData.CreateAuthService(db);

        var unknownId = await service.LoginAsync(new LoginRequest { Identifier = AuthTestData.NewNationalId(), Password = "Sifre1234" });
        var wrongPassword = await service.LoginAsync(new LoginRequest { Identifier = user.Email, Password = "Yanlis1234" });

        Assert.Equal(ErrorCode.InvalidCredentials, unknownId.Error);
        Assert.Equal(wrongPassword.Message, unknownId.Message);
    }
}
