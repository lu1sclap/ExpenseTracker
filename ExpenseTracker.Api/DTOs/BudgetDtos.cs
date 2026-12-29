using System.ComponentModel.DataAnnotations;

namespace ExpenseTracker.Api.DTOs;

public record UpdateBudgetRequest(
    [Range(0, double.MaxValue, ErrorMessage = "每月預算不可為負數")]
    decimal MonthlyBudget
);

public record MonthlySummaryResponse(
    int Year,
    int Month,
    decimal TotalExpense,
    decimal TotalIncome,
    decimal MonthlyBudget,
    decimal UsagePercentage,      // 目前預算使用率（例如 85.5）
    bool IsOverBudgetWarning,     // 是否超過 80% 警告門檻
    bool IsOverBudget             // 是否已經超支（> 100%）
);
