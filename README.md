# SecureWallet: Dijital Cüzdan

[![CI](https://github.com/Yusuf-0311/Dijital-Cuzdan-P0010-/actions/workflows/ci.yml/badge.svg?branch=develop)](https://github.com/Yusuf-0311/Dijital-Cuzdan-P0010-/actions/workflows/ci.yml)
[![CodeQL](https://github.com/Yusuf-0311/Dijital-Cuzdan-P0010-/actions/workflows/codeql.yml/badge.svg?branch=develop)](https://github.com/Yusuf-0311/Dijital-Cuzdan-P0010-/actions/workflows/codeql.yml)
[![Quality gate status](https://sonarcloud.io/api/project_badges/measure?project=Yusuf-0311_Dijital-Cuzdan-P0010&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=Yusuf-0311_Dijital-Cuzdan-P0010)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=Yusuf-0311_Dijital-Cuzdan-P0010&metric=coverage)](https://sonarcloud.io/summary/new_code?id=Yusuf-0311_Dijital-Cuzdan-P0010)

Kullanıcıların hesap bakiyelerini yönetebildiği, birbirlerine para transferi yapabildiği, para yatırıp çekebildiği, faturalarını kurum ve abone numarasıyla sorgulayıp ödeyebildiği ve tüm işlem geçmişini dekontlarıyla görüntüleyebildiği bir dijital cüzdan uygulaması: ASP.NET Core Web API ve aynı adresten sunulan web arayüzü. `docker compose up` ile tek komutta çalışır.

Bu proje **Yapay Zeka ile Yazılım Geliştirme** dersi kapsamında geliştirilmiştir.

---

## İçindekiler

1. [Ekran görüntüleri](#ekran-görüntüleri)
2. [Özellikler](#özellikler)
3. [Kullanılan teknolojiler](#kullanılan-teknolojiler)
4. [Mimari](#mimari)
5. [Veri modeli](#veri-modeli)
6. [Kurulum](#kurulum)
7. [API uç noktaları](#api-uç-noktaları)
8. [Testler](#testler)
9. [Kod kalitesi ve güvenlik](#kod-kalitesi-ve-güvenlik)
10. [Yapay zeka kullanımı](#yapay-zeka-kullanımı)
11. [Karşılaşılan zorluklar ve çözümler](#karşılaşılan-zorluklar-ve-çözümler)
12. [Geliştirme süreci](#geliştirme-süreci)
13. [Ekip ve görev dağılımı](#ekip-ve-görev-dağılımı)

---

## Ekran görüntüleri

Görüntüler Docker ile çalışan uygulamadan (`http://localhost:8080`) alınmıştır. Kişi bilgileri, TC kimlik numarası ("Demo TC üret" ile üretildi) ve fatura kurumları kurgusaldır. Uygulamayı kendiniz çalıştırmak için bkz. [Kurulum](#kurulum).

| Giriş: TC kimlik no veya e-posta | Kayıt: "Demo TC üret" algoritmaya uyan bir TC üretir |
|---|---|
| ![Giriş ekranı](docs/ekran/01-giris.png) | ![Kayıt formu](docs/ekran/02-kayit.png) |
| **Ana sayfa:** bakiye, cüzdan numarası, aylık gelen/giden, günlük çıkış limiti | **Para yatır / çek** |
| ![Ana sayfa](docs/ekran/03-ana-sayfa.png) | ![Para yatırma ve çekme](docs/ekran/04-para-cek-yatir.png) |
| **Transfer:** alıcı doğrulanır; son alıcılar maskeli adla listelenir | **Alıcının ana sayfası:** gelen transfer |
| ![Transfer](docs/ekran/05-transfer.png) | ![Gelen transfer](docs/ekran/06-gelen-transfer.png) |
| **Fatura:** gecikmiş faturalar kırmızı; en eski fatura her zaman seçili | **PDF dekont:** abone no maskeli, tutar yazıyla |
| ![Fatura sorgulama ve ödeme](docs/ekran/07-fatura.png) | ![PDF dekont](docs/ekran/08-dekont.png) |
| **İşlem geçmişi:** tür ve tarih filtresi, her işlem için PDF dekont | |
| ![İşlem geçmişi](docs/ekran/09-gecmis.png) | |

---

## Özellikler

| Alan | Özellik |
|---|---|
| Hesap | Ad, soyad, TC kimlik no (algoritmayla doğrulanır), doğum tarihi (18 yaş), cep telefonu ve e-posta ile kayıt; TC kimlik no veya e-posta ile giriş; JWT ile kimlik doğrulama, şifrelerin hash'lenerek saklanması, şifre değiştirme, art arda 5 hatalı girişte geçici hesap kilidi |
| Oturum | Refresh token ile şifre sormadan oturum yenileme (her yenilemede yeni token), çalınan token'ın tespiti, çıkış |
| Cüzdan | Kayıtta otomatik cüzdan oluşturma, bakiye görüntüleme |
| Para hareketleri | Para yatırma, para çekme; çekme ve giden transferler için günlük çıkış limiti |
| Transfer | Cep telefonu, e-posta veya cüzdan numarası ile transfer; göndermeden önce maskeli alıcı onayı (`Yu*** Bı***`); son alıcılar listesi |
| Fatura ödeme | Tür → (elektrik/su/doğalgazda) şehir → kurum → abone no ile sorgulama; abone adı maskeli, ödenmemiş faturalar son ödeme tarihiyle, gecikmişler işaretli. En eskiden başlayarak bir veya birkaç fatura tek işlemle ödenir; tutar sunucuda hesaplanır, aynı fatura iki kez ödenemez. Sık kullanılan ödemeler kaydedilir |
| Geçmiş | Sayfalı işlem geçmişi; tip ve tarih aralığına göre filtreleme; karşı taraf ve işlem sonrası bakiye bilgisi |
| Dekont | Referans numarasıyla işlem detayı ve PDF dekont (yalnızca işlemin tarafları görebilir) |
| Denetim | Tüm para hareketleri IP adresiyle birlikte denetim kaydına (audit log) yazılır |
| Web arayüzü | Giriş/kayıt, ana sayfa (bakiye, cüzdan numarası, aylık gelen/giden, günlük limit), yatır/çek, transfer, faturalar, geçmiş ve PDF dekont, şifre değiştirme |

## Kullanılan teknolojiler

| Katman | Teknoloji |
|---|---|
| Platform | .NET 8, ASP.NET Core Web API |
| Veritabanı | PostgreSQL 15 (Docker) |
| ORM | Entity Framework Core 8 (Code-First, migration'lar) |
| Kimlik doğrulama | JWT Bearer (15 dk) + refresh token (7 gün, rotation) |
| Web arayüzü | HTML, CSS, JavaScript (çatısız); API ile aynı adresten sunulur (`wwwroot`) |
| PDF | QuestPDF |
| Paketleme | Docker (çok aşamalı imaj), Docker Compose |
| Test | xUnit, Testcontainers (gerçek PostgreSQL ile entegrasyon testi), coverlet |
| CI / Kalite | GitHub Actions, SonarCloud, CodeQL, Dependabot |
| API dokümantasyonu | Swagger / OpenAPI |

## Mimari

Katmanlı mimari kullanılmıştır. Her katman yalnızca bir alt katmana bağımlıdır.

```mermaid
flowchart TD
    Client[Web arayüzü wwwroot / Swagger] -->|HTTP + JWT| MW
    subgraph API[SecureWallet.Api]
        MW[Middleware<br/>Hata yakalama · Kimlik doğrulama · Hız sınırı]
        MW --> C[Controllers<br/>Auth · Wallet · Transfer · Payment]
        C -->|DTO| S[Services<br/>WalletService · TransferService · PaymentService · AuditService]
        S --> DB[(AppDbContext<br/>EF Core)]
    end
    DB --> PG[(PostgreSQL)]
```

| Katman | Sorumluluk | Klasör |
|---|---|---|
| Controllers | HTTP isteğini alır, kullanıcı Id'sini JWT'den okur, servisi çağırır, sonucu HTTP koduna çevirir. İş mantığı içermez. | `Controllers/` |
| DTO'lar | API'nin dışarıya açtığı veri şekilleri. Veritabanı varlıkları (ör. `PasswordHash`) asla doğrudan dönülmez. | `Dtos/` |
| Services | Tüm iş kuralları: tutar doğrulama, bakiye kontrolü, transfer, eşzamanlılık, audit. Arayüzler (`IWalletService` vb.) üzerinden kullanılır; bu sayede test edilebilir. | `Services/` |
| Data | `AppDbContext`: tablo yapılandırması, kısıtlar, index'ler, örnek veri. EF Core'un `DbContext`'i Unit of Work görevi görür; ayrıca bir Repository katmanı eklenmemiştir (bkz. aşağıdaki karar). | `Data/` |
| Models | Veritabanı varlıkları | `Models/` |

**Önemli tasarım kararları**

- **Repository katmanı yok.** `DbContext` zaten Unit of Work + Repository desenini uyguluyor. Üzerine bir katman daha eklemek kod tekrarına yol açacaktı. Servisler gerçek PostgreSQL'e karşı entegrasyon testleriyle test ediliyor.
- **Hatalar exception ile değil `ServiceResult<T>` ile dönülüyor.** "Yetersiz bakiye" gibi beklenen durumlar hata değil, iş sonucudur. Controller bunu 400/404/409/422 gibi doğru HTTP koduna çevirir. Beklenmeyen hatalar `GlobalExceptionHandler`'a düşer.
- **Para için `decimal(18,2)`.** `float/double` kuruş hatası üretir.
- **Finansal kayıtlar silinmez.** İşlemlerin cüzdanlara bağlantısı `ON DELETE RESTRICT`.

### Para transferi akışı

```mermaid
sequenceDiagram
    participant C as İstemci
    participant T as TransferController
    participant S as TransferService
    participant D as PostgreSQL
    C->>T: POST /api/transfers {recipient, amount}
    T->>S: TransferAsync(userId(JWT), request)
    S->>S: Tutar doğrula, alıcıyı telefon/e-posta/cüzdan no ile bul
    S->>D: Gönderen + alıcı cüzdanı oku (xmin sürümüyle)
    S->>S: Bakiye, para birimi, kendine transfer kontrolü
    S->>D: TEK transaction: 2 bakiye güncelle + işlem kaydı + audit
    alt Cüzdan arada değiştiyse (xmin uyuşmadı)
        D-->>S: DbUpdateConcurrencyException
        S->>D: Güncel bakiyeyle baştan dene (en fazla 3 kez)
    end
    S-->>T: ServiceResult<TransactionDto>
    T-->>C: 200 + dekont / 4xx + ProblemDetails
```

## Veri modeli

```mermaid
erDiagram
    Users ||--|| Wallets : "sahiptir"
    Wallets ||--o{ Transactions : "gönderen"
    Wallets ||--o{ Transactions : "alıcı"
    Billers ||--o{ Transactions : "ödenen kurum"
    Users ||--o{ SavedPayments : "kaydeder"
    Billers ||--o{ SavedPayments : "kurum"
    Billers ||--o{ PaidBills : "kurum"
    Transactions ||--o{ PaidBills : "kapatır"
    Users ||--o{ AuditLogs : "işlem yapar"
    Users ||--o{ RefreshTokens : "oturum"

    Users {
        int Id PK
        varchar FirstName
        varchar LastName
        varchar NationalIdHash UK "HMAC-SHA256, TC düz saklanmaz"
        varchar NationalIdLast2
        date BirthDate
        varchar Phone UK
        varchar Email UK
        varchar PasswordHash
        int FailedLoginCount
        timestamptz LockedUntil
        timestamptz CreatedAt
    }
    RefreshTokens {
        int Id PK
        int UserId FK
        varchar TokenHash UK "SHA-256, token düz saklanmaz"
        timestamptz ExpiresAt
        timestamptz RevokedAt
        varchar ReplacedByTokenHash
    }
    Wallets {
        int Id PK
        int UserId FK, UK
        numeric Balance "CHECK >= 0"
        varchar Currency
        xid xmin "eşzamanlılık"
    }
    Transactions {
        int Id PK
        varchar ReferenceNo UK
        varchar Type
        varchar Status
        int SenderWalletId FK
        int ReceiverWalletId FK
        int BillerId FK
        numeric Amount "CHECK > 0"
        numeric SenderBalanceAfter
        numeric ReceiverBalanceAfter
        timestamptz CreatedAt
    }
    Billers {
        int Id PK
        varchar Name UK
        varchar ShortName
        varchar Category
        varchar City
        varchar SubscriberNoLabel
    }
    PaidBills {
        int Id PK
        int BillerId FK
        varchar SubscriberNo
        int Period "yyyyMM"
        numeric Amount "CHECK > 0"
        int TransactionId FK
        timestamptz PaidAt
    }
    SavedPayments {
        int Id PK
        int UserId FK
        int BillerId FK
        varchar SubscriberNo
        varchar Nickname
        int UsageCount
    }
    AuditLogs {
        int Id PK
        int UserId
        varchar Action
        varchar IpAddress
        jsonb Details
        timestamptz Timestamp
    }
```

Veritabanı, servis katmanı atlansa bile hatalı veriyi reddeder (savunma derinliği):

| Kısıt | Amaç |
|---|---|
| `CK_Wallets_Balance_NonNegative` | Bakiye eksiye düşemez |
| `CK_Transactions_Amount_Positive` | Sıfır veya negatif tutarlı işlem olamaz |
| `CK_Transactions_Type_Wallets` | Yatırmada sadece alıcı, çekme/ödemede sadece gönderen, transferde ikisi de dolu ve farklı olmalı |
| `CK_Transactions_Payment_Biller` | Ödemede kurum ve abone no zorunlu |
| Unique: `PaidBills (BillerId, SubscriberNo, Period)` | Aynı fatura iki kez ödenemez; aynı anda gelen iki ödemenin ikincisi reddedilir, para düşmez |
| Unique: `Email`, `Phone`, `NationalIdHash`, `ReferenceNo`, `Wallets.UserId` | Tekrarlı kayıt engeli (aynı TC/telefonla ikinci hesap açılamaz; TC'siz eski hesapların NULL değerleri çakışmaz) |

## Kurulum

### Docker ile tek komut (önerilen)

Gereksinim: Docker. .NET SDK gerekmez.

```bash
git clone https://github.com/Yusuf-0311/Dijital-Cuzdan-P0010-.git
cd Dijital-Cuzdan-P0010-
cp .env.example .env            # POSTGRES_PASSWORD, JWT_KEY ve NATIONAL_ID_KEY'i değiştir (anahtarlar en az 32 karakter)
docker compose up -d --build
```

`.env` için rastgele anahtar üretmek: `openssl rand -base64 48` (iki anahtar için ayrı ayrı çalıştırın). Windows'ta kullanılacak PowerShell komutu `.env.example` içinde yazılıdır. Anahtarlar değiştirilmezse uygulama bilerek açılmaz.

Uygulama: **http://localhost:8080**. Veritabanı tabloları ilk açılışta oluşturulur. `docker compose ps` ile iki servisin `healthy` olduğu görülür.

### Geliştirme ortamı

Gereksinimler: .NET 8 SDK, Docker.

```bash
git clone https://github.com/Yusuf-0311/Dijital-Cuzdan-P0010-.git
cd Dijital-Cuzdan-P0010-

# 1) Veritabanı şifresini belirle (bu dosya git'e girmez)
cp .env.example .env            # POSTGRES_PASSWORD, JWT_KEY ve NATIONAL_ID_KEY'i düzenle
docker compose up -d db

# 2) Bağlantı dizesini user-secrets'a yaz (<SIFRE> = .env'deki şifre)
dotnet user-secrets set "ConnectionStrings:DefaultConnection" \
  "Host=localhost;Port=5432;Database=SecureWalletDB;Username=wallet_admin;Password=<SIFRE>"
dotnet user-secrets set "Jwt:Key" "<en az 32 karakterlik rastgele anahtar>"
dotnet user-secrets set "Security:NationalIdKey" "<en az 32 karakterlik, Jwt:Key'den farklı rastgele anahtar>"

# 3) Tabloları oluştur ve çalıştır
dotnet tool install --global dotnet-ef --version 8.*   # bir kez
dotnet ef database update
dotnet run
```

Web arayüzü: `https://localhost:<port>/`, Swagger: `https://localhost:<port>/swagger` (port `Properties/launchSettings.json` içinde).

Ayrıntılar için [SETUP.md](SETUP.md) dosyasına bakın.

## API uç noktaları

Tüm cüzdan uç noktaları `Authorization: Bearer <token>` ister. Para hareketi yapan uç noktalarda kullanıcı başına dakikada 10, fatura sorgulama ve alıcı doğrulamada dakikada 30 istek sınırı vardır.

| Metot | Yol | Açıklama |
|---|---|---|
| POST | `/api/auth/register` | Kayıt (cüzdan otomatik oluşur) `{ "firstName": "Ali", "lastName": "Yılmaz", "nationalId": "10000000146", "birthDate": "1999-03-14", "phone": "0532 123 45 67", "email": "ali@ornek.com", "password": "..." }`. Geçersiz TC, 18 yaş altı veya hatalı telefonda 400; aynı TC/telefon/e-postada 409 |
| POST | `/api/auth/login` | `{ "identifier": "<TC kimlik no veya e-posta>", "password": "..." }` (11 haneli sayıysa TC, değilse e-posta). `accessToken` (JWT, 15 dk) ve `refreshToken` (7 gün) döner. Hatalı bilgide 401, kilitli hesapta 423 |
| POST | `/api/auth/refresh` | `{ "refreshToken": "..." }` ile yeni access token ve **yeni** refresh token alınır; eskisi geçersiz olur. Token gerekmez |
| POST | `/api/auth/logout` | Kullanıcının bütün refresh token'larını iptal eder (204) |
| POST | `/api/auth/change-password` | Şifre değiştirir (204); bütün oturumlar kapatılır. Mevcut şifre yanlışsa 400 |
| GET | `/api/wallet` | Cüzdan, bakiye ve cüzdan numarası (`SW 0000 0422`) |
| GET | `/api/wallet/summary` | Ana sayfa özeti: bakiye, son 5 işlem, bu ayın gelen/giden toplamı |
| POST | `/api/wallet/deposit` | Para yatır `{ "amount": 100, "description": "..." }` |
| POST | `/api/wallet/withdraw` | Para çek |
| GET | `/api/wallet/limits` | Günlük çıkış limiti: limit, bugün kullanılan, kalan, sıfırlanma zamanı |
| GET | `/api/wallet/transactions` | Geçmiş. `?type=Payment&from=2026-11-01&to=2026-11-30&page=1&pageSize=20` |
| GET | `/api/wallet/transactions/{referenceNo}` | Dekont |
| GET | `/api/wallet/transactions/{referenceNo}/pdf` | Dekontu PDF olarak indir (karşı taraf ve abone no maskeli, bakiye yazılmaz) |
| GET | `/api/transfers/recipient?query=` | Alıcıyı doğrula (maskeli ad); cep telefonu, e-posta veya cüzdan numarası |
| POST | `/api/transfers` | Transfer `{ "recipient": "ali@ornek.com", "amount": 50 }`; alıcı cep telefonu (`"0532 123 45 67"`) veya cüzdan numarası (`"SW 0000 0422"`) da olabilir |
| GET | `/api/transfers/recent-recipients` | Son alıcılar |
| GET | `/api/payments/categories` | Fatura türleri ve şehir seçimi gerekip gerekmediği (`requiresCity`) |
| GET | `/api/payments/cities?category=Water` | Kategoride kurumu olan şehirler |
| GET | `/api/payments/billers` | Kurumlar. `?category=Water&city=Hatay` |
| POST | `/api/payments/inquiry` | Fatura sorgula `{ "billerId": 12, "subscriberNo": "1000002" }`: maskeli abone adı, ödenmemiş faturalar (en eski önce, `isOverdue`), toplam. Kayıt yoksa 404 |
| POST | `/api/payments/pay-bills` | Seçilen faturaları öde `{ "billerId": 12, "subscriberNo": "1000002", "billIds": [202609, 202610], "saveForLater": true, "nickname": "Ev suyu" }`. Tutar gönderilmez, faturalardan hesaplanır |
| GET | `/api/payments/saved` | Kayıtlı ödemeler (en çok kullanılan önce) |
| POST | `/api/payments/saved` | Kayıtlı ödeme ekle |
| DELETE | `/api/payments/saved/{id}` | Kayıtlı ödemeyi sil |

Abone numarası sorguda URL'de değil istek gövdesinde gider; böylece istek loglarına kişisel veri düşmez.

### Demo verisi

Kurumlar ve faturalar **kurgusaldır**; gerçek kurumlarla ilgisi yoktur. Gerçek bir uygulamada faturalar kurumun kendi servisinden sorgulanırdı; bu projede kurum sistemi `DemoBillProvider` ile taklit edilir, cüzdan yalnızca hangi faturaların ödendiğini (`PaidBills`) tutar.

| Kategori | Kurumlar | Abone no biçimi |
|---|---|---|
| Elektrik | Ankara AKEDAŞ, İstanbul BKEDAŞ, İzmir EKEDAŞ, Hatay AMEDAŞ | 7 hane |
| Su | Ankara AKSU, İstanbul MKSU, İzmir KÖSKİ, Hatay AVSU | 7 hane |
| Doğalgaz | Ankara AKGAZ, İstanbul MARGAZ, İzmir KORGAZ, Hatay AMGAZ | 7 hane |
| İnternet | HızlıNet, FiberYol, Anadolu Net, Kuzey Telekom | 7 hane |
| GSM | Mavi Mobil, Yıldız GSM, Turuncu Telekom | 5 ile başlayan 10 hane |
| Eğitim | Asi Vadisi Ü., Kızılırmak Teknik Ü., Ege Kıyı Ü., Marmara Bilim Ü. | 8 haneli öğrenci no |

Sonucu abone numarasının **son hanesi** belirler:

| Son hane | Örnek (elektrik / GSM / öğrenci) | Sonuç |
|---|---|---|
| 1 | `1000001` / `5321000001` / `20231001` | 1 güncel fatura |
| 2 | `1000002` / `5321000002` / `20231002` | 2 gecikmiş + 1 güncel fatura |
| 3 | `1000003` / `5321000003` / `20231003` | Borç bulunamadı |
| Diğer | `9999999` / `5329999999` / `20239999` | "Böyle bir abone kaydı bulunmuyor." (üniversitede: "Bu üniversitede aktif öğrenci kaydı bulunamadı.") |

Fatura dönemi bir önceki aydır, son ödeme tarihi dönemden sonraki ayın 26'sıdır. Bu yüzden ayın 27'sinden ay sonuna kadar tablodaki "güncel" faturanın da süresi geçmiş olur ve gecikmiş görünür. Tutar ve abone adı kurum + abone no + dönemden hesaplanır; her sorguda aynı çıkar. Ödenen faturalar kalıcıdır; demoyu baştan göstermek için başka bir abone no (ör. `1000012`) kullanılabilir.

Hata yanıtları RFC 7807 `ProblemDetails` biçimindedir:

| Kod | Durum |
|---|---|
| 400 | Geçersiz tutar, eksik alan, kendine transfer |
| 401 | Token yok / geçersiz |
| 404 | Cüzdan, alıcı, kurum veya işlem bulunamadı |
| 409 | Eşzamanlı işlem çakışması, tekrarlı kayıt |
| 422 | Yetersiz bakiye, para birimi uyuşmazlığı, limit aşımı |
| 423 | Hesap geçici olarak kilitli (art arda 5 hatalı giriş) |
| 429 | Hız sınırı aşıldı |
| 500 | Beklenmeyen hata (detay sızdırılmaz, `traceId` döner) |

### Sağlık kontrolü ve loglama

| Yöntem | Yol | Açıklama |
|---|---|---|
| GET | `/health/live` | Uygulama ayakta mı? Bağımlılıklara bakmaz. Token gerekmez. |
| GET | `/health/ready` | İstek almaya hazır mı? Veritabanı bağlantısını da kontrol eder. Sağlıksızsa 503. Token gerekmez. |

Yanıt yalnızca durum bilgisi içerir (`{"status":"Healthy","checks":[{"name":"database","status":"Healthy",...}]}`); hata ayrıntısı ve bağlantı bilgisi yazılmaz.

Her istek tek satırla loglanır: yöntem, yol, durum kodu, süre, kullanıcı Id'si ve `traceId`. `traceId`, hata yanıtındaki `ProblemDetails.traceId` ile aynıdır; bir hatanın log kaydı doğrudan bulunur. İstek gövdesi ve sorgu dizesi kişisel veri (e-posta, şifre) taşıyabildiği için loglanmaz.

## Testler

```bash
dotnet test tests/SecureWallet.Api.Tests
```

Docker çalışıyor olmalıdır. Testler kendi geçici PostgreSQL konteynerlerini başlatır, geliştirme veritabanınıza dokunmaz.

| Test grubu | Ne doğrular |
|---|---|
| `Unit/TransactionRulesTests` | Tutar ve abone no doğrulama, isim maskeleme, referans no formatı |
| `Integration/WalletServiceTests` | Yatırma, çekme, yetersiz bakiye, geçmiş filtreleme ve sayfalama, dekont gizliliği |
| `Integration/TransferServiceTests` | E-posta/telefonla transfer, kendine transfer, yetersiz bakiye, para birimi uyuşmazlığı, son alıcılar |
| `Integration/PaymentServiceTests` | Şehir/kurum listeleri, fatura sorgulama (maskeli ad, gecikmiş fatura, borç yok, kayıt yok), en eskiden başlayarak ödeme, aynı faturanın iki kez ve aynı anda ödenememesi, yetersiz bakiye, kayıtlı ödemeler |
| `Unit/DemoBillProviderTests` | Abone no biçimleri, son haneye göre senaryolar, dönem ve son ödeme tarihi (yıl geçişi dahil), tutarların her sorguda aynı çıkması |
| `Unit/PersonalDataRulesTests`, `Integration/AuthServiceTests`, `Integration/AuthLoginTests` | TC algoritması, telefon biçimi, 18 yaş, ad maskeleme, TC'nin HMAC özetiyle saklanması; TC ile kayıt ve giriş, aynı TC/telefonla ikinci hesabın reddi, TC'nin loglara yazılmaması |
| `Integration/RefreshTokenTests`, `Unit/TokenServiceTests`, `Unit/JwtSetupTests` | Token'ın yalnızca özetinin saklanması, her yenilemede eskisinin iptali, iptal edilmiş token tekrar gelince bütün oturumların kapanması; JWT imzası ve süresi, eksik veya kısa anahtarla uygulamanın açılmaması |
| `Integration/AccountLockoutTests`, `Integration/ChangePasswordTests`, `Integration/AuthControllerTests` | 5 hatalı girişte kilit (paralel denemeler dahil), kilit süresi dolunca giriş; şifre değiştirme; HTTP kodları |
| `Integration/DailyLimitTests`, `Unit/DailyLimitRulesTests` | Çekme ve transferin ortak limiti, faturanın sayılmaması, paralel isteklerle limitin aşılamaması, günün Türkiye saatiyle başlaması |
| `Integration/WalletNumberFlowTests`, `Unit/WalletNumberTests` | Cüzdan numarasıyla transfer, kontrol hanesi tutmayan numaranın başka cüzdana gitmemesi |
| `Integration/WalletSummaryTests` | Ana sayfa özeti: son 5 işlem ve aylık toplamlar |
| `Integration/ReceiptPdfTests`, `Unit/ReceiptPdfGeneratorTests`, `Unit/AmountInWordsTests` | PDF dekontu yalnızca tarafların indirebilmesi, karşı taraf ve abone no maskesi, dekontta bakiye olmaması, tutarın yazıyla doğru yazılması |
| `Integration/HealthCheckTests`, `Unit/HealthEndpointTests`, `Unit/RequestLoggingMiddlewareTests` | Veritabanı yokken 503 dönülmesi, hata ayrıntısının sızmaması; sorgu dizesinin loglanmaması |
| `Unit/AuthRateLimitTests`, `Unit/CorsExtensionsTests`, `Unit/RegisterRequestValidationTests` | IP başına giriş sınırı, yalnızca izinli adreslere CORS, kayıt formunun alan kuralları |
| `Integration/ConcurrencyTests` | Aynı anda iki çekimde bakiyenin bozulmaması, paralel yatırmalarda kayıp güncelleme olmaması, karşılıklı transferlerde toplam paranın korunması |
| `Integration/DatabaseConstraintTests` | Negatif bakiye, sıfır tutar, alıcısız transfer, kurumsuz ödeme ve tekrarlı e-postanın veritabanınca reddedilmesi |
| `Integration/ControllerTests` | Uç noktaların tamamı: kimliksiz istekte 401, başarılı akışlar, hata kodları (400/404/422) |
| `Unit/ServiceResultExtensionsTests` | Her servis hata kodunun doğru HTTP durum koduna çevrilmesi |
| `Unit/GlobalExceptionHandlerTests` | Beklenmeyen hatada 500 dönülmesi ve SQL/hata detayının istemciye sızmaması |
| `Unit/RequestDtoTests` | Zorunlu sayısal alan eksik gönderildiğinde isteğin reddedilmesi (under-posting) |
| `Unit/SecurityHardeningTests` | Her yanıta (500 hataları dahil) tarayıcı güvenlik başlıklarının eklenmesi, alıcı doğrulama ucunun hız sınırına bağlı olması |
| `Unit/ClaimsPrincipalExtensionsTests`, `Unit/ServiceCollectionExtensionsTests` | JWT'den kullanıcı Id'si okuma; tüm servis kayıtlarının eksiksiz olması |

Neden InMemory veritabanı değil? CHECK kısıtları, unique index'ler, `xmin` eşzamanlılık kontrolü ve transaction davranışı yalnızca gerçek PostgreSQL'de çalışır. Bu yüzden entegrasyon testleri Testcontainers ile gerçek PostgreSQL'e karşı çalıştırılır.

## Kod kalitesi ve güvenlik

| Araç | Ne yapar | Nerede |
|---|---|---|
| SonarCloud | Teknik borç, kod kokuları, tekrar, test kapsamı | `.github/workflows/sonarcloud.yml` |
| CodeQL | Statik güvenlik açığı taraması (SQL injection, vb.) | `.github/workflows/codeql.yml` |
| Dependabot | Güvenlik açığı olan bağımlılıklar için otomatik güncelleme PR'ı | `.github/dependabot.yml` |
| `dotnet list package --vulnerable` | Açıklı paket varsa CI'ı kırar | `.github/workflows/ci.yml` |

**Durum:** SonarCloud kurulduktan sonra kod değiştiren her PR, kalite kapısı (yeni kodda en az %80 test kapsamı, yeni sorun yok) ve CodeQL geçmeden birleştirilmedi; örneğin web arayüzü PR'ı (#47) kapıdan geçemeyince düzeltildi. Güncel değerler sayfanın başındaki rozetlerdedir. İlk analizde 12 sorun ve %71,8 kapsam vardı; nasıl kapatıldığı aşağıdaki "Zorluklar" bölümünde (9-12. maddeler).

Uygulanan güvenlik önlemleri:

- **Gizli bilgiler repoda yok.** Veritabanı şifresi `.env` ve `dotnet user-secrets` ile tutulur. `.env`, `bin/`, `obj/` `.gitignore`'da.
- **TC kimlik no düz metin saklanmaz (KVKK).** Aramak için HMAC-SHA256 özeti, ekranda göstermek için sadece son 2 hanesi tutulur. Sadece SHA-256 yetmezdi: 11 haneli bir sayının bütün olasılıkları denenip özet çözülebilir; HMAC'in gizli anahtarı (`Security:NationalIdKey`) veritabanında değil, user-secrets / `.env`'dedir. TC'nin tamamı loglara ve denetim kaydına yazılmaz (`*********34`). Kayıtta TC algoritmayla doğrulanır; "bu bilgilerle hesap var" mesajı hangi bilginin (TC, telefon, e-posta) kayıtlı olduğunu söylemez.
- **Şifreler hash'lenerek saklanır**, düz metin tutulmaz (PBKDF2 + tuz). Kayıtlı olmayan e-postayla girişte de sahte bir doğrulama yapılır: cevap süresinden hangi e-postaların kayıtlı olduğu anlaşılamaz.
- **Hesap kilidi.** Art arda 5 hatalı girişte hesap 15 dakika kilitlenir (423). Sayaç tek bir SQL `UPDATE` ile artırılır; paralel isteklerle sınır aşılamaz.
- **Refresh token güvenliği.** Veritabanında token'ın kendisi değil SHA-256 özeti saklanır. Her yenilemede eski token iptal edilir (rotation); iptal edilmiş bir token tekrar gelirse token çalınmış sayılır ve kullanıcının bütün oturumları kapatılır. Çıkışta ve şifre değişikliğinde de bütün oturumlar kapatılır.
- **Yetkilendirme sunucu tarafında yapılır.** Kullanıcı Id'si her zaman JWT'den okunur. İstemci "kimin cüzdanından" para çıkacağını seçemez.
- **Yatay yetki yükseltmeye karşı koruma.** Başkasının dekontu veya kayıtlı ödemesi istendiğinde "bulunamadı" döner (403 bile dönülmez, kaynağın varlığı sızdırılmaz).
- **Eşzamanlılık güvenliği.** PostgreSQL `xmin` ile optimistic concurrency, deadlock ve çakışmada otomatik yeniden deneme.
- **Atomiklik.** Bakiye güncellemeleri, işlem kaydı ve audit kaydı tek veritabanı transaction'ında yazılır.
- **Girdi doğrulama.** Tutar (pozitif, en fazla 2 ondalık, üst limit), açıklama uzunluğu, abone no formatı. Zorunlu sayısal alanlar `[JsonRequired]`: gönderilmezse sessizce `0` kabul edilmez, 400 döner (under-posting koruması).
- **SQL injection yok.** Tüm sorgular EF Core üzerinden parametreli.
- **Hata detayı sızdırılmaz.** `GlobalExceptionHandler` stack trace yerine genel mesaj ve `traceId` döner.
- **Hız sınırı (rate limiting).** Para hareketlerinde kullanıcı başına, giriş/kayıt/token yenilemede IP başına dakikada 10 istek. Maskeli ad döndüren fatura sorgusu ve transfer alıcısı doğrulamada kullanıcı başına dakikada 30 istek: abone no veya sıralı cüzdan numaraları denenerek toplu isim toplanması zorlaşır.
- **Web arayüzü.** Access token sadece bellekte, refresh token sekmeye özel `sessionStorage`'da tutulur. API'den gelen metin sayfaya `innerHTML` ile yazılmaz (XSS'e karşı) ve sayfada Content-Security-Policy vardır. Transferde para, kullanıcının doğrulayıp maskeli adını gördüğü cüzdana gider. Sunucu her yanıta `X-Frame-Options: DENY`, `Content-Security-Policy: frame-ancestors 'none'`, `X-Content-Type-Options: nosniff` ve `Referrer-Policy: no-referrer` başlıklarını ekler (`SecurityHeadersMiddleware`): site başka bir sayfanın içine gömülüp kullanıcıya fark ettirmeden tıklatılamaz (clickjacking).
- **Docker.** Uygulama konteynerde root olmayan kullanıcıyla çalışır; gizli bilgiler imaja değil `.env` üzerinden ortam değişkenine girer.
- **Günlük çıkış limiti.** Para çekme ve giden transferlerin toplamı günde 100.000 TRY'yi aşamaz (`WalletLimits:DailyOutgoingLimit` ayarı). Gün, Türkiye saatiyle 00:00'da sıfırlanır. Hesap ele geçirilse bile cüzdan bir günde boşaltılamaz. Eşzamanlı isteklerde limit, mevcut `xmin` + yeniden deneme mekanizmasıyla korunur.
- **Alıcı onayında isim maskeleme.** Transferden önce alıcının yalnızca maskeli adı görünür (`Yu*** Bı***`); telefon veya e-posta sorgulanarak tam ad öğrenilemez. Transfer tamamlandıktan sonra iki taraf birbirinin tam adını işlem geçmişinde görür; PDF dekontta ad yine maskelidir.
- **Denetim kaydı.** Her para hareketi IP ile `AuditLogs`'a yazılır.

**Bilinçli tavizler (demo kapsamı)**

- **Para yatırma** gerçek bir ödeme altyapısına (kart, banka) bağlı değildir: tutar doğrulanıp bakiyeye eklenir (işlem başına en fazla 1.000.000 TRY). Gerçek bir sistemde bakiye, ödeme sağlayıcısının onayından sonra artırılır.
- **Fatura kurumları ve borçlar** demo verisidir (bkz. "Demo verisi").
- **HTTPS:** Docker'daki uygulama yerel demo için HTTP ile çalışır. Gerçek kurulumda önüne TLS sonlandıran bir ters proxy konur ve HSTS açılır; o durumda hız sınırının gerçek istemci IP'sini görmesi için `ForwardedHeaders` da yalnızca o proxy'ye güvenecek şekilde ayarlanır.
- **Çıkış:** Çıkıştan veya şifre değişikliğinden sonra refresh token'lar hemen iptal edilir; elde kalan access token ise sunucuda saklanmadığı için en fazla 15 dakika daha geçerlidir.
- **Transfer sonrası ad:** İşlem geçmişinde karşı tarafın tam adı göründüğü için, çok küçük bir tutar gönderen biri de alıcının tam adını öğrenebilir. Kullanıcı parasının kime gittiğini görebilsin diye bilerek böyle bırakıldı; transferler dakikada 10 istekle sınırlıdır ve her biri denetim kaydına yazılır.
- **Hesap kilidi** bilerek tetiklenebilir; etkisi ve azaltma yolları 13. zorlukta.

## Yapay zeka kullanımı

> Bu bölüm dersin değerlendirme kriteri gereği yapay zekanın projede **nasıl** kullanıldığını açıkça belirtir. Ürünün kendisinde yapay zeka özelliği yoktur; yapay zeka **geliştirme aracı** olarak kullanılmıştır.

| Araç | Kim | Ne için kullanıldı |
|---|---|---|
| Claude (Anthropic) | Yusuf | Mevcut kodun incelenmesi ve eksiklerin tespiti; veritabanı şemasının güçlendirilmesi (FK, CHECK kısıtları, index'ler, eşzamanlılık); servis katmanı ve controller'ların ilk taslağı; test senaryolarının çıkarılması; CI/kalite araçlarının yapılandırılması; günlük limit, PDF dekont ve cüzdan numarası; fatura sorgulama API'si ve demo veri kuralları; Kadir'in PR'larının incelenmesi; teslim öncesi güvenlik incelemesi; README taslağı |
| Claude (Anthropic) | Kadir | Refresh token tasarımı ve testleri (rotation, çalınma tespiti, atomik iptal); web arayüzü; Docker paketleme; TC kimlik no ile kayıt/giriş (TC algoritması, HMAC ile saklama, veri koruyan migration) ve testleri; Dependabot PR'larındaki derleme hatasının (CS1705) analizi; README'nin güvenlik, kurulum ve zorluk bölümleri |

**Nasıl çalıştık**

1. Önce görev tanımını ve mevcut kodu yapay zekaya verip inceleme istedik. Ortaya çıkan bulgular (repoda açık veritabanı şifresi, `bin/obj` klasörlerinin repoda olması, işlem tablosunda foreign key ve kısıt olmaması, eşzamanlı isteklerde bakiye bozulma riski) öncelik sırasıyla düzeltildi.
2. Yapay zekanın ürettiği kod doğrudan kabul edilmedi. Her değişiklik yerelde derlendi, migration'lar gerçek veritabanına uygulanıp `psql` ile tablo yapısı kontrol edildi.
3. Üretilen kodda hatalar da çıktı ve bunlar düzeltildi (bkz. "Zorluklar" bölümündeki 2, 3, 8 ve 10. maddeler). Bu, yapay zeka çıktısının mutlaka doğrulanması gerektiğini gösterdi.
4. Kritik iş kuralları (yetersiz bakiye, eşzamanlı çekim, başkasının verisine erişim) otomatik testlerle güvence altına alındı.
5. Yapay zekanın yazdığı kod her PR'da **bağımsız araçlarla** (CodeQL, SonarCloud) tekrar denetlendi. Araçların önerileri de körü körüne uygulanmadı: her bulgu tek tek değerlendirildi, biri yanlış alarm olarak gerekçesiyle bastırıldı (11. madde).

**Değerlendirmemiz**

- **Faydalı olduğu yerler:** gözden kaçan güvenlik sorunlarını bulma, PostgreSQL'e özgü özellikleri (`xmin`, `jsonb`) önerme, tekrarlayan kodu hızlı yazma, test senaryosu çıkarma.
- **Dikkat gerektiren yerler:** EF Core'un ürettiği migration'ın PostgreSQL'de çalışmayacağını önceden öngörememesi gibi ortama özgü hatalar; testlerde kaynak kapatmayı unutmak (CodeQL yakaladı); API girdilerinde eksik alan koruması (SonarCloud yakaladı). Yapay zeka kodu çalıştırıp test edemediği için doğrulama sorumluluğu tamamen bizdeydi.
- **Çıkardığımız ders:** Yapay zeka + otomatik test + statik analiz birlikte kullanıldığında hatalar PR aşamasında, ana dala girmeden yakalanıyor.

## Karşılaşılan zorluklar ve çözümler

| # | Zorluk | Çözüm |
|---|---|---|
| 1 | Veritabanı şifresi `appsettings.json` ve `docker-compose.yml` içinde açıkça repoya girmişti. | Şifre `.env` (git'e girmez) ve `dotnet user-secrets`'a taşındı. Eski şifre kullanımdan kaldırıldı. |
| 2 | `AuditLogs.Details` sütununu `text`'ten `jsonb`'ye çeviren migration hata verdi: `column "Details" cannot be cast automatically to type jsonb`. | Migration elle düzenlenip `USING "Details"::jsonb` ifadesi eklendi; boş değerler `'{}'` olarak dönüştürüldü. |
| 3 | Eşzamanlılık için kullanılan PostgreSQL `xmin` sistem sütununu EF Core yeni bir sütun olarak eklemeye çalıştı. | `AddColumn("xmin")` ve `DropColumn("xmin")` satırları migration'dan çıkarıldı; `xmin` her tabloda zaten var. |
| 4 | Aynı cüzdana aynı anda iki çekim isteği gelirse ikisi de eski bakiyeyi okuyup bakiyeyi bozabiliyordu (lost update). | `Wallet.Version` PostgreSQL `xmin`'e eşlendi (optimistic concurrency). Çakışmada işlem güncel bakiyeyle yeniden deneniyor. `ConcurrencyTests` ile doğrulandı. |
| 5 | Transferde iki cüzdan güncellemesinden biri başarısız olursa para kaybolabilirdi. | İki bakiye güncellemesi, işlem kaydı ve audit kaydı tek `SaveChanges` = tek veritabanı transaction'ında yazıldı. |
| 6 | `Wallets.Currency` sütunu modelde `varchar(3)` olduğu halde veritabanında `text` kalmıştı. | `psql \d` ile fark edildi, ayrı bir düzeltme migration'ı (`FixWalletCurrencyLength`) eklendi. |
| 7 | Derleme çıktıları (`bin/`, `obj/`, ~32 MB) repoya girmişti. | `.gitignore` eklendi, `git rm -r --cached bin obj` ile takipten çıkarıldı. |
| 8 | CodeQL, yapay zekanın yazdığı bir testte `StreamReader` nesnesinin kapatılmadığını (kaynak sızıntısı) PR aşamasında yakaladı. | Önerilen `using` düzeltmesi PR içinde uygulandı. Yapay zeka çıktısının bağımsız araçla denetlenmesinin somut örneği. |
| 9 | SonarCloud ilk analizde Quality Gate'i geçmedi: test kapsamı %71,8 (gereken %80). Servisler test ediliyordu ama controller'lar, hata yakalayıcı ve yardımcı sınıflar test edilmemişti. | Controller, hata yakalayıcı ve uzantı testleri eklendi; hiç kullanılmayan `AuditService.LogAsync` silindi; sadece `dotnet ef` araçlarının kullandığı `AppDbContextFactory` gerekçesiyle kapsam dışı bırakıldı. Yeni kodda kapsam %100'e çıktı. |
| 10 | SonarCloud 8 yerde "under-posting" riski buldu: istemci `amount` veya `billerId` göndermezse C# bunu sessizce `0` yapıyordu. | Zorunlu sayısal alanlara `[JsonRequired]` eklendi (eksikse otomatik 400); isteğe bağlı alanlar nullable yapıldı. `RequestDtoTests` ile kanıtlandı. |
| 11 | SonarCloud, alıcı aramasında `ToLower()` yerine `string.Equals(..., OrdinalIgnoreCase)` kullanılmasını önerdi (3 bulgu). Öneri uygulanırsa EF Core sorguyu SQL'e çeviremediği için transfer çalışma anında hata verecekti. | Öneri **uygulanmadı**: tekrarlanan sorgu tek metoda (`WalletsMatching`) toplandı, kural sadece o satırda bastırıldı ve gerekçesi koda yazıldı. Araç önerilerinin de değerlendirilmesi gerektiğinin örneği. |
| 12 | `Program.cs`'te senkron `app.Run()` kullanılıyordu (SonarCloud). | `await app.RunAsync()` olarak değiştirildi. |
| 13 | Hesap kilidi (5 hatalı girişte 15 dk) kaba kuvvet saldırısını durduruyor, ancak başkasının e-postasını bilen biri 5 yanlış şifreyle o hesabı bilerek kilitleyebiliyor. Ayrıca "hesap kilitli" yanıtı, e-postanın sistemde kayıtlı olduğunu belli ediyor (yalnızca 5 hatalı denemeden sonra). | Bilinçli bir taviz olarak kabul edildi ve etkisi azaltıldı: kilit kısa (15 dk) ve kendiliğinden açılıyor; giriş uç noktası IP başına dakikada 10 istekle sınırlı, bu da çok sayıda hesabı toplu kilitlemeyi yavaşlatıyor; hatalı giriş sayacı tek bir SQL `UPDATE` ile atomik artırıldığı için eşzamanlı isteklerle atlatılamıyor. Tam çözüm (CAPTCHA) proje kapsamı dışında bırakıldı. |
| 14 | Dependabot'un EF Core Design/Tools güncellemesi (#36) derlemeyi kırdı: API projesi EF Core 8.0.34'e çıkarken test projesi 8.0.11'de kaldı (`CS1705`). | PR birleştirilmedi, gerekçesiyle kapatıldı. EF Core paketlerinin (API, test, Npgsql) birlikte yükseltilmesi gerektiği not edildi. Otomatik güncellemelerin de CI'dan geçmeden alınmamasının örneği. |
| 15 | Yapay zekanın yazdığı web arayüzünde giriş sayfasında üst menü görünüyordu: CSS'teki `display: flex` kuralı HTML'deki `hidden` özelliğini eziyordu. | Tarayıcıda elle test sırasında fark edildi; `[hidden] { display: none !important; }` kuralıyla bütün sayfada düzeltildi. Otomatik testlerin kapsamadığı arayüz davranışının elle doğrulanması gerektiğinin örneği. |
| 16 | İki branch'in migration'ları birleşince Windows'ta `dotnet ef migrations has-pending-model-changes` var olmayan bir model değişikliği gösterdi: çok satırlı CHECK kısıtlarının SQL metni Windows'ta `\r\n`, Linux'ta `\n` satır sonuyla okunuyordu. | Geçici bir migration ile farkın yalnızca satır sonu olduğu görüldü; `AppDbContext`'te bu kısıtların SQL'ine `.ReplaceLineEndings("\n")` eklendi. İki işletim sisteminde de aynı model üretiliyor. |
| 17 | Teslim öncesi yapay zekayla yapılan son güvenlik incelemesinde iki eksik bulundu: (1) transfer alıcısını doğrulayan uçta hız sınırı yoktu; cüzdan numaraları sıralı ve kontrol hanesi hesaplanabilir olduğu için giriş yapmış biri bütün kullanıcıların maskeli adlarını toplayabilirdi. (2) Content-Security-Policy yalnızca `<meta>` etiketindeydi; tarayıcılar `frame-ancestors` kuralını meta etiketinde uygulamadığı için site başka bir sayfaya gömülebiliyordu (clickjacking). | Alıcı doğrulama, fatura sorgusuyla aynı sınıra (kullanıcı başına dakikada 30) bağlandı. Her yanıta `X-Frame-Options`, `frame-ancestors`, `nosniff` ve `Referrer-Policy` başlıklarını ekleyen `SecurityHeadersMiddleware` yazıldı. `SecurityHardeningTests` ile doğrulandı. |

## Geliştirme süreci

- **Dallar:** `main` (teslim), `develop` (entegrasyon), `feat/*`, `fix/*`, `test/*`, `ci/*` (özellik dalları).
- Her özellik ayrı bir dalda geliştirilip **Pull Request** ile `develop`'a birleştirilir. PR şablonu `.github/pull_request_template.md` içindedir.
- Her PR'da CI (derleme + testler), CodeQL ve SonarCloud otomatik çalışır. Kontroller geçmeden birleştirme yapılmaz.
- Örnek akış: veritabanı düzeltmeleri → servisler → API uç noktaları → testler → CI/dokümantasyon → kapsam testleri → statik analiz bulgularının düzeltilmesi (her biri ayrı PR).

## Ekip ve görev dağılımı

| Üye | Sorumluluk |
|---|---|
| Yusuf | Veritabanı mimarisi, cüzdan bakiye yönetimi, transfer servisleri, fatura sorgulama ve ödeme API'si, işlem geçmişi ve dekont, günlük işlem limiti, PDF dekont, cüzdan numarası, sağlık kontrolü ve istek loglama, güvenlik başlıkları, testler, CI, Dependabot/Sonar yapılandırması, PR incelemeleri |
| Kadir | Kimlik doğrulama (`AuthController`, JWT, şifre hash'leme, girdi doğrulama), TC kimlik no ile kayıt/giriş, hesap kilidi ve şifre değiştirme, refresh token, web arayüzü, Docker paketleme, PR incelemeleri |
