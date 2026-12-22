using System.ComponentModel.DataAnnotations;
using SecureWallet.Api.Dtos;
using SecureWallet.Api.Tests.Infrastructure;

namespace SecureWallet.Api.Tests.Unit;

public class RegisterRequestValidationTests
{
    private static List<ValidationResult> Validate(object request)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        return results;
    }

    private static bool HasErrorFor(RegisterRequest request, string member) =>
        Validate(request).Any(r => r.MemberNames.Contains(member));

    [Fact]
    public void ValidRequest_HasNoErrors()
    {
        Assert.Empty(Validate(AuthTestData.NewRegisterRequest()));
    }

    [Theory]
    [InlineData("Ayşe")]
    [InlineData("Ali Rıza")]
    [InlineData("O'Brien")]
    [InlineData("Çağrı")]
    public void ValidNames_AreAccepted(string name)
    {
        var request = AuthTestData.NewRegisterRequest();
        request.FirstName = name;
        request.LastName = name;

        Assert.Empty(Validate(request));
    }

    [Theory]
    [InlineData("A")]          // çok kısa
    [InlineData("Ali2")]       // rakam
    [InlineData("Ali  Veli")]  // iki boşluk
    [InlineData("<script>")]   // özel karakter
    [InlineData("")]
    public void InvalidNames_AreRejected(string name)
    {
        var request = AuthTestData.NewRegisterRequest();
        request.FirstName = name;
        request.LastName = name;

        Assert.True(HasErrorFor(request, nameof(RegisterRequest.FirstName)));
        Assert.True(HasErrorFor(request, nameof(RegisterRequest.LastName)));
    }

    [Theory]
    [InlineData("0123456789a")]
    [InlineData("01234567890")] // 0 ile başlıyor
    [InlineData("123456789")]   // kısa
    [InlineData("")]
    public void BadlyFormattedNationalId_IsRejected(string nationalId)
    {
        var request = AuthTestData.NewRegisterRequest();
        request.NationalId = nationalId;

        Assert.True(HasErrorFor(request, nameof(RegisterRequest.NationalId)));
    }

    [Fact]
    public void MissingBirthDateOrPhone_IsRejected()
    {
        var request = AuthTestData.NewRegisterRequest();
        request.BirthDate = null;
        request.Phone = "";

        Assert.True(HasErrorFor(request, nameof(RegisterRequest.BirthDate)));
        Assert.True(HasErrorFor(request, nameof(RegisterRequest.Phone)));
    }

    [Theory]
    [InlineData("kadir")]              // @ yok
    [InlineData("")]
    public void InvalidEmail_IsRejected(string email)
    {
        var request = AuthTestData.NewRegisterRequest();
        request.Email = email;

        Assert.True(HasErrorFor(request, nameof(RegisterRequest.Email)));
    }

    [Theory]
    [InlineData("Kisa1")]              // 8'den kısa
    [InlineData("sadeceharf")]         // rakam yok
    [InlineData("12345678")]           // harf yok
    [InlineData("")]
    public void WeakPassword_IsRejected(string password)
    {
        var request = AuthTestData.NewRegisterRequest();
        request.Password = password;

        Assert.True(HasErrorFor(request, nameof(RegisterRequest.Password)));
    }

    [Fact]
    public void TooLongPassword_IsRejected()
    {
        var request = AuthTestData.NewRegisterRequest();
        request.Password = new string('a', 128) + "1";

        Assert.True(HasErrorFor(request, nameof(RegisterRequest.Password)));
    }

    [Fact]
    public void LoginRequest_RequiresIdentifierAndPassword()
    {
        var results = Validate(new LoginRequest());

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(LoginRequest.Identifier)));
        Assert.Contains(results, r => r.MemberNames.Contains(nameof(LoginRequest.Password)));
    }
}
