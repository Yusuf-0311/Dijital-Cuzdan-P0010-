using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using SecureWallet.Api.Data;
using SecureWallet.Api.Extensions;
using SecureWallet.Api.Services;
using SecureWallet.Api.Tests.Infrastructure;

namespace SecureWallet.Api.Tests.Integration;

[Collection(PostgresCollection.Name)]
public class HealthCheckTests
{
    private readonly PostgresFixture _fx;

    public HealthCheckTests(PostgresFixture fx) => _fx = fx;

    [Fact]
    public async Task Database_IsHealthy_WhenReachable()
    {
        await using var db = _fx.CreateDbContext();

        var result = await new DatabaseHealthCheck(db).CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    [Fact]
    public async Task Database_IsUnhealthy_WhenUnreachable()
    {
        // 1 numaralı portta PostgreSQL yok: bağlantı hemen reddedilir.
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=yok;Username=yok;Password=yok;Timeout=3")
            .Options);

        var result = await new DatabaseHealthCheck(db).CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    [Fact]
    public async Task ResponseJson_HasStatusAndChecks_ButNoErrorDetails()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var report = new HealthReport(
            new Dictionary<string, HealthReportEntry>
            {
                ["database"] = new(HealthStatus.Unhealthy, "gizli açıklama", TimeSpan.FromMilliseconds(5),
                    new InvalidOperationException("Host=db;Password=cokgizli"), new Dictionary<string, object>())
            },
            TimeSpan.FromMilliseconds(6));

        await HealthCheckExtensions.WriteJsonAsync(context, report);

        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        var json = await reader.ReadToEndAsync();

        Assert.Contains("\"status\":\"Unhealthy\"", json);
        Assert.Contains("\"name\":\"database\"", json);
        Assert.DoesNotContain("cokgizli", json);   // hata ayrıntısı sızmaz
        Assert.DoesNotContain("gizli açıklama", json);
    }
}
