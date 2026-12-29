namespace ExpenseTracker.Api.Entities;

public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public decimal MonthlyBudget { get; set; } = 0; // 每月預算上限
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // 導覽屬性（一位使用者擁有多個分類與多筆交易）
    public ICollection<Category> Categories { get; set; } = new List<Category>();
    public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
}
