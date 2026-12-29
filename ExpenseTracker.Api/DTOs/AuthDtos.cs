using System.ComponentModel.DataAnnotations;

namespace ExpenseTracker.Api.DTOs;

public record RegisterRequest(
    [Required(ErrorMessage = "Email 為必填")]
    [EmailAddress(ErrorMessage = "Email 格式不正確")]
    string Email,

    [Required(ErrorMessage = "密碼為必填")]
    [MinLength(6, ErrorMessage = "密碼長度至少需要 6 個字元")]
    string Password,

    [Range(0, double.MaxValue, ErrorMessage = "每月預算不可為負數")]
    decimal MonthlyBudget = 0
);

public record LoginRequest(
    [Required(ErrorMessage = "Email 為必填")]
    [EmailAddress(ErrorMessage = "Email 格式不正確")]
    string Email,

    [Required(ErrorMessage = "密碼為必填")]
    string Password
);

public record AuthResponse(
    int UserId,
    string Email,
    string Token,
    DateTime ExpiresAt
);
