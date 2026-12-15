# SecureWallet: API ve web arayüzü (wwwroot) tek imajda.

# ---- 1. aşama: derleme (SDK imajı büyüktür, derleme araçları burada kalır) ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Önce sadece proje dosyası kopyalanır: paketler değişmedikçe "restore" katmanı
# Docker önbelleğinden gelir ve sonraki derlemeler çok hızlanır.
COPY SecureWallet.Api.csproj ./
RUN dotnet restore SecureWallet.Api.csproj

COPY . .
RUN dotnet publish SecureWallet.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---- 2. aşama: çalışma (sadece ASP.NET çalışma zamanı; SDK ve kaynak kod son imaja girmez) ----
# Debian tabanlı imaj: QuestPDF'in yerel (native) kütüphaneleri Alpine'de sorun çıkarabiliyor.
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final

# curl: sağlık kontrolü (healthcheck) için; libfontconfig1: PDF dekonttaki yazı tipleri için.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl libfontconfig1 \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app/publish .

# Uygulama root olarak DEĞİL, .NET 8 imajlarındaki hazır "app" kullanıcısıyla çalışır:
# uygulamada bir açık bulunsa bile saldırgan konteynerde yönetici yetkisi kazanamaz.
USER $APP_UID

# .NET 8 imajları varsayılan olarak 8080 portunu dinler.
EXPOSE 8080
ENTRYPOINT ["dotnet", "SecureWallet.Api.dll"]
