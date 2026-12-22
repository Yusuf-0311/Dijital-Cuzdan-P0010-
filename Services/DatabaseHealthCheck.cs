using Microsoft.Extensions.Diagnostics.HealthChecks;
using SecureWallet.Api.Data;

namespace SecureWallet.Api.Services;

/// <summary>
/// Veritabanına bağlanılabiliyor mu? /health/ready bu kontrole bakar. Docker veya bir yük dengeleyici,
/// veritabanı hazır olmadan uygulamaya istek göndermemek için bu ucu kullanır.
/// Hata ayrıntısı (bağlantı dizesi, sunucu adı) yanıta yazılmaz; sadece durum döner.
/// </summary>
public sealed class DatabaseHealthCheck : IHealthCheck
{
    private readonly AppDbContext _db;

    public DatabaseHealthCheck(AppDbContext db) => _db = db;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _db.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy("Veritabanına bağlanılabiliyor.")
                : HealthCheckResult.Unhealthy("Veritabanına bağlanılamıyor.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Sağlık kontrolü asla patlamamalı; her bağlantı hatası "sağlıksız" demektir.
            return HealthCheckResult.Unhealthy("Veritabanına bağlanılamıyor.", ex);
        }
    }
}
