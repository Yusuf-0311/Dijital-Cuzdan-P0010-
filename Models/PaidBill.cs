namespace SecureWallet.Api.Models;

/// <summary>
/// Cüzdandan ödenen tek bir fatura (kurum + abone no + dönem).
/// (BillerId, SubscriberNo, Period) benzersizdir: aynı fatura iki kez ödenemez;
/// iki istek aynı anda gelse bile veritabanı ikincisini reddeder.
/// </summary>
public class PaidBill
{
    public int Id { get; set; }
    public int BillerId { get; set; }
    public string SubscriberNo { get; set; } = string.Empty;

    /// <summary>Fatura dönemi, yyyyMM biçiminde (örn. 202610 = Ekim 2026). Faturanın Id'si de budur.</summary>
    public int Period { get; set; }

    public decimal Amount { get; set; }

    /// <summary>Bu faturayı kapatan ödeme işlemi. Birden fazla fatura tek işlemle ödenebilir.</summary>
    public int TransactionId { get; set; }

    public DateTime PaidAt { get; set; } = DateTime.UtcNow;

    public Biller? Biller { get; set; }
    public Transaction? Transaction { get; set; }
}
