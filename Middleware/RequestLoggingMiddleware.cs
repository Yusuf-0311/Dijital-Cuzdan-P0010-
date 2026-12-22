using System.Diagnostics;
using SecureWallet.Api.Extensions;

namespace SecureWallet.Api.Middleware;

/// <summary>
/// Her HTTP isteği için tek satırlık log: yöntem, yol, durum kodu, süre, kullanıcı Id'si ve traceId.
/// Hata ayıklarken ve sunumda "sistem ne yapıyor" sorusuna cevap verir; traceId, istemciye dönen
/// ProblemDetails'teki traceId ile aynıdır, böylece bir hata kaydı doğrudan bulunabilir.
///
/// Kişisel veri koruması: istek/yanıt gövdesi ve sorgu dizesi (query string) LOGLANMAZ; alıcı
/// aramasında e-posta, girişte şifre gibi bilgiler bu kısımlarda taşınır.
///
/// Sıra: UseExceptionHandler'dan ÖNCE eklenir; böylece yakalanan hatalar 500 olarak loglanır
/// (sonra eklenseydi hata anında durum kodu henüz 200 görünürdü).
/// </summary>
public sealed partial class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var start = Stopwatch.GetTimestamp();
        try
        {
            await _next(context);
        }
        finally
        {
            var elapsedMs = Math.Round(Stopwatch.GetElapsedTime(start).TotalMilliseconds, 1);
            var path = context.Request.Path.Value ?? "/";

            LogRequest(
                _logger,
                LevelFor(context.Response.StatusCode, path),
                context.Request.Method,
                path,
                context.Response.StatusCode,
                elapsedMs,
                context.User.GetUserId()?.ToString() ?? "-",
                context.TraceIdentifier);
        }
    }

    /// <summary>5xx → Error, 4xx → Warning, sağlık kontrolleri → Debug (sürekli çağrılır, logu boğmasın), diğerleri → Information.</summary>
    internal static LogLevel LevelFor(int statusCode, string path) => statusCode switch
    {
        >= 500 => LogLevel.Error,
        >= 400 => LogLevel.Warning,
        _ when path.StartsWith("/health", StringComparison.OrdinalIgnoreCase) => LogLevel.Debug,
        _ => LogLevel.Information
    };

    [LoggerMessage(EventId = 1000,
        Message = "HTTP {Method} {Path} -> {StatusCode} ({ElapsedMs} ms) kullanıcı={UserId} iz={TraceId}")]
    private static partial void LogRequest(
        ILogger logger, LogLevel level, string method, string path, int statusCode,
        double elapsedMs, string userId, string traceId);
}
