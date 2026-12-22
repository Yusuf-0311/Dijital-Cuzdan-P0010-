using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecureWallet.Api.Data;
using SecureWallet.Api.Extensions;

namespace SecureWallet.Api.Tests.Unit;

/// <summary>
/// Sağlık uçlarının uygulamaya gerçekten bağlandığını doğrular: Program.cs'teki kayıt
/// metotlarıyla bir uygulama kurulur (sunucu başlatılmaz) ve uç noktalar doğrudan çağrılır.
/// </summary>
public class HealthEndpointTests
{
    [Fact]
    public async Task LiveAndReadyEndpoints_AreMapped_AndReportStatus()
    {
        var builder = WebApplication.CreateBuilder();
        // 1 numaralı portta PostgreSQL yok: veritabanı kontrolü "sağlıksız" dönmeli.
        builder.Services.AddDbContext<AppDbContext>(o =>
            o.UseNpgsql("Host=127.0.0.1;Port=1;Database=yok;Username=yok;Password=yok;Timeout=3"));
        builder.Services.AddAppHealthChecks();

        await using var app = builder.Build();
        app.UseRequestLogging();
        app.MapAppHealthChecks();

        var endpoints = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .ToList();

        // /health/live veritabanına bakmaz: veritabanı yokken bile 200.
        var live = await InvokeAsync(app, endpoints.Single(e => e.RoutePattern.RawText == HealthEndpoints.Live));
        Assert.Equal(StatusCodes.Status200OK, live.Response.StatusCode);

        // /health/ready veritabanını kontrol eder: ulaşılamıyorsa 503.
        var ready = await InvokeAsync(app, endpoints.Single(e => e.RoutePattern.RawText == HealthEndpoints.Ready));
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, ready.Response.StatusCode);
    }

    private static async Task<HttpContext> InvokeAsync(WebApplication app, RouteEndpoint endpoint)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Response.Body = new MemoryStream();

        await endpoint.RequestDelegate!(context);
        return context;
    }
}
