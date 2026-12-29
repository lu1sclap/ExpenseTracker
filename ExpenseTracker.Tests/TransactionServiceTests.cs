using ExpenseTracker.Api.Data;
using ExpenseTracker.Api.Entities;
using ExpenseTracker.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Moq;

namespace ExpenseTracker.Tests;

public class TransactionServiceTests
{
    /// <summary>
    /// 輔助方法：為每個測試建立獨立的 InMemory 資料庫，避免測試之間資料互相干擾
    /// </summary>
    private static (AppDbContext context, Mock<ICurrentUserService> mockCurrentUser) CreateTestContext(int userId)
    {
        var mockCurrentUser = new Mock<ICurrentUserService>();
        mockCurrentUser.Setup(u => u.UserId).Returns(userId);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        var context = new AppDbContext(options, mockCurrentUser.Object);
        return (context, mockCurrentUser);
    }

    [Theory]
    [InlineData(790, 1000, 79.0, false, false)]   // 低於 80%：不警告、不超支
    [InlineData(800, 1000, 80.0, true, false)]    // 剛好 80%：觸發警告、未超支
    [InlineData(1050, 1000, 105.0, true, true)]   // 超過 100%：觸發警告且超支
    [InlineData(500, 0, 0.0, false, false)]       // 未設定預算 (0)：避免除以零
    public async Task GetMonthlySummaryAsync_ShouldCalculateBudgetWarningsCorrectly(
        decimal expenseAmount,
        decimal monthlyBudget,
        decimal expectedPercentage,
        bool expectedWarning,
        bool expectedOverBudget)
    {
        // Arrange（準備測試環境與假資料）
        const int testUserId = 1;
        var (context, mockCurrentUser) = CreateTestContext(testUserId);

        var user = new User { Id = testUserId, Email = "test@example.com", PasswordHash = "hash", MonthlyBudget = monthlyBudget };
        var category = new Category { Id = 1, Name = "餐飲", Type = "Expense", UserId = testUserId };
        var transaction = new Transaction
        {
            Id = 1,
            Amount = expenseAmount,
            Date = new DateTime(2026, 12, 15),
            Note = "測試消費",
            CategoryId = category.Id,
            Category = category,
            UserId = testUserId
        };

        context.Users.Add(user);
        context.Categories.Add(category);
        context.Transactions.Add(transaction);
        await context.SaveChangesAsync();

		var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
		var service = new TransactionService(context, mockCurrentUser.Object, cache);


        // Act（執行受測方法）
        var result = await service.GetMonthlySummaryAsync(2026, 12);

        // Assert（驗證結果是否符合預期）
        Assert.Equal(expenseAmount, result.TotalExpense);
        Assert.Equal(monthlyBudget, result.MonthlyBudget);
        Assert.Equal(expectedPercentage, result.UsagePercentage);
        Assert.Equal(expectedWarning, result.IsOverBudgetWarning);
        Assert.Equal(expectedOverBudget, result.IsOverBudget);
    }

    [Fact]
    public async Task GetMonthlySummaryAsync_ShouldIsolateOtherUsersTransactions()
    {
        // Arrange：準備兩位使用者（User 1 消費 200、User 2 消費 9000）
        const int currentUserId = 1;
        var (context, mockCurrentUser) = CreateTestContext(currentUserId);

        var user1 = new User { Id = 1, Email = "a@example.com", PasswordHash = "hash", MonthlyBudget = 1000 };
        var user2 = new User { Id = 2, Email = "b@example.com", PasswordHash = "hash", MonthlyBudget = 1000 };
        var cat1 = new Category { Id = 1, Name = "餐飲", Type = "Expense", UserId = 1 };
        var cat2 = new Category { Id = 2, Name = "餐飲", Type = "Expense", UserId = 2 };

        context.Users.AddRange(user1, user2);
        context.Categories.AddRange(cat1, cat2);
        context.Transactions.AddRange(
            new Transaction { Id = 1, Amount = 200, Date = new DateTime(2026, 12, 10), CategoryId = 1, Category = cat1, UserId = 1 },
            new Transaction { Id = 2, Amount = 9000, Date = new DateTime(2026, 12, 10), CategoryId = 2, Category = cat2, UserId = 2 }
        );
        await context.SaveChangesAsync();

		var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
		var service = new TransactionService(context, mockCurrentUser.Object, cache);


        // Act
        var result = await service.GetMonthlySummaryAsync(2026, 12);

        // Assert：透過 Global Query Filters，User 1 只會算到自己的 200 元
        Assert.Equal(200, result.TotalExpense);
        Assert.False(result.IsOverBudgetWarning);
    }
}
