# Yerel Kurulum

Şifreler repoya girmez. Her geliştirici kendi makinesinde aşağıdaki adımları uygular.

## 1) Veritabanını başlat
```bash
cp .env.example .env        # sonra .env içindeki POSTGRES_PASSWORD'ü değiştir
docker compose down         # eski (şifresi repoda olan) konteyner varsa temizler
docker compose up -d
```

## 2) Bağlantı dizesini user-secrets'a yaz
`<SIFRE>` yerine .env'deki POSTGRES_PASSWORD değerini yaz:
```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=SecureWalletDB;Username=wallet_admin;Password=<SIFRE>"
```

## 3) Migration uygula
```bash
dotnet ef database update
```

> JWT gizli anahtarı da aynı şekilde user-secrets ile tutulmalı:
> `dotnet user-secrets set "Jwt:Key" "<en az 32 karakterlik rastgele anahtar>"`

> TC kimlik no özetinin anahtarı da (JWT anahtarından farklı olmalı):
> `dotnet user-secrets set "Security:NationalIdKey" "<en az 32 karakterlik rastgele anahtar>"`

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
