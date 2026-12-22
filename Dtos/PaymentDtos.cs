using System.Text.Json.Serialization;

namespace SecureWallet.Api.Dtos;

// ---- İstekler ----
// Sayısal alanlar [JsonRequired]: eksik gönderilirse 0 kabul edilmez, 400 döner.
// SaveForLater isteğe bağlı olduğu için nullable (gönderilmezse "kaydetme").

/// <summary>
/// Fatura sorgulama. Abone no URL'de değil gövdede gider: istek günlüğüne
/// (yol + durum kodu) kişisel veri düşmesin.
/// </summary>
public record BillInquiryRequest(
    [property: JsonRequired] int BillerId,
    string SubscriberNo);

/// <summary>
/// Seçilen faturaları öder. Tutar istemciden alınmaz; faturalardan hesaplanır.
/// Faturalar en eskisinden başlanarak sırayla seçilmelidir.
/// </summary>
public record PayBillsRequest(
    [property: JsonRequired] int BillerId,
    string SubscriberNo,
    IReadOnlyList<int>? BillIds,
    bool? SaveForLater = null,
    string? Nickname = null);

public record CreateSavedPaymentRequest(
    [property: JsonRequired] int BillerId,
    string SubscriberNo,
    string Nickname);

// ---- Yanıtlar ----

/// <summary>Fatura türü. RequiresCity: kurum seçmeden önce şehir seçilmeli mi.</summary>
public record BillCategoryDto(string Code, string Name, bool RequiresCity);

public record BillerDto(
    int Id,
    string Name,
    string ShortName,
    string Category,
    string? City,
    string SubscriberNoLabel);

/// <summary>Ödenmemiş fatura. Id ödeme isteğinde geri gönderilir.</summary>
/// <param name="Period">"2026-10" biçiminde dönem.</param>
public record BillDto(
    int Id,
    string Period,
    string Description,
    decimal Amount,
    DateOnly DueDate,
    bool IsOverdue);

/// <summary>
/// Sorgu sonucu. HolderName maskelidir ("Ay*** Yı***").
/// Bills boşsa arayüz "Borç bulunamadı" gösterir. Faturalar en eskiden yeniye sıralıdır.
/// </summary>
public record BillInquiryDto(
    int BillerId,
    string BillerName,
    string SubscriberNo,
    string HolderName,
    IReadOnlyList<BillDto> Bills,
    decimal TotalAmount);

public record SavedPaymentDto(
    int Id,
    string Nickname,
    int BillerId,
    string BillerName,
    string Category,
    string SubscriberNo,
    int UsageCount,
    DateTime? LastUsedAt);
