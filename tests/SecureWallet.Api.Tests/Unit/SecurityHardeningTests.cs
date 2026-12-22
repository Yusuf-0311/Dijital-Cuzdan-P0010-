using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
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
    public async Task ErrorResponse_KeepsSecurityHeaders_AfterResponseIsCleared()
    {
        // UseExceptionHandler, 500 yazmadan önce yanıtı Response.Clear() ile temizler.
        var middleware = new SecurityHeadersMiddleware(ctx =>
        {
            ctx.Response.Clear();
            return Task.CompletedTask;
        });
        var response = new StartableResponseFeature();
        var context = new DefaultHttpContext();
        context.Features.Set<IHttpResponseFeature>(response);

        await middleware.InvokeAsync(context);
        await response.StartAsync(); // sunucunun yanıtı göndermeye başladığı an

        Assert.Equal("DENY", response.Headers.XFrameOptions.ToString());
        Assert.Equal("nosniff", response.Headers.XContentTypeOptions.ToString());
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

    /// <summary>DefaultHttpContext, OnStarting ile kaydedilen işleri çalıştırmaz; bu sınıf onları saklayıp elle çalıştırır.</summary>
    private sealed class StartableResponseFeature : HttpResponseFeature
    {
        private readonly List<(Func<object, Task> Callback, object State)> _callbacks = new();

        public override void OnStarting(Func<object, Task> callback, object state) => _callbacks.Add((callback, state));

        public async Task StartAsync()
        {
            foreach (var (callback, state) in _callbacks)
                await callback(state);
        }
    }
}
