using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using SecureWallet.Api.Controllers;
using SecureWallet.Api.Extensions;
using SecureWallet.Api.Middleware;

namespace SecureWallet.Api.Tests.Unit;

/// <summary>Teslim öncesi güvenlik incelemesinde eklenen önlemler.</summary>
public class SecurityHardeningTests
{
    [Fact]
    public async Task EveryResponse_GetsBrowserSecurityHeaders()
    {
        var nextCalled = false;
        var middleware = new SecurityHeadersMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled); // istek yoluna devam eder
        var headers = context.Response.Headers;
        Assert.Equal("DENY", headers.XFrameOptions.ToString());
        Assert.Equal("frame-ancestors 'none'", headers.ContentSecurityPolicy.ToString());
        Assert.Equal("nosniff", headers.XContentTypeOptions.ToString());
        Assert.Equal("no-referrer", headers["Referrer-Policy"].ToString());
    }

    [Fact]
    public void RecipientLookup_IsRateLimited()
    {
        // Maskeli ad döndüren alıcı sorgusu sınırsız olursa sıralı cüzdan numaralarıyla isim toplanabilir.
        var method = typeof(TransferController).GetMethod(nameof(TransferController.FindRecipient))!;

        var attribute = method.GetCustomAttribute<EnableRateLimitingAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal(RateLimitPolicies.Inquiry, attribute.PolicyName);
    }
}
