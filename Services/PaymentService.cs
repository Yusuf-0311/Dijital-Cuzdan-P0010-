using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SecureWallet.Api.Data;
using SecureWallet.Api.Dtos;
using SecureWallet.Api.Models;

namespace SecureWallet.Api.Services;

public class PaymentService : IPaymentService
{
    private const int MaxSavedPaymentsPerUser = 20;
    private const int MaxNicknameLength = 50;
    private const int MaxBillsPerPayment = 12;
    private const string AlreadyPaidMessage = "Seçilen faturalardan biri zaten ödenmiş. Lütfen faturaları yeniden sorgulayın.";

    private static readonly StringComparer TurkishOrder = StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), ignoreCase: false);

    private static readonly IReadOnlyList<BillCategoryDto> Categories = new List<BillCategoryDto>
    {
        new(nameof(BillerCategory.Electricity), "Elektrik", RequiresCity: true),
        new(nameof(BillerCategory.Water), "Su", RequiresCity: true),
        new(nameof(BillerCategory.NaturalGas), "Doğalgaz", RequiresCity: true),
        new(nameof(BillerCategory.Internet), "İnternet", RequiresCity: false),
        new(nameof(BillerCategory.MobilePhone), "GSM (Mobil Hat)", RequiresCity: false),
        new(nameof(BillerCategory.Education), "Eğitim (Üniversite)", RequiresCity: false)
    };

    private readonly AppDbContext _db;
    private readonly IAuditService _audit;

    public PaymentService(AppDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    // ---------------- Kategori, şehir, kurum ----------------

    public ServiceResult<IReadOnlyList<BillCategoryDto>> GetCategories() =>
        ServiceResult<IReadOnlyList<BillCategoryDto>>.Ok(Categories);

    public async Task<ServiceResult<IReadOnlyList<string>>> GetCitiesAsync(string? category, CancellationToken ct = default)
    {
        if (!TryParseCategory(category, out var cat))
            return ServiceResult<IReadOnlyList<string>>.Fail(ErrorCode.Validation, "Geçersiz kategori.");

        var cities = await _db.Billers.AsNoTracking()
            .Where(b => b.IsActive && b.Category == cat && b.City != null)
            .Select(b => b.City!)
            .Distinct()
            .ToListAsync(ct);

        // Veritabanı sıralaması İ'yi Türkçe sıraya koymayabilir; sıralama burada yapılır.
        IReadOnlyList<string> result = cities.Order(TurkishOrder).ToList();
        return ServiceResult<IReadOnlyList<string>>.Ok(result);
    }

    public async Task<ServiceResult<IReadOnlyList<BillerDto>>> GetBillersAsync(string? category, string? city = null, CancellationToken ct = default)
    {
        var query = _db.Billers.AsNoTracking().Where(b => b.IsActive);

        if (!string.IsNullOrWhiteSpace(category))
        {
            if (!TryParseCategory(category, out var cat))
                return ServiceResult<IReadOnlyList<BillerDto>>.Fail(ErrorCode.Validation, "Geçersiz kategori.");
            query = query.Where(b => b.Category == cat);
        }

        if (!string.IsNullOrWhiteSpace(city))
        {
            var cityName = city.Trim();
            query = query.Where(b => b.City == cityName);
        }

        var billers = await query.ToListAsync(ct);

        IReadOnlyList<BillerDto> result = billers
            .OrderBy(b => b.Category)
            .ThenBy(b => b.Name, TurkishOrder)
            .Select(ToDto)
            .ToList();

        return ServiceResult<IReadOnlyList<BillerDto>>.Ok(result);
    }

    // ---------------- Fatura sorgulama ----------------

    public async Task<ServiceResult<BillInquiryDto>> InquireAsync(BillInquiryRequest request, CancellationToken ct = default)
    {
        var subscriberNo = request.SubscriberNo?.Trim() ?? "";

        var biller = await _db.Billers.AsNoTracking().FirstOrDefaultAsync(b => b.Id == request.BillerId && b.IsActive, ct);
        if (biller is null)
            return ServiceResult<BillInquiryDto>.Fail(ErrorCode.NotFound, "Kurum bulunamadı.");

        var formatError = DemoBillProvider.ValidateFormat(biller.Category, subscriberNo);
        if (formatError is not null)
            return ServiceResult<BillInquiryDto>.Fail(ErrorCode.Validation, formatError);

        var today = Today();
        var account = DemoBillProvider.Find(biller, subscriberNo, today);
        if (account is null)
            return ServiceResult<BillInquiryDto>.Fail(ErrorCode.NotFound, NoRecordMessage(biller.Category));

        var unpaid = await UnpaidBillsAsync(biller.Id, subscriberNo, account, ct);

        var bills = unpaid
            .Select(b => new BillDto(
                b.Id,
                $"{b.Period.Year:D4}-{b.Period.Month:D2}",
                b.Description,
                b.Amount,
                b.DueDate,
                IsOverdue: b.DueDate < today))
            .ToList();

        return ServiceResult<BillInquiryDto>.Ok(new BillInquiryDto(
            biller.Id,
            biller.Name,
            subscriberNo,
            DemoBillProvider.MaskHolder(account.HolderName),
            bills,
            bills.Sum(b => b.Amount)));
    }

    // ---------------- Fatura ödeme ----------------

    public async Task<ServiceResult<TransactionDto>> PayBillsAsync(int userId, PayBillsRequest request, CancellationToken ct = default)
    {
        var subscriberNo = request.SubscriberNo?.Trim() ?? "";
        var billIds = request.BillIds ?? Array.Empty<int>();

        if (billIds.Count == 0)
            return ServiceResult<TransactionDto>.Fail(ErrorCode.Validation, "Ödenecek en az bir fatura seçilmelidir.");
        if (billIds.Count > MaxBillsPerPayment || billIds.Distinct().Count() != billIds.Count)
            return ServiceResult<TransactionDto>.Fail(ErrorCode.Validation, "Fatura seçimi geçersiz.");

        // Ödemeyle birlikte kaydedilecekse takma ad baştan doğrulanır.
        string? nickname = null;
        if (request.SaveForLater == true)
        {
            nickname = request.Nickname?.Trim() ?? "";
            var nickError = ValidateNickname(nickname);
            if (nickError is not null)
                return ServiceResult<TransactionDto>.Fail(ErrorCode.Validation, nickError);
        }

        ServiceResult<TransactionDto> result;
        try
        {
            result = await PayInternalAsync(userId, request.BillerId, subscriberNo, billIds, ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Aynı fatura başka bir istekle aynı anda ödendi: unique index ikinci ödemeyi engelledi,
            // hiçbir değişiklik kaydedilmedi (para düşmedi).
            _db.ChangeTracker.Clear();
            return ServiceResult<TransactionDto>.Fail(ErrorCode.Conflict, AlreadyPaidMessage);
        }

        // Ödeme başarılıysa "sık kullanılanlar"a ekle. Bu adım başarısız olursa (limit, zaten kayıtlı)
        // ödeme geri alınmaz; para gitti, sadece kayıt eklenmedi.
        if (result.Success && request.SaveForLater == true)
        {
            var already = await _db.SavedPayments.AnyAsync(
                s => s.UserId == userId && s.BillerId == request.BillerId && s.SubscriberNo == subscriberNo, ct);
            if (!already)
                await CreateSavedPaymentAsync(userId, new CreateSavedPaymentRequest(request.BillerId, subscriberNo, nickname!), ct);
        }

        return result;
    }

    /// <summary>
    /// Faturaları doğrula, toplamı bakiyeden düş, tek Payment işlemi ve her fatura için PaidBill
    /// kaydı oluştur, kayıtlı ödemenin sayacını artır, audit yaz. Hepsi tek SaveChanges.
    /// Tutar her zaman kurum kaydından hesaplanır; istemciden gelen tutar yoktur.
    /// </summary>
    private Task<ServiceResult<TransactionDto>> PayInternalAsync(
        int userId, int billerId, string subscriberNo, IReadOnlyList<int> billIds, CancellationToken ct)
    {
        return ConcurrencyRetry.RunAsync<TransactionDto>(_db, async () =>
        {
            var biller = await _db.Billers.FirstOrDefaultAsync(b => b.Id == billerId && b.IsActive, ct);
            if (biller is null)
                return ServiceResult<TransactionDto>.Fail(ErrorCode.NotFound, "Kurum bulunamadı.");

            var formatError = DemoBillProvider.ValidateFormat(biller.Category, subscriberNo);
            if (formatError is not null)
                return ServiceResult<TransactionDto>.Fail(ErrorCode.Validation, formatError);

            var account = DemoBillProvider.Find(biller, subscriberNo, Today());
            if (account is null)
                return ServiceResult<TransactionDto>.Fail(ErrorCode.NotFound, NoRecordMessage(biller.Category));

            // Seçilen her fatura bu aboneye ait olmalı.
            var selected = billIds
                .Select(id => account.Bills.FirstOrDefault(b => b.Id == id))
                .ToList();
            if (selected.Any(b => b is null))
                return ServiceResult<TransactionDto>.Fail(ErrorCode.Validation, "Seçilen fatura bu aboneye ait değil.");

            var unpaid = await UnpaidBillsAsync(biller.Id, subscriberNo, account, ct);
            var unpaidIds = unpaid.Select(b => b.Id).ToHashSet();
            if (billIds.Any(id => !unpaidIds.Contains(id)))
                return ServiceResult<TransactionDto>.Fail(ErrorCode.Conflict, AlreadyPaidMessage);

            // Gerçek kurumlarda olduğu gibi en eski borç önce kapanır; aradan fatura atlanamaz.
            var expected = unpaid.Take(billIds.Count).Select(b => b.Id);
            var chosen = billIds.Order();
            if (!expected.SequenceEqual(chosen))
                return ServiceResult<TransactionDto>.Fail(ErrorCode.Validation, "Faturalar en eskisinden başlanarak sırayla ödenmelidir.");

            var bills = selected.Select(b => b!).OrderBy(b => b.Id).ToList();
            var total = bills.Sum(b => b.Amount);

            var amountError = TransactionRules.Validate(total, null);
            if (amountError is not null)
                return ServiceResult<TransactionDto>.Fail(ErrorCode.Validation, amountError);

            var wallet = await _db.Wallets.FirstOrDefaultAsync(w => w.UserId == userId, ct);
            if (wallet is null)
                return ServiceResult<TransactionDto>.Fail(ErrorCode.NotFound, "Cüzdan bulunamadı.");

            if (wallet.Balance < total)
                return ServiceResult<TransactionDto>.Fail(ErrorCode.InsufficientFunds, "Yetersiz bakiye.");

            // Fatura ödemesi günlük çıkış limitine sayılmaz (bkz. DailyLimit): para sabit kuruma gider.
            wallet.Balance -= total;

            var description = string.Join(", ", bills.Select(b => b.Description));
            var tx = new Transaction
            {
                ReferenceNo = ReferenceNumber.Generate(),
                Type = TransactionType.Payment,
                Status = TransactionStatus.Completed,
                SenderWalletId = wallet.Id,
                BillerId = biller.Id,
                SubscriberNo = subscriberNo,
                Amount = total,
                Currency = wallet.Currency,
                Description = description.Length <= TransactionRules.MaxDescriptionLength
                    ? description
                    : description[..TransactionRules.MaxDescriptionLength],
                SenderBalanceAfter = wallet.Balance
            };
            _db.Transactions.Add(tx);

            foreach (var bill in bills)
            {
                _db.PaidBills.Add(new PaidBill
                {
                    BillerId = biller.Id,
                    SubscriberNo = subscriberNo,
                    Period = bill.Id,
                    Amount = bill.Amount,
                    Transaction = tx
                });
            }

            // Bu kurum + abone no kayıtlıysa kullanım sayacını artır.
            var saved = await _db.SavedPayments.FirstOrDefaultAsync(
                s => s.UserId == userId && s.BillerId == biller.Id && s.SubscriberNo == subscriberNo, ct);
            if (saved is not null)
            {
                saved.UsageCount++;
                saved.LastUsedAt = DateTime.UtcNow;
            }

            _audit.Add(userId, "Fatura Ödendi", new
            {
                tx.ReferenceNo,
                tx.Amount,
                tx.Currency,
                BillerId = biller.Id,
                SubscriberNo = subscriberNo,
                Periods = bills.Select(b => b.Id).ToArray()
            });

            await _db.SaveChangesAsync(ct);

            return ServiceResult<TransactionDto>.Ok(TransactionMapper.ToDto(tx, wallet.Id));
        });
    }

    // ---------------- Kayıtlı (sık kullanılan) ödemeler ----------------

    public async Task<ServiceResult<IReadOnlyList<SavedPaymentDto>>> GetSavedPaymentsAsync(int userId, CancellationToken ct = default)
    {
        var saved = await _db.SavedPayments.AsNoTracking()
            .Where(s => s.UserId == userId)
            .Include(s => s.Biller)
            .OrderByDescending(s => s.UsageCount)
            .ThenByDescending(s => s.LastUsedAt)
            .ThenBy(s => s.Nickname)
            .ToListAsync(ct);

        IReadOnlyList<SavedPaymentDto> result = saved.Select(ToDto).ToList();
        return ServiceResult<IReadOnlyList<SavedPaymentDto>>.Ok(result);
    }

    public async Task<ServiceResult<SavedPaymentDto>> CreateSavedPaymentAsync(int userId, CreateSavedPaymentRequest request, CancellationToken ct = default)
    {
        var subscriberNo = request.SubscriberNo?.Trim() ?? "";
        var nickname = request.Nickname?.Trim() ?? "";

        var error = TransactionRules.ValidateSubscriberNo(subscriberNo) ?? ValidateNickname(nickname);
        if (error is not null)
            return ServiceResult<SavedPaymentDto>.Fail(ErrorCode.Validation, error);

        var biller = await _db.Billers.AsNoTracking().FirstOrDefaultAsync(b => b.Id == request.BillerId && b.IsActive, ct);
        if (biller is null)
            return ServiceResult<SavedPaymentDto>.Fail(ErrorCode.NotFound, "Kurum bulunamadı.");

        var formatError = DemoBillProvider.ValidateFormat(biller.Category, subscriberNo);
        if (formatError is not null)
            return ServiceResult<SavedPaymentDto>.Fail(ErrorCode.Validation, formatError);

        var count = await _db.SavedPayments.CountAsync(s => s.UserId == userId, ct);
        if (count >= MaxSavedPaymentsPerUser)
            return ServiceResult<SavedPaymentDto>.Fail(ErrorCode.LimitExceeded, $"En fazla {MaxSavedPaymentsPerUser} kayıtlı ödeme eklenebilir.");

        var exists = await _db.SavedPayments.AnyAsync(
            s => s.UserId == userId && s.BillerId == biller.Id && s.SubscriberNo == subscriberNo, ct);
        if (exists)
            return ServiceResult<SavedPaymentDto>.Fail(ErrorCode.Duplicate, "Bu ödeme zaten kayıtlı.");

        var saved = new SavedPayment
        {
            UserId = userId,
            BillerId = biller.Id,
            SubscriberNo = subscriberNo,
            Nickname = nickname
        };
        _db.SavedPayments.Add(saved);
        _audit.Add(userId, "Kayıtlı Ödeme Eklendi", new { BillerId = biller.Id, Nickname = nickname });

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Aynı anda iki istek aynı kaydı eklemeye çalıştıysa unique index yakalar.
            _db.ChangeTracker.Clear();
            return ServiceResult<SavedPaymentDto>.Fail(ErrorCode.Duplicate, "Bu ödeme zaten kayıtlı.");
        }

        // DTO'yu elle kur: AsNoTracking kurumu kayda bağlamak EF'in onu yeni kayıt sanmasına yol açabilir.
        return ServiceResult<SavedPaymentDto>.Ok(new SavedPaymentDto(
            saved.Id, saved.Nickname, biller.Id, biller.Name, biller.Category.ToString(),
            saved.SubscriberNo, saved.UsageCount, saved.LastUsedAt));
    }

    public async Task<ServiceResult<bool>> DeleteSavedPaymentAsync(int userId, int savedPaymentId, CancellationToken ct = default)
    {
        // Başkasının kaydıysa "bulunamadı" de (Id tahminiyle bilgi sızmasın).
        var saved = await _db.SavedPayments.FirstOrDefaultAsync(s => s.Id == savedPaymentId && s.UserId == userId, ct);
        if (saved is null)
            return ServiceResult<bool>.Fail(ErrorCode.NotFound, "Kayıtlı ödeme bulunamadı.");

        _db.SavedPayments.Remove(saved);
        _audit.Add(userId, "Kayıtlı Ödeme Silindi", new { SavedPaymentId = savedPaymentId });
        await _db.SaveChangesAsync(ct);

        return ServiceResult<bool>.Ok(true);
    }

    // ---------------- Yardımcılar ----------------

    /// <summary>Kurumdaki faturalardan cüzdanla ödenmiş olanları çıkarır; en eskiden yeniye sıralar.</summary>
    private async Task<List<DemoBill>> UnpaidBillsAsync(int billerId, string subscriberNo, DemoAccount account, CancellationToken ct)
    {
        var paid = await _db.PaidBills.AsNoTracking()
            .Where(p => p.BillerId == billerId && p.SubscriberNo == subscriberNo)
            .Select(p => p.Period)
            .ToListAsync(ct);

        return account.Bills
            .Where(b => !paid.Contains(b.Id))
            .OrderBy(b => b.Id)
            .ToList();
    }

    /// <summary>Bugünün tarihi, Türkiye saatine göre (son ödeme tarihi karşılaştırması için).</summary>
    private static DateOnly Today() => DateOnly.FromDateTime(TurkeyTime.FromUtc(DateTime.UtcNow));

    private static string NoRecordMessage(BillerCategory category) =>
        category == BillerCategory.Education
            ? "Bu üniversitede aktif öğrenci kaydı bulunamadı."
            : "Böyle bir abone kaydı bulunmuyor.";

    private static bool TryParseCategory(string? value, out BillerCategory category) =>
        Enum.TryParse(value, ignoreCase: true, out category)
        && Enum.IsDefined(category)
        && !int.TryParse(value, out _); // "1" gibi sayısal değerleri kabul etme

    private static string? ValidateNickname(string nickname) =>
        nickname.Length is 0 or > MaxNicknameLength
            ? $"Kayıt adı 1-{MaxNicknameLength} karakter olmalıdır (örn. \"Ev elektriği\")."
            : null;

    private static BillerDto ToDto(Biller b) =>
        new(b.Id, b.Name, b.ShortName, b.Category.ToString(), b.City, b.SubscriberNoLabel);

    private static SavedPaymentDto ToDto(SavedPayment s) => new(
        s.Id,
        s.Nickname,
        s.BillerId,
        s.Biller?.Name ?? "",
        s.Biller?.Category.ToString() ?? "",
        s.SubscriberNo,
        s.UsageCount,
        s.LastUsedAt);
}
