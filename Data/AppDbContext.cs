using Microsoft.EntityFrameworkCore;
using SecureWallet.Api.Models;

namespace SecureWallet.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users { get; set; }
    public DbSet<Wallet> Wallets { get; set; }
    public DbSet<Transaction> Transactions { get; set; }
    public DbSet<AuditLog> AuditLogs { get; set; }
    public DbSet<Biller> Billers { get; set; }
    public DbSet<SavedPayment> SavedPayments { get; set; }
    public DbSet<RefreshToken> RefreshTokens { get; set; }
    public DbSet<PaidBill> PaidBills { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.Property(u => u.FirstName).HasMaxLength(50).IsRequired();
            e.Property(u => u.LastName).HasMaxLength(50).IsRequired();
            e.Property(u => u.NationalIdHash).HasMaxLength(64); // HMAC-SHA256 = 64 onaltılık karakter
            e.Property(u => u.NationalIdLast2).HasMaxLength(2);
            e.Property(u => u.Phone).HasMaxLength(10);
            e.Property(u => u.Email).HasMaxLength(256).IsRequired();
            e.Property(u => u.PasswordHash).HasMaxLength(512).IsRequired();

            e.HasIndex(u => u.Email).IsUnique();
            // Aynı TC veya telefonla ikinci hesap açılamaz. PostgreSQL unique index'i NULL değerleri
            // birbirinden farklı sayar; bu yüzden TC'si/telefonu olmayan eski hesaplar çakışmaz.
            e.HasIndex(u => u.NationalIdHash).IsUnique();
            e.HasIndex(u => u.Phone).IsUnique();

            // Bir kullanıcının bir cüzdanı var. Finansal kayıtlar tutulacağı için
            // kullanıcı silinince cüzdan otomatik silinmez (Restrict).
            e.HasOne(u => u.Wallet)
                .WithOne(w => w.User)
                .HasForeignKey<Wallet>(w => w.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Wallet>(e =>
        {
            e.Property(w => w.Balance).HasPrecision(18, 2).HasDefaultValue(0m);
            e.Property(w => w.Currency).HasMaxLength(3).IsRequired();

            // PostgreSQL xmin -> optimistic concurrency (eşzamanlı bakiye bozulmasını önler)
            e.Property(w => w.Version)
                .HasColumnName("xmin")
                .HasColumnType("xid")
                .ValueGeneratedOnAddOrUpdate()
                .IsConcurrencyToken();

            e.ToTable(t => t.HasCheckConstraint("CK_Wallets_Balance_NonNegative", "\"Balance\" >= 0"));
        });

        modelBuilder.Entity<Transaction>(e =>
        {
            e.Property(t => t.ReferenceNo).HasMaxLength(32).IsRequired();
            e.Property(t => t.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(t => t.Amount).HasPrecision(18, 2);
            e.Property(t => t.SenderBalanceAfter).HasPrecision(18, 2);
            e.Property(t => t.ReceiverBalanceAfter).HasPrecision(18, 2);
            e.Property(t => t.Currency).HasMaxLength(3).IsRequired();
            e.Property(t => t.Description).HasMaxLength(250);
            e.Property(t => t.SubscriberNo).HasMaxLength(30);

            e.HasIndex(t => t.ReferenceNo).IsUnique();
            e.HasIndex(t => new { t.SenderWalletId, t.CreatedAt });
            e.HasIndex(t => new { t.ReceiverWalletId, t.CreatedAt });

            // Finansal kayıt silinmemeli: cüzdan/kurum silinse bile işlem geçmişi korunur.
            e.HasOne(t => t.SenderWallet)
                .WithMany(w => w.SentTransactions)
                .HasForeignKey(t => t.SenderWalletId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(t => t.ReceiverWallet)
                .WithMany(w => w.ReceivedTransactions)
                .HasForeignKey(t => t.ReceiverWalletId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(t => t.Biller)
                .WithMany()
                .HasForeignKey(t => t.BillerId)
                .OnDelete(DeleteBehavior.Restrict);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Transactions_Amount_Positive", "\"Amount\" > 0");

                // İşlem tipine göre gönderen/alıcı kuralı.
                // ReplaceLineEndings: çok satırlı SQL Windows'ta \r\n, Linux'ta \n ile derlenir; EF bunu
                // "model değişti" sanıp her Windows migration'ında kısıtı silip yeniden ekliyordu.
                // Metin her ortamda \n'e çevrilerek snapshot ile hep aynı kalır.
                t.HasCheckConstraint("CK_Transactions_Type_Wallets", $"""
                    ("Type" = '{nameof(TransactionType.Deposit)}'
                        AND "SenderWalletId" IS NULL AND "ReceiverWalletId" IS NOT NULL)
                    OR ("Type" IN ('{nameof(TransactionType.Withdraw)}', '{nameof(TransactionType.Payment)}')
                        AND "SenderWalletId" IS NOT NULL AND "ReceiverWalletId" IS NULL)
                    OR ("Type" = '{nameof(TransactionType.Transfer)}'
                        AND "SenderWalletId" IS NOT NULL AND "ReceiverWalletId" IS NOT NULL
                        AND "SenderWalletId" <> "ReceiverWalletId")
                    """.ReplaceLineEndings("\n"));

                // Fatura ödemesinde kurum ve abone no zorunlu; diğer işlemlerde kurum olmaz.
                t.HasCheckConstraint("CK_Transactions_Payment_Biller", $"""
                    ("Type" = '{nameof(TransactionType.Payment)}'
                        AND "BillerId" IS NOT NULL AND "SubscriberNo" IS NOT NULL)
                    OR ("Type" <> '{nameof(TransactionType.Payment)}' AND "BillerId" IS NULL)
                    """.ReplaceLineEndings("\n"));
            });
        });

        modelBuilder.Entity<Biller>(e =>
        {
            e.Property(b => b.Name).HasMaxLength(100).IsRequired();
            e.Property(b => b.ShortName).HasMaxLength(20).IsRequired();
            e.Property(b => b.Category).HasConversion<string>().HasMaxLength(20);
            e.Property(b => b.City).HasMaxLength(30);
            e.Property(b => b.SubscriberNoLabel).HasMaxLength(30).IsRequired();
            e.HasIndex(b => b.Name).IsUnique();
            e.HasIndex(b => new { b.Category, b.City }); // tür + şehir listesi için

            // DEMO VERİSİ: kurum adları kurgusaldır, gerçek kurumlarla ilgisi yoktur.
            // 1-6 numaralı kayıtlar eski sürümden kalır; geçmiş işlemler bu Id'lere bağlı olduğu için
            // Id'leri korunup şehir/ad bilgileri güncellendi.
            e.HasData(
                // Elektrik (şehre bağlı)
                Seed(1, "Ankara Kent Elektrik Dağıtım", "AKEDAŞ", BillerCategory.Electricity, "Ankara", "Tesisat No"),
                Seed(7, "Boğaziçi Kent Elektrik Dağıtım", "BKEDAŞ", BillerCategory.Electricity, "İstanbul", "Tesisat No"),
                Seed(8, "Ege Körfez Elektrik Dağıtım", "EKEDAŞ", BillerCategory.Electricity, "İzmir", "Tesisat No"),
                Seed(9, "Amanos Elektrik Dağıtım", "AMEDAŞ", BillerCategory.Electricity, "Hatay", "Tesisat No"),

                // Su (şehre bağlı)
                Seed(2, "Ankara Kent Su İdaresi", "AKSU", BillerCategory.Water, "Ankara", "Abone No"),
                Seed(10, "Marmara Kent Su İdaresi", "MKSU", BillerCategory.Water, "İstanbul", "Abone No"),
                Seed(11, "Körfez Su ve Kanal İdaresi", "KÖSKİ", BillerCategory.Water, "İzmir", "Abone No"),
                Seed(12, "Asi Vadisi Su İdaresi", "AVSU", BillerCategory.Water, "Hatay", "Abone No"),

                // Doğalgaz (şehre bağlı)
                Seed(3, "Ankara Kent Doğalgaz", "AKGAZ", BillerCategory.NaturalGas, "Ankara", "Abone No"),
                Seed(13, "Marmara Doğalgaz Dağıtım", "MARGAZ", BillerCategory.NaturalGas, "İstanbul", "Abone No"),
                Seed(14, "Kordon Doğalgaz", "KORGAZ", BillerCategory.NaturalGas, "İzmir", "Abone No"),
                Seed(15, "Amanos Doğalgaz", "AMGAZ", BillerCategory.NaturalGas, "Hatay", "Abone No"),

                // İnternet
                Seed(4, "HızlıNet İnternet", "HIZLINET", BillerCategory.Internet, null, "Hizmet No"),
                Seed(16, "FiberYol İnternet", "FIBERYOL", BillerCategory.Internet, null, "Hizmet No"),
                Seed(17, "Anadolu Net", "ANADOLUNET", BillerCategory.Internet, null, "Hizmet No"),
                Seed(18, "Kuzey Telekom İnternet", "KUZEYTEL", BillerCategory.Internet, null, "Hizmet No"),

                // GSM
                Seed(5, "Mavi Mobil", "MAVİ", BillerCategory.MobilePhone, null, "Telefon No"),
                Seed(19, "Yıldız GSM", "YILDIZ", BillerCategory.MobilePhone, null, "Telefon No"),
                Seed(20, "Turuncu Telekom", "TURUNCU", BillerCategory.MobilePhone, null, "Telefon No"),

                // Eğitim (anlaşmalı üniversiteler)
                Seed(6, "Asi Vadisi Üniversitesi", "AVÜ", BillerCategory.Education, null, "Öğrenci No"),
                Seed(21, "Kızılırmak Teknik Üniversitesi", "KIZTÜ", BillerCategory.Education, null, "Öğrenci No"),
                Seed(22, "Ege Kıyı Üniversitesi", "EKÜ", BillerCategory.Education, null, "Öğrenci No"),
                Seed(23, "Marmara Bilim Üniversitesi", "MBÜ", BillerCategory.Education, null, "Öğrenci No"));
        });

        modelBuilder.Entity<PaidBill>(e =>
        {
            e.Property(p => p.SubscriberNo).HasMaxLength(30).IsRequired();
            e.Property(p => p.Amount).HasPrecision(18, 2);

            // Aynı fatura (kurum + abone + dönem) bir kez ödenebilir. Eşzamanlı iki ödemede
            // ikincisi bu index'e takılır ve hiçbir değişiklik kaydedilmez.
            e.HasIndex(p => new { p.BillerId, p.SubscriberNo, p.Period }).IsUnique();
            e.HasIndex(p => p.TransactionId);

            // Finansal kayıt: kurum ya da işlem silinse bile ödeme bilgisi korunur.
            e.HasOne(p => p.Biller)
                .WithMany()
                .HasForeignKey(p => p.BillerId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(p => p.Transaction)
                .WithMany()
                .HasForeignKey(p => p.TransactionId)
                .OnDelete(DeleteBehavior.Restrict);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_PaidBills_Amount_Positive", "\"Amount\" > 0");
                t.HasCheckConstraint("CK_PaidBills_Period", "\"Period\" BETWEEN 200001 AND 299912");
            });
        });

        modelBuilder.Entity<SavedPayment>(e =>
        {
            e.Property(s => s.SubscriberNo).HasMaxLength(30).IsRequired();
            e.Property(s => s.Nickname).HasMaxLength(50).IsRequired();

            // Aynı kullanıcı aynı kurum + abone numarasını iki kez kaydedemez.
            e.HasIndex(s => new { s.UserId, s.BillerId, s.SubscriberNo }).IsUnique();

            e.HasOne(s => s.User)
                .WithMany()
                .HasForeignKey(s => s.UserId)
                .OnDelete(DeleteBehavior.Cascade); // kayıtlı ödeme kişisel tercih, finansal kayıt değil

            e.HasOne(s => s.Biller)
                .WithMany()
                .HasForeignKey(s => s.BillerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.Property(r => r.TokenHash).HasMaxLength(64).IsRequired(); // SHA-256 = 64 onaltılık karakter
            e.Property(r => r.ReplacedByTokenHash).HasMaxLength(64);

            // Yenileme isteğinde bilet, özetiyle aranır; aynı özet iki kez olamaz.
            e.HasIndex(r => r.TokenHash).IsUnique();
            e.HasIndex(r => r.UserId); // "kullanıcının bütün biletlerini iptal et" sorgusu için

            // Bilet finansal kayıt değil, oturum bilgisi: kullanıcı silinirse biletleri de silinir.
            e.HasOne(r => r.User)
                .WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.Property(a => a.Action).HasMaxLength(100).IsRequired();
            e.Property(a => a.IpAddress).HasMaxLength(45); // IPv6 dahil
            e.Property(a => a.Details).HasColumnType("jsonb");

            e.HasIndex(a => a.UserId);
            e.HasIndex(a => a.Timestamp);
        });
    }

    private static Biller Seed(int id, string name, string shortName, BillerCategory category, string? city, string label) =>
        new() { Id = id, Name = name, ShortName = shortName, Category = category, City = city, SubscriberNoLabel = label };
}
