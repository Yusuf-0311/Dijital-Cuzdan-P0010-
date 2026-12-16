using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SecureWallet.Api.Dtos;
using SecureWallet.Api.Extensions;
using SecureWallet.Api.Services;

namespace SecureWallet.Api.Controllers;

/// <summary>
/// Fatura ödeme akışı: tür seç → (elektrik/su/doğalgazda) şehir seç → kurum seç →
/// abone no ile sorgula → ödenmemiş faturalardan en eskiden başlayarak seç → öde.
/// </summary>
[ApiController]
[Authorize]
[Route("api/payments")]
public class PaymentController : ControllerBase
{
    private readonly IPaymentService _payments;

    public PaymentController(IPaymentService payments) => _payments = payments;

    /// <summary>Fatura türleri: [{ code, name, requiresCity }]</summary>
    [HttpGet("categories")]
    public IActionResult GetCategories() => this.ToActionResult(_payments.GetCategories());

    /// <summary>Kategoride kurumu olan şehirler: ?category=Water</summary>
    [HttpGet("cities")]
    public async Task<IActionResult> GetCities([FromQuery] string? category, CancellationToken ct)
        => this.ToActionResult(await _payments.GetCitiesAsync(category, ct));

    /// <summary>Kurumlar. İsteğe bağlı: ?category=Water&amp;city=Hatay</summary>
    [HttpGet("billers")]
    public async Task<IActionResult> GetBillers([FromQuery] string? category, [FromQuery] string? city, CancellationToken ct)
        => this.ToActionResult(await _payments.GetBillersAsync(category, city, ct));

    /// <summary>
    /// Fatura sorgula: { "billerId": 12, "subscriberNo": "1000002" }.
    /// Kayıt yoksa 404 "Böyle bir abone kaydı bulunmuyor."; borç yoksa bills boş döner.
    /// Abone numarası tahminiyle isim toplanmasın diye istek sınırına tabidir.
    /// </summary>
    [HttpPost("inquiry")]
    [EnableRateLimiting(RateLimitPolicies.Inquiry)]
    public async Task<IActionResult> Inquire([FromBody] BillInquiryRequest request, CancellationToken ct)
    {
        if (User.GetUserId() is null) return Unauthorized();

        return this.ToActionResult(await _payments.InquireAsync(request, ct));
    }

    /// <summary>
    /// Seçilen faturaları öde: { "billerId": 12, "subscriberNo": "1000002", "billIds": [202609, 202610],
    ///                          "saveForLater": true, "nickname": "Ev suyu" }
    /// </summary>
    [HttpPost("pay-bills")]
    [EnableRateLimiting(RateLimitPolicies.Money)]
    public async Task<IActionResult> PayBills([FromBody] PayBillsRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return this.ToActionResult(await _payments.PayBillsAsync(userId.Value, request, ct));
    }

    /// <summary>Kayıtlı (sık kullanılan) ödemeler. Arayüz seçilince sorgu ekranını doldurur.</summary>
    [HttpGet("saved")]
    public async Task<IActionResult> GetSaved(CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return this.ToActionResult(await _payments.GetSavedPaymentsAsync(userId.Value, ct));
    }

    /// <summary>Kayıtlı ödeme ekle: { "billerId": 1, "subscriberNo": "1000001", "nickname": "Ev elektriği" }</summary>
    [HttpPost("saved")]
    public async Task<IActionResult> CreateSaved([FromBody] CreateSavedPaymentRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        return this.ToActionResult(await _payments.CreateSavedPaymentAsync(userId.Value, request, ct));
    }

    [HttpDelete("saved/{id:int}")]
    public async Task<IActionResult> DeleteSaved(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();

        var result = await _payments.DeleteSavedPaymentAsync(userId.Value, id, ct);
        return result.Success ? NoContent() : this.ToActionResult(result);
    }
}
