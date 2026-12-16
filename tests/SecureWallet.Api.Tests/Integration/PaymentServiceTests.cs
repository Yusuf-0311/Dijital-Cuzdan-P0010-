using Microsoft.EntityFrameworkCore;
using SecureWallet.Api.Dtos;
using SecureWallet.Api.Services;
using SecureWallet.Api.Tests.Infrastructure;

namespace SecureWallet.Api.Tests.Integration;

[Collection(PostgresCollection.Name)]
public class PaymentServiceTests
{
    // Migration ile eklenen demo kurumlar
    private const int AnkaraElectricity = 1;
    private const int HatayWater = 12;
    private const int MaviMobil = 5;
    private const int AsiVadisiUniversity = 6;

    private readonly PostgresFixture _fx;

    public PaymentServiceTests(PostgresFixture fx) => _fx = fx;

    private static string Sub(char scenario) => TestData.DemoSubscriberNo(scenario);

    private async Task<BillInquiryDto> InquireOkAsync(int billerId, string subscriberNo)
    {
        await using var db = _fx.CreateDbContext();
        var result = await TestData.CreatePaymentService(db).InquireAsync(new BillInquiryRequest(billerId, subscriberNo));
        Assert.True(result.Success, result.Message);
        return result.Data!;
    }

    // ---------------- Kategori, şehir, kurum ----------------

    [Fact]
    public void GetCategories_ReturnsSix_AndMarksCityBasedOnes()
    {
        var categories = TestData.CreatePaymentService(null!).GetCategories().Data!;

        Assert.Equal(6, categories.Count);
        Assert.Equal(
            new[] { "Electricity", "Water", "NaturalGas" },
            categories.Where(c => c.RequiresCity).Select(c => c.Code));
    }

    [Fact]
    public async Task GetCities_ReturnsCitiesInTurkishOrder_AndRejectsInvalidCategory()
    {
        await using var db = _fx.CreateDbContext();
        var service = TestData.CreatePaymentService(db);

        var water = await service.GetCitiesAsync("water");
        var internet = await service.GetCitiesAsync("Internet");

        Assert.Equal(new[] { "Ankara", "Hatay", "İstanbul", "İzmir" }, water.Data);
        Assert.Empty(internet.Data!);
        Assert.Equal(ErrorCode.Validation, (await service.GetCitiesAsync("Uzay")).Error);
        Assert.Equal(ErrorCode.Validation, (await service.GetCitiesAsync("1")).Error);
        Assert.Equal(ErrorCode.Validation, (await service.GetCitiesAsync(null)).Error);
    }

    [Fact]
    public async Task GetBillers_FiltersByCategoryAndCity()
    {
        await using var db = _fx.CreateDbContext();
        var service = TestData.CreatePaymentService(db);

        var all = await service.GetBillersAsync(null);
        var hatayWater = await service.GetBillersAsync("Water", "Hatay");
        var gsm = await service.GetBillersAsync("MobilePhone");

        Assert.True(all.Data!.Count >= 23);
        var avsu = Assert.Single(hatayWater.Data!);
        Assert.Equal(HatayWater, avsu.Id);
        Assert.Equal("AVSU", avsu.ShortName);
        Assert.Equal("Hatay", avsu.City);
        Assert.Equal(3, gsm.Data!.Count);
        Assert.All(gsm.Data!, b => Assert.Null(b.City));
        Assert.Equal(ErrorCode.Validation, (await service.GetBillersAsync("Uzay")).Error);
    }

    // ---------------- Sorgulama ----------------

    [Fact]
    public async Task Inquiry_WithOneCurrentBill_ReturnsMaskedHolderAndTotal()
    {
        var subscriberNo = Sub('1');

        var inquiry = await InquireOkAsync(AnkaraElectricity, subscriberNo);

        var bill = Assert.Single(inquiry.Bills);
        Assert.Equal(subscriberNo, inquiry.SubscriberNo);
        Assert.Matches(@"^\p{L}{1,2}\*\*\* \p{L}{1,2}\*\*\*$", inquiry.HolderName);
        Assert.Matches(@"^\d{4}-\d{2}$", bill.Period);
        Assert.EndsWith("faturası", bill.Description);
        Assert.True(bill.Amount > 0);
        Assert.Equal(bill.Amount, inquiry.TotalAmount);
    }

    [Fact]
    public async Task Inquiry_WithOverdueBills_ListsOldestFirst_AndMarksOverdue()
    {
        var inquiry = await InquireOkAsync(HatayWater, Sub('2'));

        Assert.Equal(3, inquiry.Bills.Count);
        Assert.Equal(inquiry.Bills.OrderBy(b => b.Id).Select(b => b.Id), inquiry.Bills.Select(b => b.Id));
        Assert.True(inquiry.Bills[0].IsOverdue);
        Assert.True(inquiry.Bills[1].IsOverdue);
        Assert.Equal(inquiry.Bills.Sum(b => b.Amount), inquiry.TotalAmount);
    }

    [Fact]
    public async Task Inquiry_WithNoDebt_ReturnsEmptyList()
    {
        var inquiry = await InquireOkAsync(MaviMobil, TestData.DemoSubscriberNo('3', length: 10, firstDigit: '5'));

        Assert.Empty(inquiry.Bills);
        Assert.Equal(0m, inquiry.TotalAmount);
    }

    [Fact]
    public async Task Inquiry_WithoutRecord_ReturnsNotFound_WithCategoryMessage()
    {
        await using var db = _fx.CreateDbContext();
        var service = TestData.CreatePaymentService(db);

        var subscriber = await service.InquireAsync(new BillInquiryRequest(AnkaraElectricity, "9999999"));
        var student = await service.InquireAsync(new BillInquiryRequest(AsiVadisiUniversity, "20239999"));
        var biller = await service.InquireAsync(new BillInquiryRequest(9999, "1000001"));

        Assert.Equal(ErrorCode.NotFound, subscriber.Error);
        Assert.Equal("Böyle bir abone kaydı bulunmuyor.", subscriber.Message);
        Assert.Equal(ErrorCode.NotFound, student.Error);
        Assert.Equal("Bu üniversitede aktif öğrenci kaydı bulunamadı.", student.Message);
        Assert.Equal(ErrorCode.NotFound, biller.Error);
    }

    [Theory]
    [InlineData(AnkaraElectricity, "12")]
    [InlineData(AnkaraElectricity, "ABC1234")]
    [InlineData(MaviMobil, "1321000001")]     // 5 ile başlamıyor
    [InlineData(AsiVadisiUniversity, "2023")] // 8 hane değil
    public async Task Inquiry_WithInvalidFormat_ReturnsValidation(int billerId, string subscriberNo)
    {
        await using var db = _fx.CreateDbContext();
        var result = await TestData.CreatePaymentService(db).InquireAsync(new BillInquiryRequest(billerId, subscriberNo));

        Assert.Equal(ErrorCode.Validation, result.Error);
    }

    // ---------------- Ödeme ----------------

    [Fact]
    public async Task PayBills_OldestTwo_DeductsSum_AndLeavesOnlyLatest()
    {
        var user = await TestData.CreateUserWithWalletAsync(_fx, balance: 10_000m);
        var subscriberNo = Sub('2');
        var before = await InquireOkAsync(HatayWater, subscriberNo);
        var oldestTwo = before.Bills.Take(2).ToList();

        await using (var db = _fx.CreateDbContext())
        {
            var result = await TestData.CreatePaymentService(db).PayBillsAsync(user.UserId,
                new PayBillsRequest(HatayWater, subscriberNo, oldestTwo.Select(b => b.Id).ToList()));

            Assert.True(result.Success, result.Message);
            Assert.Equal("Payment", result.Data!.Type);
            Assert.Equal(oldestTwo.Sum(b => b.Amount), result.Data.Amount);
            Assert.Equal(subscriberNo, result.Data.SubscriberNo);
            Assert.Equal("Asi Vadisi Su İdaresi", result.Data.Counterparty);
            Assert.Contains(oldestTwo[0].Description, result.Data.Description);
        }

        Assert.Equal(10_000m - oldestTwo.Sum(b => b.Amount), await TestData.GetBalanceAsync(_fx, user.WalletId));

        var after = await InquireOkAsync(HatayWater, subscriberNo);
        Assert.Equal(before.Bills[2].Id, Assert.Single(after.Bills).Id);

        await using var check = _fx.CreateDbContext();
        Assert.Equal(2, await check.PaidBills.CountAsync(p => p.BillerId == HatayWater && p.SubscriberNo == subscriberNo));
    }

    [Fact]
    public async Task PayBills_SkippingOldest_ReturnsValidation_AndChangesNothing()
    {
        var user = await TestData.CreateUserWithWalletAsync(_fx, balance: 10_000m);
        var subscriberNo = Sub('2');
        var bills = (await InquireOkAsync(AnkaraElectricity, subscriberNo)).Bills;

        await using var db = _fx.CreateDbContext();
        var result = await TestData.CreatePaymentService(db).PayBillsAsync(user.UserId,
            new PayBillsRequest(AnkaraElectricity, subscriberNo, new[] { bills[2].Id }));

        Assert.Equal(ErrorCode.Validation, result.Error);
        Assert.Equal(10_000m, await TestData.GetBalanceAsync(_fx, user.WalletId));
    }

    [Fact]
    public async Task PayBills_SameBillTwice_SecondReturnsConflict()
    {
        var user = await TestData.CreateUserWithWalletAsync(_fx, balance: 10_000m);
        var subscriberNo = Sub('1');
        var billId = Assert.Single((await InquireOkAsync(AnkaraElectricity, subscriberNo)).Bills).Id;
        var request = new PayBillsRequest(AnkaraElectricity, subscriberNo, new[] { billId });

        await using var db = _fx.CreateDbContext();
        var service = TestData.CreatePaymentService(db);
        var first = await service.PayBillsAsync(user.UserId, request);
        var second = await service.PayBillsAsync(user.UserId, request);

        Assert.True(first.Success, first.Message);
        Assert.Equal(ErrorCode.Conflict, second.Error);
        Assert.Equal(10_000m - first.Data!.Amount, await TestData.GetBalanceAsync(_fx, user.WalletId));
        Assert.Empty((await InquireOkAsync(AnkaraElectricity, subscriberNo)).Bills); // "Borç bulunamadı"
    }

    [Fact]
    public async Task PayBills_SameBillConcurrently_ByTwoUsers_OnlyOneIsCharged()
    {
        var alice = await TestData.CreateUserWithWalletAsync(_fx, balance: 10_000m);
        var bob = await TestData.CreateUserWithWalletAsync(_fx, balance: 10_000m);
        var subscriberNo = Sub('1');
        var billId = Assert.Single((await InquireOkAsync(AnkaraElectricity, subscriberNo)).Bills).Id;
        var request = new PayBillsRequest(AnkaraElectricity, subscriberNo, new[] { billId });

        async Task<ServiceResult<TransactionDto>> Pay(int userId)
        {
            await using var db = _fx.CreateDbContext();
            return await TestData.CreatePaymentService(db).PayBillsAsync(userId, request);
        }

        var results = await Task.WhenAll(Pay(alice.UserId), Pay(bob.UserId));

        Assert.Single(results, r => r.Success);
        Assert.Single(results, r => r.Error == ErrorCode.Conflict);

        var total = await TestData.GetBalanceAsync(_fx, alice.WalletId) + await TestData.GetBalanceAsync(_fx, bob.WalletId);
        Assert.Equal(20_000m - results.Single(r => r.Success).Data!.Amount, total);
    }

    [Fact]
    public async Task PayBills_WithInsufficientFunds_ChangesNothing()
    {
        var user = await TestData.CreateUserWithWalletAsync(_fx, balance: 1m);
        var subscriberNo = Sub('1');
        var billId = Assert.Single((await InquireOkAsync(AnkaraElectricity, subscriberNo)).Bills).Id;

        await using (var db = _fx.CreateDbContext())
        {
            var result = await TestData.CreatePaymentService(db).PayBillsAsync(user.UserId,
                new PayBillsRequest(AnkaraElectricity, subscriberNo, new[] { billId }));
            Assert.Equal(ErrorCode.InsufficientFunds, result.Error);
        }

        Assert.Equal(1m, await TestData.GetBalanceAsync(_fx, user.WalletId));
        Assert.Single((await InquireOkAsync(AnkaraElectricity, subscriberNo)).Bills); // fatura hâlâ ödenmemiş
    }

    [Fact]
    public async Task PayBills_WithInvalidSelection_ReturnsErrors()
    {
        var user = await TestData.CreateUserWithWalletAsync(_fx, balance: 10_000m);
        var subscriberNo = Sub('1');
        var billId = Assert.Single((await InquireOkAsync(AnkaraElectricity, subscriberNo)).Bills).Id;

        await using var db = _fx.CreateDbContext();
        var service = TestData.CreatePaymentService(db);

        Task<ServiceResult<TransactionDto>> Pay(int billerId, string sub, IReadOnlyList<int>? ids) =>
            service.PayBillsAsync(user.UserId, new PayBillsRequest(billerId, sub, ids));

        Assert.Equal(ErrorCode.Validation, (await Pay(AnkaraElectricity, subscriberNo, null)).Error);
        Assert.Equal(ErrorCode.Validation, (await Pay(AnkaraElectricity, subscriberNo, Array.Empty<int>())).Error);
        Assert.Equal(ErrorCode.Validation, (await Pay(AnkaraElectricity, subscriberNo, new[] { billId, billId })).Error);
        Assert.Equal(ErrorCode.Validation, (await Pay(AnkaraElectricity, subscriberNo, new[] { 199001 })).Error); // bu aboneye ait değil
        Assert.Equal(ErrorCode.NotFound, (await Pay(AnkaraElectricity, "9999999", new[] { billId })).Error);
        Assert.Equal(ErrorCode.NotFound, (await Pay(9999, subscriberNo, new[] { billId })).Error);
        Assert.Equal(ErrorCode.Validation, (await Pay(AnkaraElectricity, "12", new[] { billId })).Error);
        Assert.Equal(10_000m, await TestData.GetBalanceAsync(_fx, user.WalletId));
    }

    // ---------------- Kayıtlı ödemeler ----------------

    [Fact]
    public async Task PayBills_CanSaveForLater_AndIncrementsUsage()
    {
        var user = await TestData.CreateUserWithWalletAsync(_fx, balance: 100_000m);
        var water = Sub('2');
        var bills = (await InquireOkAsync(HatayWater, water)).Bills;

        await using (var db = _fx.CreateDbContext())
        {
            var service = TestData.CreatePaymentService(db);
            await service.CreateSavedPaymentAsync(user.UserId, new CreateSavedPaymentRequest(AsiVadisiUniversity, "20231001", "Okul"));

            // Kaydederek öde, sonra kalan iki faturayı tek tek öde: kullanım sayacı ikinci ve üçüncüde artar.
            var first = await service.PayBillsAsync(user.UserId,
                new PayBillsRequest(HatayWater, water, new[] { bills[0].Id }, SaveForLater: true, Nickname: "Ev suyu"));
            Assert.True(first.Success, first.Message);
            await service.PayBillsAsync(user.UserId, new PayBillsRequest(HatayWater, water, new[] { bills[1].Id }));
            await service.PayBillsAsync(user.UserId, new PayBillsRequest(HatayWater, water, new[] { bills[2].Id }));
        }

        await using var read = _fx.CreateDbContext();
        var list = (await TestData.CreatePaymentService(read).GetSavedPaymentsAsync(user.UserId)).Data!;

        Assert.Equal(2, list.Count);
        Assert.Equal("Ev suyu", list[0].Nickname);
        Assert.Equal(2, list[0].UsageCount);
        Assert.Equal("Okul", list[1].Nickname);
    }

    [Fact]
    public async Task CreateSavedPayment_ValidatesFormat_AndRejectsDuplicate()
    {
        var user = await TestData.CreateUserWithWalletAsync(_fx);

        await using var db = _fx.CreateDbContext();
        var service = TestData.CreatePaymentService(db);
        var request = new CreateSavedPaymentRequest(AnkaraElectricity, "7777777", "Ev");

        Assert.True((await service.CreateSavedPaymentAsync(user.UserId, request)).Success);
        Assert.Equal(ErrorCode.Duplicate, (await service.CreateSavedPaymentAsync(user.UserId, request)).Error);
        Assert.Equal(ErrorCode.Validation,
            (await service.CreateSavedPaymentAsync(user.UserId, new CreateSavedPaymentRequest(MaviMobil, "1234567", "Hat"))).Error);
        Assert.Equal(ErrorCode.Validation,
            (await service.CreateSavedPaymentAsync(user.UserId, new CreateSavedPaymentRequest(AnkaraElectricity, "1234567", ""))).Error);
        Assert.Equal(ErrorCode.NotFound,
            (await service.CreateSavedPaymentAsync(user.UserId, new CreateSavedPaymentRequest(9999, "1234567", "Yok"))).Error);
    }

    [Fact]
    public async Task SavedPayments_OfAnotherUser_CannotBeDeleted()
    {
        var owner = await TestData.CreateUserWithWalletAsync(_fx);
        var attacker = await TestData.CreateUserWithWalletAsync(_fx);

        await using var db = _fx.CreateDbContext();
        var service = TestData.CreatePaymentService(db);
        var savedId = (await service.CreateSavedPaymentAsync(owner.UserId, new CreateSavedPaymentRequest(3, "8888888", "Doğalgaz"))).Data!.Id;

        var delete = await service.DeleteSavedPaymentAsync(attacker.UserId, savedId);

        Assert.Equal(ErrorCode.NotFound, delete.Error);
        await using var check = _fx.CreateDbContext();
        Assert.True(await check.SavedPayments.AnyAsync(s => s.Id == savedId));
    }
}
