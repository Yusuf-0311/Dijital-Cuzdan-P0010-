using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SecureWallet.Api.Dtos;
using SecureWallet.Api.Extensions;
using SecureWallet.Api.Services;

namespace SecureWallet.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;

    public AuthController(IAuthService auth) => _auth = auth;

    /// <summary>Yeni kullanıcı kaydı. Başarılıysa 201 ile kullanıcı ve cüzdan bilgisi döner.</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimitPolicies.Auth)]
    [ProducesResponseType(typeof(AuthUserDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var result = await _auth.RegisterAsync(request, ct);

        return result.Success
            ? StatusCode(StatusCodes.Status201Created, result.Data)
            : this.ToActionResult(result);
    }

    /// <summary>Giriş. Başarılıysa JWT döner; hatalı bilgide 401, kilitli hesapta 423.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimitPolicies.Auth)]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
        => this.ToActionResult(await _auth.LoginAsync(request, ct));

    /// <summary>Giriş yapmış kullanıcının şifresini değiştirir. Başarılıysa 204 (gövdesiz) döner.</summary>
    [HttpPost("change-password")]
    [Authorize]
    [EnableRateLimiting(AuthRateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var result = await _auth.ChangePasswordAsync(userId.Value, request, ct);
        return result.Success ? NoContent() : this.ToActionResult(result);
    }

    /// <summary>
    /// Oturum yenileme. Gövdede refresh token gönderilir; başarılıysa yeni access token ve YENİ
    /// refresh token döner (gönderilen artık geçersizdir). Geçersiz, süresi dolmuş veya iptal edilmiş biletle 401.
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous] // access token'ın süresi zaten dolmuş olabilir; kimlik refresh token'dan anlaşılır
    [EnableRateLimiting(AuthRateLimitPolicies.Auth)]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest request, CancellationToken ct)
        => this.ToActionResult(await _auth.RefreshAsync(request, ct));

    /// <summary>Çıkış: kullanıcının bütün refresh token'larını iptal eder. 204 (gövdesiz) döner.</summary>
    [HttpPost("logout")]
    [Authorize]
    [EnableRateLimiting(AuthRateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        await _auth.LogoutAsync(userId.Value, ct);
        return NoContent();
    }
}
