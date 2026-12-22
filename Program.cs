using Microsoft.EntityFrameworkCore;
using SecureWallet.Api.Data;
using SecureWallet.Api.Extensions;
using SecureWallet.Api.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Bağlantı dizesi appsettings.json'da DEĞİL; user-secrets veya ortam değişkeninden gelir (bkz. SETUP.md)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection tanımlı değil. SETUP.md dosyasındaki user-secrets adımını uygula.");
}

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerWithJwt();

builder.Services.AddGlobalErrorHandling();
builder.Services.AddMoneyRateLimiting();
builder.Services.AddAuthRateLimiting();
builder.Services.AddWalletServices(builder.Configuration);
builder.Services.AddAuthServices();
builder.Services.AddWebClientCors(builder.Configuration);
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddNationalIdProtection(builder.Configuration);
builder.Services.AddAppHealthChecks();

var app = builder.Build();

// Docker'da tablolar uygulama açılırken oluşturulur (docker-compose.yml'da Database__MigrateOnStartup=true).
// Geliştirmede kapalı: orada migration'lar bilinçli olarak "dotnet ef database update" ile uygulanır.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}

app.UseRequestLogging();   // en dışta: hata yakalayıcının döndürdüğü 500 dahil her isteğin sonucunu loglar
app.UseExceptionHandler(); // sonraki tüm middleware'lerin hatalarını yakalar
app.UseMiddleware<SecurityHeadersMiddleware>(); // her yanıta tarayıcı güvenlik başlıkları (clickjacking, MIME tahmini)

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Web arayüzü (wwwroot): index.html, js ve css dosyaları API ile AYNI adresten sunulur.
// Aynı adres olduğu için tarayıcı CORS kontrolüne takılmaz; ayrı bir sunucu veya Docker servisi de gerekmez.
// Bu dosyalar herkese açıktır (gizli bilgi içermez); veriye erişim yine API'deki JWT kontrolünden geçer.
app.UseDefaultFiles(); // "/" isteğini wwwroot/index.html'e yönlendirir
app.UseStaticFiles(new StaticFileOptions
{
    // Tarayıcı dosyayı önbellekte tutar ama her açılışta sunucuya "değişti mi?" diye sorar (ETag).
    // Böylece yeni sürüm yayınlandıktan sonra eski app.js ile çalışmaya devam edilmez.
    OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache"
});

app.UseCors(CorsPolicies.WebClient); // web sitesinin API'yi çağırabilmesi için; kimlik doğrulamadan ÖNCE
app.UseAuthentication();             // token'ı okuyup kullanıcıyı tanır
app.UseAuthorization();              // [Authorize] olan uç noktalara kimliksiz isteği reddeder
app.UseRateLimiter();                // kimlik doğrulamadan sonra: limit kullanıcı başına uygulanır

app.MapControllers();
app.MapAppHealthChecks(); // /health/live ve /health/ready (Docker ve izleme için)

await app.RunAsync();