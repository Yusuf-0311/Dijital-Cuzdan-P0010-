using SecureWallet.Api.Models;
using SecureWallet.Api.Services;

namespace SecureWallet.Api.Tests.Unit;

/// <summary>Demo fatura kuralları: abone no biçimi, senaryolar, dönem ve son ödeme tarihleri.</summary>
public class DemoBillProviderTests
{
    private static readonly DateOnly Today = new(2026, 12, 16);

    private static Biller Biller(BillerCategory category, int id = 1) =>
        new() { Id = id, Name = "Test", ShortName = "TST", Category = category };

    [Theory]
    [InlineData(BillerCategory.Electricity, "1000001", true)]
    [InlineData(BillerCategory.Water, "100001", false)]
    [InlineData(BillerCategory.Internet, "10000012", false)]
    [InlineData(BillerCategory.NaturalGas, "10A0001", false)]
    [InlineData(BillerCategory.MobilePhone, "5321000001", true)]
    [InlineData(BillerCategory.MobilePhone, "4321000001", false)]
    [InlineData(BillerCategory.MobilePhone, "532100000", false)]
    [InlineData(BillerCategory.Education, "20231001", true)]
    [InlineData(BillerCategory.Education, "2023100", false)]
    [InlineData(BillerCategory.Education, "", false)]
    public void ValidateFormat_FollowsCategoryRules(BillerCategory category, string subscriberNo, bool valid)
    {
        Assert.Equal(valid, DemoBillProvider.ValidateFormat(category, subscriberNo) is null);
    }

    [Fact]
    public void LastDigitOne_HasOneCurrentBill_ForPreviousMonth()
    {
        var account = DemoBillProvider.Find(Biller(BillerCategory.Electricity), "1000001", Today)!;

        var bill = Assert.Single(account.Bills);
        Assert.Equal(202611, bill.Id);
        Assert.Equal("Kasım 2026 faturası", bill.Description);
        Assert.Equal(new DateOnly(2026, 12, 26), bill.DueDate);
        Assert.InRange(bill.Amount, 250m, 1200m);
    }

    [Fact]
    public void LastDigitTwo_HasThreeBills_TwoOverdue_AcrossYearBoundary()
    {
        var account = DemoBillProvider.Find(Biller(BillerCategory.Water), "1000002", new DateOnly(2027, 1, 10))!;

        Assert.Equal(new[] { 202610, 202611, 202612 }, account.Bills.Select(b => b.Id));
        Assert.Equal(new DateOnly(2027, 1, 26), account.Bills[2].DueDate);
        Assert.Equal(2, account.Bills.Count(b => b.DueDate < new DateOnly(2027, 1, 10)));
    }

    [Fact]
    public void LastDigitThree_HasNoDebt_OtherDigitsHaveNoRecord()
    {
        var biller = Biller(BillerCategory.NaturalGas);

        Assert.Empty(DemoBillProvider.Find(biller, "1000003", Today)!.Bills);
        Assert.Null(DemoBillProvider.Find(biller, "9999999", Today));
        Assert.Null(DemoBillProvider.Find(biller, "1000000", Today));
    }

    [Fact]
    public void Amounts_AreStable_AndInternetIsSameEveryMonth()
    {
        var gas = Biller(BillerCategory.NaturalGas);
        var internet = Biller(BillerCategory.Internet, id: 4);

        var gasFirst = DemoBillProvider.Find(gas, "1000002", Today)!;
        var gasAgain = DemoBillProvider.Find(gas, "1000002", Today)!;
        var net = DemoBillProvider.Find(internet, "1000002", Today)!;

        Assert.Equal(gasFirst.Bills.Select(b => b.Amount), gasAgain.Bills.Select(b => b.Amount));
        Assert.Equal(gasFirst.HolderName, gasAgain.HolderName);
        Assert.Single(net.Bills.Select(b => b.Amount).Distinct());
        Assert.All(gasFirst.Bills, b => Assert.Equal(decimal.Round(b.Amount, 2), b.Amount));
    }

    [Fact]
    public void Education_UsesInstallmentWording_AndWholeLiraAmounts()
    {
        var account = DemoBillProvider.Find(Biller(BillerCategory.Education, id: 6), "20231001", Today)!;

        var bill = Assert.Single(account.Bills);
        Assert.Equal("Kasım 2026 öğrenim taksiti", bill.Description);
        Assert.InRange(bill.Amount, 12_000m, 22_000m);
        Assert.Equal(decimal.Truncate(bill.Amount), bill.Amount);
    }

    [Theory]
    [InlineData("Ayşe Yılmaz", "Ay*** Yı***")]
    [InlineData("Ali  Öz", "Al*** Ö***")]
    public void MaskHolder_HidesEachName(string name, string expected)
    {
        Assert.Equal(expected, DemoBillProvider.MaskHolder(name));
    }

    [Fact]
    public void Hash_IsDeterministic()
    {
        Assert.Equal(DemoBillProvider.Hash("1:1000001"), DemoBillProvider.Hash("1:1000001"));
        Assert.NotEqual(DemoBillProvider.Hash("1:1000001"), DemoBillProvider.Hash("1:1000002"));
    }
}
