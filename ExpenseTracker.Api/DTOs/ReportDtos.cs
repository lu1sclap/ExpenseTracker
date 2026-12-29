namespace ExpenseTracker.Api.DTOs;

public record AnnualCategoryExpenseDto(
    int Month,
    string CategoryName,
    decimal TotalAmount
);

public record AnnualReportResponse(
    int Year,
    decimal GrandTotal,
    List<AnnualCategoryExpenseDto> Items
);
