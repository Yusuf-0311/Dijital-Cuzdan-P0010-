using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SecureWallet.Api.Data;
using SecureWallet.Api.Dtos;
using SecureWallet.Api.Models;

namespace SecureWallet.Api.Services;

public class AuthService : IAuthService
{
    // Kullanıcı bulunamadığında da bir şifre doğrulaması yapmak için sahte hash (aşağıda açıklama).
    private static readonly string DummyHash =
        new PasswordHasher<User>().HashPassword(new User(), "zamanlama-icin-sahte-sifre");

    // Hesap kilitleme: art arda 5 hatalı girişte hesap 15 dakika kilitlenir (kaba kuvvet saldırısına karşı).
    internal const int MaxFailedAttempts = 5;
    internal static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private readonly AppDbContext _db;
    private readonly IWalletService _wallets;
    private readonly IPasswordHasher<User> _hasher;
    private readonly ITokenService _tokens;
    private readonly IAuditService _audit;
    private readonly INationalIdProtector _nationalIds;

    public AuthService(AppDbContext db, IWalletService wallets, IPasswordHasher<User> hasher,
        ITokenService tokens, IAuditService audit, INationalIdProtector nationalIds)
    {
        _db = db;
        _wallets = wallets;
        _hasher = hasher;
        _tokens = tokens;
        _audit = audit;
        _nationalIds = nationalIds;
    }

    public async Task<ServiceResult<AuthUserDto>> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var nationalId = request.NationalId.Trim();

        // Biçim kuralları DTO'da da var; burada tekrar kontrol edilir ki servis başka bir yerden
        // çağrılsa bile geçersiz kimlikle hesap açılamasın.
        if (!NationalId.IsValid(nationalId))
            return ServiceResult<AuthUserDto>.Fail(ErrorCode.Validation, "Geçersiz TC kimlik numarası.");

        var phone = PhoneNumber.Normalize(request.Phone);
        if (phone is null)
            return ServiceResult<AuthUserDto>.Fail(ErrorCode.Validation, "Telefon numarası 5XXXXXXXXX biçiminde bir cep telefonu olmalıdır.");

        if (request.BirthDate is not { } birthDate || !AgeRule.IsAdult(birthDate, AgeRule.TodayInTurkey()))
            return ServiceResult<AuthUserDto>.Fail(ErrorCode.Validation, $"Kayıt için {AgeRule.MinimumAge} yaşından büyük olmalısınız.");

        var nationalIdHash = _nationalIds.Hash(nationalId);

        // Ön kontrol: anlaşılır mesaj için. Asıl garanti veritabanındaki unique index'ler.
        // Mesaj bilerek hangi bilginin kayıtlı olduğunu söylemez: biri başkasının TC'sini deneyerek
        // "bu kişinin hesabı var mı?" sorusunun cevabını öğrenemesin.
        if (await _db.Users.AnyAsync(u => u.Email == email || u.Phone == phone || u.NationalIdHash == nationalIdHash, ct))
            return ServiceResult<AuthUserDto>.Fail(ErrorCode.Duplicate, DuplicateMessage);

        // Kullanıcı + cüzdan + denetim kaydı tek transaction: biri başarısız olursa hiçbiri kalmaz.
        await using var transaction = await _db.Database.BeginTransactionAsync(ct);

        var user = new User
        {
            FirstName = NormalizeName(request.FirstName),
            LastName = NormalizeName(request.LastName),
            NationalIdHash = nationalIdHash,
            NationalIdLast2 = nationalId[^2..],
            BirthDate = birthDate,
            Phone = phone,
            Email = email
        };
        user.PasswordHash = _hasher.HashPassword(user, request.Password);
        _db.Users.Add(user);

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            _db.ChangeTracker.Clear();
            return ServiceResult<AuthUserDto>.Fail(ErrorCode.Duplicate, DuplicateMessage);
        }

        var wallet = await _wallets.CreateWalletAsync(user.Id, "TRY", ct);
        if (!wallet.Success)
            return ServiceResult<AuthUserDto>.Fail(wallet.Error, wallet.Message ?? "Cüzdan oluşturulamadı.");

        _audit.Add(user.Id, "Kayıt Olundu", new { user.Email });
        await _db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);

        return ServiceResult<AuthUserDto>.Ok(new AuthUserDto(user.Id, user.FullName, user.Email, wallet.Data!.Id));
    }

    public async Task<ServiceResult<LoginResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var (user, loginName) = await FindForLoginAsync(request.Identifier, ct);
        var now = DateTime.UtcNow;

        // Hesap kilitliyse şifreye hiç bakılmaz. Kilit süresince doğru şifre de reddedilir;
        // aksi halde saldırgan denemeye devam edip doğru şifreyi bulduğu an içeri girebilirdi.
        if (user is { LockedUntil: { } lockedUntil } && lockedUntil > now)
        {
            _audit.Add(user.Id, "Kilitli Hesaba Giriş Denemesi", new { Giris = loginName });
            await _db.SaveChangesAsync(ct);
            return LockedResult(lockedUntil, now);
        }

        // Kullanıcı yoksa bile bir şifre doğrulaması yapılır. Yapılmasaydı "kayıtlı olmayan e-posta"
        // cevabı çok daha hızlı dönerdi ve saldırgan cevap süresine bakarak hangi e-postaların
        // kayıtlı olduğunu öğrenebilirdi.
        var verification = _hasher.VerifyHashedPassword(
            user ?? new User(), user?.PasswordHash ?? DummyHash, request.Password);

        if (user is null || verification == PasswordVerificationResult.Failed)
        {
            _audit.Add(user?.Id, "Başarısız Giriş", new { Giris = loginName });
            await _db.SaveChangesAsync(ct);

            if (user is not null && await RegisterFailedAttemptAsync(user.Id, now, ct) is { } newLock)
            {
                _audit.Add(user.Id, "Hesap Kilitlendi", new { LockedUntil = newLock });
                await _db.SaveChangesAsync(ct);
                return LockedResult(newLock, now);
            }

            // Her iki durumda da AYNI mesaj: "e-posta yok" ile "şifre yanlış" ayırt edilemez.
            return ServiceResult<LoginResponse>.Fail(ErrorCode.InvalidCredentials, "TC kimlik no, e-posta veya şifre hatalı.");
        }

        // Başarılı giriş: hatalı deneme sayacı ve süresi dolmuş kilit temizlenir.
        user.FailedLoginCount = 0;
        user.LockedUntil = null;

        // Hash algoritması güncellendiyse (ör. .NET daha güçlü ayara geçtiyse) şifre yeni ayarla yeniden hash'lenir.
        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = _hasher.HashPassword(user, request.Password);

        _audit.Add(user.Id, "Giriş Yapıldı", new { user.Email });
        var refresh = _tokens.CreateRefreshToken();
        AddRefreshToken(user.Id, refresh);
        await _db.SaveChangesAsync(ct); // giriş kaydı ve yeni refresh token birlikte yazılır

        return ServiceResult<LoginResponse>.Ok(CreateLoginResponse(user, refresh));
    }

    public async Task<ServiceResult<LoginResponse>> RefreshAsync(RefreshRequest request, CancellationToken ct = default)
    {
        var hash = _tokens.HashRefreshToken(request.RefreshToken);
        var now = DateTime.UtcNow;

        // AsNoTracking: bu kayıt C# tarafında değiştirilmiyor, güncelleme aşağıda doğrudan SQL ile yapılıyor.
        var stored = await _db.RefreshTokens
            .AsNoTracking()
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.TokenHash == hash, ct);

        // Bilinmeyen ve süresi dolmuş bilet için AYNI cevap: hangisi olduğu dışarıya söylenmez.
        if (stored is null || stored.ExpiresAt <= now)
            return InvalidRefresh();

        // Daha önce iptal edilmiş bir bilet tekrar geldi: bilet büyük ihtimalle çalınmış.
        // Gerçek kullanıcının mı saldırganın mı elinde olduğunu bilemeyiz; bu yüzden kullanıcının
        // BÜTÜN biletleri iptal edilir ve herkes yeniden şifreyle giriş yapmak zorunda kalır.
        if (stored.RevokedAt is not null)
            return await ReuseDetectedAsync(stored.UserId, now, ct);

        var next = _tokens.CreateRefreshToken();
        await using var transaction = await _db.Database.BeginTransactionAsync(ct);

        // Rotation: eski bilet tek bir UPDATE ile, SADECE hâlâ iptal edilmemişse iptal edilir.
        // Aynı bilet aynı anda iki istekle gelirse yalnızca biri bu UPDATE'i kazanır (1 satır);
        // diğeri 0 satır görür ve tekrar kullanım sayılır. Böylece tek biletten iki yeni bilet türemez.
        var revoked = await _db.RefreshTokens
            .Where(r => r.Id == stored.Id && r.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.RevokedAt, now)
                .SetProperty(r => r.ReplacedByTokenHash, next.TokenHash), ct);

        if (revoked == 0)
        {
            await transaction.RollbackAsync(ct);
            return await ReuseDetectedAsync(stored.UserId, now, ct);
        }

        var user = stored.User!; // Include ile yüklendi; FK olduğu için her bilet bir kullanıcıya bağlı
        AddRefreshToken(user.Id, next);
        _audit.Add(user.Id, "Oturum Yenilendi", new { user.Email });
        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return ServiceResult<LoginResponse>.Ok(CreateLoginResponse(user, next));
    }

    public async Task<ServiceResult<bool>> LogoutAsync(int userId, CancellationToken ct = default)
    {
        // Çıkışta kullanıcının bütün cihazlardaki oturumları kapatılır (basit ve güvenli tercih).
        // Elde kalan access token en fazla 15 dakika daha geçerlidir: JWT sunucuda saklanmadığı
        // için geri alınamaz; bu yüzden ömrü kısa tutuldu.
        await RevokeAllRefreshTokensAsync(userId, DateTime.UtcNow, ct);
        _audit.Add(userId, "Çıkış Yapıldı", new { UserId = userId });
        await _db.SaveChangesAsync(ct);

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<bool>> ChangePasswordAsync(int userId, ChangePasswordRequest request, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
            return ServiceResult<bool>.Fail(ErrorCode.NotFound, "Kullanıcı bulunamadı.");

        // Token çalınmış olsa bile şifre, mevcut şifre bilinmeden değiştirilemez.
        if (_hasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword) == PasswordVerificationResult.Failed)
        {
            _audit.Add(user.Id, "Başarısız Şifre Değiştirme", new { user.Email });
            await _db.SaveChangesAsync(ct);

            // 401 değil 400: kullanıcının oturumu geçerli, sadece girdiği mevcut şifre yanlış.
            // 401 dönseydi arayüz bunu "oturum düştü" sanıp kullanıcıyı çıkışa yönlendirebilirdi.
            return ServiceResult<bool>.Fail(ErrorCode.Validation, "Mevcut şifre hatalı.");
        }

        if (request.NewPassword == request.CurrentPassword)
            return ServiceResult<bool>.Fail(ErrorCode.Validation, "Yeni şifre mevcut şifreyle aynı olamaz.");

        await using var transaction = await _db.Database.BeginTransactionAsync(ct);

        user.PasswordHash = _hasher.HashPassword(user, request.NewPassword);
        _audit.Add(user.Id, "Şifre Değiştirildi", new { user.Email });

        // Şifre değişince açık bütün oturumlar kapatılır. Şifreyi değiştirmenin sebebi hesabın ele
        // geçirildiği şüphesiyse, saldırganın elindeki refresh token da geçersiz olmalı.
        // Yeni şifre ile iptal aynı transaction'da: biri başarısız olursa ikisi de geri alınır.
        await RevokeAllRefreshTokensAsync(user.Id, DateTime.UtcNow, ct);
        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return ServiceResult<bool>.Ok(true);
    }

    // Hatalı denemeyi tek bir UPDATE ile veritabanında atomik olarak sayar. Sayaç C# tarafında
    // okunup +1 yazılsaydı, aynı anda gelen iki hatalı istekten biri kaybolabilirdi (lost update)
    // ve saldırgan paralel isteklerle 5 deneme sınırını aşabilirdi.
    // SQL'de bütün SET ifadeleri satırın ESKİ değerini görür; bu yüzden iki koşul birbiriyle tutarlıdır.
    // Dönüş: bu deneme sonucunda hesap kilitlendiyse kilidin bitiş zamanı, aksi halde null.
    private async Task<DateTime?> RegisterFailedAttemptAsync(int userId, DateTime now, CancellationToken ct)
    {
        DateTime? lockUntil = now.Add(LockoutDuration);

        await _db.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.LockedUntil,
                    u => u.FailedLoginCount + 1 >= MaxFailedAttempts ? lockUntil : u.LockedUntil)
                .SetProperty(u => u.FailedLoginCount,
                    u => u.FailedLoginCount + 1 >= MaxFailedAttempts ? 0 : u.FailedLoginCount + 1), ct);

        var lockedUntil = await _db.Users
            .Where(u => u.Id == userId)
            .Select(u => u.LockedUntil)
            .SingleAsync(ct);

        return lockedUntil > now ? lockedUntil : null;
    }

    // Yeni refresh token'ın sadece ÖZETİNİ kaydedilmek üzere ekler (SaveChanges çağıran tarafta).
    // Düz hali yalnızca yanıtta kullanıcıya gider, sunucuda hiçbir yerde saklanmaz.
    private void AddRefreshToken(int userId, NewRefreshToken refresh) =>
        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = userId,
            TokenHash = refresh.TokenHash,
            ExpiresAt = refresh.ExpiresAt
        });

    private LoginResponse CreateLoginResponse(User user, NewRefreshToken refresh)
    {
        var access = _tokens.CreateAccessToken(user);
        return new LoginResponse(access.Token, access.ExpiresAt, user.Id, user.FullName, refresh.Token, refresh.ExpiresAt);
    }

    // Kullanıcının hâlâ geçerli bütün refresh token'larını tek bir UPDATE ile iptal eder.
    private Task<int> RevokeAllRefreshTokensAsync(int userId, DateTime now, CancellationToken ct) =>
        _db.RefreshTokens
            .Where(r => r.UserId == userId && r.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.RevokedAt, now), ct);

    private async Task<ServiceResult<LoginResponse>> ReuseDetectedAsync(int userId, DateTime now, CancellationToken ct)
    {
        await RevokeAllRefreshTokensAsync(userId, now, ct);
        _audit.Add(userId, "Refresh Token Tekrar Kullanıldı", new { Sonuc = "Bütün oturumlar kapatıldı" });
        await _db.SaveChangesAsync(ct);
        return InvalidRefresh();
    }

    // 401: arayüz bu cevabı alınca kullanıcıyı giriş sayfasına yönlendirir.
    private static ServiceResult<LoginResponse> InvalidRefresh() =>
        ServiceResult<LoginResponse>.Fail(ErrorCode.InvalidCredentials, "Oturumun süresi doldu, lütfen tekrar giriş yapın.");

    private const string DuplicateMessage = "Bu e-posta, telefon veya TC kimlik no ile açılmış bir hesap zaten var.";

    // Giriş kutusu tek: 11 haneli sayıysa TC kimlik no (özetiyle aranır), değilse e-posta.
    // İkinci değer denetim kaydına yazılacak addır; TC'nin tamamı loga hiçbir zaman yazılmaz.
    private async Task<(User? User, string LoginName)> FindForLoginAsync(string identifier, CancellationToken ct)
    {
        var value = identifier.Trim();
        if (NationalId.LooksLikeNationalId(value))
        {
            var hash = _nationalIds.Hash(value);
            return (await _db.Users.FirstOrDefaultAsync(u => u.NationalIdHash == hash, ct), NationalId.Mask(value[^2..]));
        }

        var email = value.ToLowerInvariant();
        return (await _db.Users.FirstOrDefaultAsync(u => u.Email == email, ct), email);
    }

    // "  ali   rıza " → "ali rıza": baştaki/sondaki ve kelimeler arasındaki fazla boşluklar atılır.
    private static string NormalizeName(string name) =>
        string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static ServiceResult<LoginResponse> LockedResult(DateTime lockedUntil, DateTime now)
    {
        var minutes = Math.Max(1, (int)Math.Ceiling((lockedUntil - now).TotalMinutes));
        return ServiceResult<LoginResponse>.Fail(ErrorCode.AccountLocked,
            $"Çok fazla hatalı giriş denemesi. Hesabınız geçici olarak kilitlendi, {minutes} dakika sonra tekrar deneyin.");
    }
}