using ExpenseTracker.Api.Data;
using ExpenseTracker.Api.DTOs;
using ExpenseTracker.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using System.Text.Json;

namespace ExpenseTracker.Api.Services;

public class TransactionService : ITransactionService
{
    private readonly AppDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IDistributedCache _cache;

    // 透過建構子注入 AppDbContext
    public TransactionService(AppDbContext context, ICurrentUserService currentUser, IDistributedCache cache)
    {
        _context = context;
        _currentUser = currentUser;
        _cache = cache;
    }

    public async Task<IEnumerable<TransactionResponse>> GetTransactionsAsync(int? month, int? categoryId, int page = 1, int pageSize = 10)
    {
        // IQueryable 延遲查詢：組裝好所有 SQL 條件後，最後 ToListAsync() 才會真正去撈資料庫
        var query = _context.Transactions
            .Include(t => t.Category) // 相當於 SQL 的 JOIN Categories
            .AsNoTracking()           // 純讀取不追蹤變更，提升查詢效能
            .AsQueryable();

        if (month.HasValue)
            query = query.Where(t => t.Date.Month == month.Value);

        if (categoryId.HasValue)
            query = query.Where(t => t.CategoryId == categoryId.Value);

        return await query
            .OrderByDescending(t => t.Date)
            .Skip((page - 1) * pageSize) // 分頁跳過筆數
            .Take(pageSize)              // 取得筆數
            .Select(t => new TransactionResponse(
                t.Id, t.Amount, t.Date, t.Note, t.CategoryId, t.Category.Name))
            .ToListAsync();
    }

    public async Task<TransactionResponse> CreateTransactionAsync(CreateTransactionRequest request)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("無法識別目前使用者身分。");

        // 商業邏輯檢查：確認分類存在
        var category = await _context.Categories.FindAsync(request.CategoryId)
            ?? throw new ArgumentException($"找不到 ID 為 {request.CategoryId} 的分類");

        var entity = new Transaction
        {
            Amount = request.Amount,
            Date = request.Date,
            Note = request.Note,
            CategoryId = request.CategoryId,
            UserId = userId
        };

        _context.Transactions.Add(entity);
        await _context.SaveChangesAsync();
        await _cache.RemoveAsync(GetAnnualReportCacheKey(userId, entity.Date.Year));



        return new TransactionResponse(
            entity.Id, entity.Amount, entity.Date, entity.Note, category.Id, category.Name);
    }

    public async Task<TransactionResponse?> UpdateTransactionAsync(int id, UpdateTransactionRequest request)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("無法識別目前使用者身分。");

        var entity = await _context.Transactions.FindAsync(id);
        if (entity == null)
        {
            return null; 
        }
        var category = await _context.Categories.FindAsync(request.CategoryId)
            ?? throw new ArgumentException($"找不到 ID 為 {request.CategoryId} 的分類");

        entity.Amount = request.Amount;
        entity.Date = request.Date;
        entity.Note = request.Note;
        entity.CategoryId = request.CategoryId;

        await _context.SaveChangesAsync();
        await _cache.RemoveAsync(GetAnnualReportCacheKey(userId, entity.Date.Year));



        return new TransactionResponse(
            entity.Id, entity.Amount, entity.Date, entity.Note, category.Id, category.Name);
    }

    public async Task<TransactionResponse?> DeleteTransactionAsync(int id)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("無法識別目前使用者身分。");

        var entity = await _context.Transactions
        .Include(t => t.Category)
        .FirstOrDefaultAsync(t => t.Id == id);
        if (entity == null)
        {
            return null;
        }
        _context.Transactions.Remove(entity);
        await _context.SaveChangesAsync();
        await _cache.RemoveAsync(GetAnnualReportCacheKey(userId, entity.Date.Year));



        return new TransactionResponse(
        entity.Id, entity.Amount, entity.Date, entity.Note, entity.CategoryId, entity.Category.Name);
    }

    public async Task<MonthlySummaryResponse> GetMonthlySummaryAsync(int year, int month)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("無法識別目前使用者身分。");

        if (month is < 1 or > 12)
        {
            throw new ArgumentException("月份必須介於 1 到 12 之間。");
        }

        // 1. 取得該使用者的預算上限
        var monthlyBudget = await _context.Users
            .Where(u => u.Id == userId)
            .Select(u => u.MonthlyBudget)
            .FirstOrDefaultAsync();

        // 2. 用 SQL 範圍查詢指定月份（比寫 t.Date.Month == month 更利於 SQL Server 走索引）
        var startDate = new DateTime(year, month, 1);
        var endDate = startDate.AddMonths(1);

        var monthTransactions = _context.Transactions
            .AsNoTracking()
            .Where(t => t.Date >= startDate && t.Date < endDate);

        // 3. 透過 SumAsync 直接在資料庫完成加總
        var totalExpense = await monthTransactions
            .Where(t => t.Category.Type == "Expense")
            .SumAsync(t => t.Amount);

        var totalIncome = await monthTransactions
            .Where(t => t.Category.Type == "Income")
            .SumAsync(t => t.Amount);

        // 4. 計算使用率與警告標記（避免除以 0）
        decimal usagePercentage = 0;
        bool isOverBudgetWarning = false;
        bool isOverBudget = false;

        if (monthlyBudget > 0)
        {
            usagePercentage = Math.Round((totalExpense / monthlyBudget) * 100, 1);
            isOverBudgetWarning = usagePercentage >= 80;
            isOverBudget = usagePercentage > 100;
        }

        return new MonthlySummaryResponse(
            Year: year,
            Month: month,
            TotalExpense: totalExpense,
            TotalIncome: totalIncome,
            MonthlyBudget: monthlyBudget,
            UsagePercentage: usagePercentage,
            IsOverBudgetWarning: isOverBudgetWarning,
            IsOverBudget: isOverBudget
        );
    }

    public async Task<decimal> UpdateMonthlyBudgetAsync(decimal monthlyBudget)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("無法識別目前使用者身分。");

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId)
            ?? throw new InvalidOperationException("找不到目前使用者。");

        user.MonthlyBudget = monthlyBudget;
        await _context.SaveChangesAsync();

        return user.MonthlyBudget;
    }
    // 統一產生每個使用者、每個年份專屬的 Cache Key（避免 A 拿到 B 的快取！）
    private static string GetAnnualReportCacheKey(int userId, int year)
        => $"annual_report_{userId}_{year}";

    public async Task<AnnualReportResponse> GetAnnualReportAsync(int year)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("無法識別目前使用者身分。");

        var cacheKey = GetAnnualReportCacheKey(userId, year);

        var cachedJson = await _cache.GetStringAsync(cacheKey);
        if (!string.IsNullOrEmpty(cachedJson))
        {
            return JsonSerializer.Deserialize<AnnualReportResponse>(cachedJson)!;
        }

        // 快取未命中 (Cache Miss)，去 SQL Server 做聚合查詢
        var startDate = new DateTime(year, 1, 1);
        var endDate = startDate.AddYears(1);

        var rawItems = await _context.Transactions
            .AsNoTracking()
            .Where(t => t.Date >= startDate && t.Date < endDate && t.Category.Type == "Expense")
            .GroupBy(t => new { t.Date.Month, t.Category.Name })
            .Select(g => new
            {
                g.Key.Month,
                CategoryName = g.Key.Name,
                TotalAmount = g.Sum(t => t.Amount)
            })
            .OrderBy(x => x.Month)
            .ThenByDescending(x => x.TotalAmount)
            .ToListAsync();

        var items = rawItems
            .Select(x => new AnnualCategoryExpenseDto(x.Month, x.CategoryName, x.TotalAmount))
            .ToList();

        var report = new AnnualReportResponse(year, items.Sum(x => x.TotalAmount), items);

        // 寫入快取（設定絕對過期時間 10 分鐘，滑動過期 2 分鐘）
        var cacheOptions = new DistributedCacheEntryOptions()
            .SetAbsoluteExpiration(TimeSpan.FromMinutes(10))
            .SetSlidingExpiration(TimeSpan.FromMinutes(2));

        await _cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(report), cacheOptions);

        return report;
    }

}
