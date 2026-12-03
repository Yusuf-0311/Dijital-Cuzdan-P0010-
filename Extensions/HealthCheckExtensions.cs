using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using SecureWallet.Api.Middleware;
using SecureWallet.Api.Services;

namespace SecureWallet.Api.Extensions;

public static class HealthEndpoints
{
    /// <summary>Uygulama ayakta mı? Hiçbir bağımlılığa bakmaz, her zaman hızlıdır.</summary>
    public const string Live = "/health/live";

    /// <summary>Uygulama istek almaya hazır mı? Veritabanı bağlantısını da kontrol eder.</summary>
    public const string Ready = "/health/ready";

    internal const string ReadyTag = "ready";
}

public static class HealthCheckExtensions
{
    /// <summary>Sağlık kontrollerini kaydeder (veritabanı kontrolü "ready" etiketiyle).</summary>
    public static IServiceCollection AddAppHealthChecks(this IServiceCollection services)
    {
        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", tags: new[] { HealthEndpoints.ReadyTag });
        return services;
    }

    /// <summary>
    /// /health/live ve /health/ready uçları. Kimlik doğrulama istemez (Docker ve izleme araçları
    /// token taşımaz) ama sadece durum bilgisi döner, hiçbir kullanıcı verisi içermez.
    /// Sağlıklıysa 200, değilse 503.
    /// </summary>
    public static IEndpointRouteBuilder MapAppHealthChecks(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHealthChecks(HealthEndpoints.Live, new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = WriteJsonAsync
        });
        endpoints.MapHealthChecks(HealthEndpoints.Ready, new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(HealthEndpoints.ReadyTag),
            ResponseWriter = WriteJsonAsync
        });
        return endpoints;
    }

    /// <summary>Her isteği tek satırla loglar (bkz. RequestLoggingMiddleware).</summary>
    public static IApplicationBuilder UseRequestLogging(this IApplicationBuilder app) =>
        app.UseMiddleware<RequestLoggingMiddleware>();

    /// <summary>
    /// {"status":"Healthy","totalDurationMs":3.1,"checks":[{"name":"database","status":"Healthy","durationMs":2.9}]}
    /// Kontrolün açıklaması ve hata ayrıntısı bilinçli olarak yazılmaz.
    /// </summary>
    internal static Task WriteJsonAsync(HttpContext context, HealthReport report) =>
        context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            totalDurationMs = Math.Round(report.TotalDuration.TotalMilliseconds, 1),
            checks = report.Entries.Select(entry => new
            {
                name = entry.Key,
                status = entry.Value.Status.ToString(),
                durationMs = Math.Round(entry.Value.Duration.TotalMilliseconds, 1)
            })
        }, context.RequestAborted); // istemci bağlantıyı keserse yazma işi de iptal edilir
}
