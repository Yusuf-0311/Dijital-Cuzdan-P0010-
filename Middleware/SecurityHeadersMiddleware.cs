namespace SecureWallet.Api.Middleware;

/// <summary>
/// Her yanıta tarayıcı güvenlik başlıklarını ekler.
/// index.html'deki Content-Security-Policy bir meta etiketidir ve tarayıcılar "frame-ancestors"
/// kuralını meta etiketinde uygulamaz. Sitenin başka bir sayfanın içine gömülüp kullanıcının
/// görmeden tıklatılması (clickjacking) bu yüzden burada, HTTP başlığıyla engellenir.
/// </summary>
public sealed class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next) => _next = next;

    public Task InvokeAsync(HttpContext context)
    {
        AddHeaders(context.Response.Headers);

        // Beklenmeyen bir hatada UseExceptionHandler yanıtı (başlıklar dahil) temizleyip 500 yazar.
        // Başlıklar bu yüzden yanıt gönderilmeden hemen önce bir kez daha eklenir.
        context.Response.OnStarting(() =>
        {
            AddHeaders(context.Response.Headers);
            return Task.CompletedTask;
        });

        return _next(context);
    }

    private static void AddHeaders(IHeaderDictionary headers)
    {
        // Sayfa iframe içinde açılamaz: eski tarayıcılar X-Frame-Options'a, yenileri frame-ancestors'a bakar.
        headers.XFrameOptions = "DENY";
        headers.ContentSecurityPolicy = "frame-ancestors 'none'";

        // Tarayıcı dosya türünü tahmin etmez: JSON yanıtı HTML ya da script gibi çalıştırılamaz.
        headers.XContentTypeOptions = "nosniff";

        // Başka bir siteye gidilirken bu sitenin adresi (ve içindeki bilgi) gönderilmez.
        headers["Referrer-Policy"] = "no-referrer";
    }
}
