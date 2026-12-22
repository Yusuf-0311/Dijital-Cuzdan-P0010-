using SecureWallet.Api.Dtos;

namespace SecureWallet.Api.Services;

public interface ITransferService
{
    /// <summary>
    /// Giriş yapmış kullanıcının cüzdanından başka bir cüzdana para gönderir.
    /// Alıcı; telefon, e-posta, cüzdan numarası veya cüzdan Id'si ile belirtilir.
    /// </summary>
    Task<ServiceResult<TransactionDto>> TransferAsync(int senderUserId, TransferRequest request, CancellationToken ct = default);

    /// <summary>Transfer öncesi alıcıyı bulur ve maskeli adını döndürür ("Yu*** Bı***").</summary>
    Task<ServiceResult<RecipientDto>> FindRecipientAsync(int senderUserId, string query, CancellationToken ct = default);

    /// <summary>Son para gönderilen kişiler (hızlı transfer için).</summary>
    Task<ServiceResult<IReadOnlyList<RecentRecipientDto>>> GetRecentRecipientsAsync(int userId, int take = 5, CancellationToken ct = default);
}
