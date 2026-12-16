using System.Text.Json;
using SecureWallet.Api.Dtos;

namespace SecureWallet.Api.Tests.Unit;

/// <summary>
/// "Under-posting" koruması: zorunlu sayısal alan gönderilmezse istek sessizce 0 ile
/// işlenmek yerine reddedilmeli. ASP.NET Core bu JsonException'ı otomatik 400'e çevirir.
/// </summary>
public class RequestDtoTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Theory]
    [InlineData(typeof(MoneyRequest), """{ "description": "tutar yok" }""")]
    [InlineData(typeof(TransferRequest), """{ "recipient": "ali@test.local" }""")]
    [InlineData(typeof(BillInquiryRequest), """{ "subscriberNo": "1000001" }""")]                  // billerId yok
    [InlineData(typeof(PayBillsRequest), """{ "subscriberNo": "1000001", "billIds": [202610] }""")] // billerId yok
    [InlineData(typeof(CreateSavedPaymentRequest), """{ "subscriberNo": "123456", "nickname": "Ev" }""")]
    public void MissingRequiredNumber_IsRejected(Type requestType, string json)
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize(json, requestType, Web));
    }

    [Fact]
    public void CompleteRequest_IsAccepted_AndOptionalFieldsDefault()
    {
        var request = JsonSerializer.Deserialize<PayBillsRequest>(
            """{ "billerId": 1, "subscriberNo": "1000002", "billIds": [202609, 202610] }""", Web)!;

        Assert.Equal(1, request.BillerId);
        Assert.Equal(new[] { 202609, 202610 }, request.BillIds);
        Assert.Null(request.SaveForLater);
    }

    [Fact]
    public void PayBillsRequest_HasNoAmountField()
    {
        // Tutar istemciden alınmaz; faturalardan hesaplanır. Gönderilse bile yok sayılır.
        Assert.Null(typeof(PayBillsRequest).GetProperty("Amount"));
    }
}
