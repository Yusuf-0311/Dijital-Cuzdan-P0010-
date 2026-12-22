using SecureWallet.Api.Dtos;

namespace SecureWallet.Api.Services;

public interface IPaymentService
{
    /// <summary>Fatura türleri ve hangilerinin şehir seçimi gerektirdiği.</summary>
    ServiceResult<IReadOnlyList<BillCategoryDto>> GetCategories();

    /// <summary>Kategoride kurumu olan şehirler (Türkçe alfabe sırasıyla).</summary>
    Task<ServiceResult<IReadOnlyList<string>>> GetCitiesAsync(string? category, CancellationToken ct = default);

    /// <summary>Ödeme yapılabilen kurumlar. category: Electricity, Water, NaturalGas, Internet, MobilePhone, Education.</summary>
    Task<ServiceResult<IReadOnlyList<BillerDto>>> GetBillersAsync(string? category, string? city = null, CancellationToken ct = default);

    /// <summary>Kurum + abone no ile ödenmemiş faturaları sorgular. Kayıt yoksa NotFound.</summary>
    Task<ServiceResult<BillInquiryDto>> InquireAsync(BillInquiryRequest request, CancellationToken ct = default);

    /// <summary>Seçilen faturaları tek işlemle öder. İstenirse ödemeyi "sık kullanılanlar"a kaydeder.</summary>
    Task<ServiceResult<TransactionDto>> PayBillsAsync(int userId, PayBillsRequest request, CancellationToken ct = default);

    /// <summary>Kayıtlı ödemeler, en sık kullanılandan başlayarak.</summary>
    Task<ServiceResult<IReadOnlyList<SavedPaymentDto>>> GetSavedPaymentsAsync(int userId, CancellationToken ct = default);

    Task<ServiceResult<SavedPaymentDto>> CreateSavedPaymentAsync(int userId, CreateSavedPaymentRequest request, CancellationToken ct = default);

    Task<ServiceResult<bool>> DeleteSavedPaymentAsync(int userId, int savedPaymentId, CancellationToken ct = default);
}
