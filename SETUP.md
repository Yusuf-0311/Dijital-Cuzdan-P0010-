# Yerel Kurulum

Şifreler repoya girmez. Her geliştirici kendi makinesinde aşağıdaki adımları uygular.

## 1) Veritabanını başlat
```bash
cp .env.example .env        # sonra .env içindeki POSTGRES_PASSWORD'ü değiştir
docker compose down         # eski (şifresi repoda olan) konteyner varsa temizler
docker compose up -d db     # sadece veritabanı; uygulamayı aşağıda "dotnet run" çalıştırır
```

## 2) Bağlantı dizesini user-secrets'a yaz
`<SIFRE>` yerine .env'deki POSTGRES_PASSWORD değerini yaz:
```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=SecureWalletDB;Username=wallet_admin;Password=<SIFRE>"
```

JWT imza anahtarı ile TC kimlik no özetinin anahtarı da aynı yerde tutulur. İkisi birbirinden farklı,
rastgele ve en az 32 karakter olmalıdır (üretmek için: `openssl rand -base64 48`); biri eksikse uygulama bilerek açılmaz:
```bash
dotnet user-secrets set "Jwt:Key" "<rastgele anahtar 1>"
dotnet user-secrets set "Security:NationalIdKey" "<rastgele anahtar 2>"
```

## 3) Tabloları oluştur ve çalıştır
```bash
dotnet tool install --global dotnet-ef --version 8.*   # bir kez
dotnet ef database update
dotnet run
```

## Docker ile tek komutta çalıştırma (veritabanı + API + web arayüzü)

Gereksinim: Docker Desktop. .NET SDK gerekmez.

```bash
cp .env.example .env     # POSTGRES_PASSWORD, JWT_KEY ve NATIONAL_ID_KEY değerlerini değiştir (anahtarlar en az 32 karakter)
docker compose up -d --build
```

- Web arayüzü: http://localhost:8080 (Swagger üretim modunda kapalıdır)
- Durum: `docker compose ps`. İki servis de birkaç saniye sonra `healthy` görünmeli.
- Loglar: `docker compose logs -f api`
- Durdurma: `docker compose down` (veriler `pgdata` biriminde kalır; silmek için `docker compose down -v`)
- Tablolar uygulama ilk açılışta oluşturulur (`Database__MigrateOnStartup`); ayrıca `dotnet ef database update` gerekmez.
- Bilgisayarda 5432 portu doluysa `.env`'e `DB_PORT=5434` gibi başka bir port yaz; 8080 doluysa `API_PORT`.
