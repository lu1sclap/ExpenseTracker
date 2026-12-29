using ExpenseTracker.Api.Entities;
using ExpenseTracker.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Data;

public class AppDbContext : DbContext
{
    private readonly ICurrentUserService? _currentUser;
    public AppDbContext(DbContextOptions<AppDbContext> options,ICurrentUserService? currentUser = null) : base(options) 
    { 
        _currentUser = currentUser;
    }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Transaction> Transactions => Set<Transaction>();

    public DbSet<User> Users => Set<User>();
    private int? CurrentUserId => _currentUser?.UserId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
		modelBuilder.Entity<Transaction>()
            .Property(t => t.Amount)
            .HasColumnType("decimal(18,2)");


        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();

        // 因為 User -> Category -> Transaction 和 User -> Transaction 同時存在，
        // SQL Server 不允許兩條路徑都是 Cascade Delete，因此這裡把 User -> Transaction 設成 Restrict 最安全！
        modelBuilder.Entity<Transaction>()
            .HasOne(t => t.Category)
            .WithMany(c => c.Transactions)
            .HasForeignKey(t => t.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Category>()
            .HasQueryFilter(c => c.UserId == CurrentUserId);

        modelBuilder.Entity<Transaction>()
            .HasQueryFilter(t => t.UserId == CurrentUserId);

    }
}
