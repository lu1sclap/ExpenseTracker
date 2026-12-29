using System.ComponentModel.DataAnnotations;

namespace ExpenseTracker.Api.DTOs;

// 新增消費紀錄
public record CreateTransactionRequest(
    [Range(0.01, double.MaxValue, ErrorMessage = "金額必須大於 0")]
    decimal Amount, 

    [Required(ErrorMessage = "交易日期為必填")] 
    DateTime Date,

    [MaxLength(200, ErrorMessage = "備註不可超過 200 字")]
    string? Note,

    [Range(1, int.MaxValue, ErrorMessage = "分類 ID 必須為正整數")]
    int CategoryId
);

// 修改消費紀錄
public record UpdateTransactionRequest(
    [Range(0.01, double.MaxValue, ErrorMessage = "金額必須大於 0")]
    decimal Amount,

    [Required(ErrorMessage = "交易日期為必填")]
    DateTime Date,

    [MaxLength(200, ErrorMessage = "備註不可超過 200 字")]
    string? Note,

    [Range(1, int.MaxValue, ErrorMessage = "分類 ID 必須為正整數")]
    int CategoryId,

    [Range(1, int.MaxValue, ErrorMessage = "分類 ID 必須為正整數")]
    int UserId
);

// 回傳給前端看
public record TransactionResponse(int Id, decimal Amount, DateTime Date, string? Note, int CategoryId, string CategoryName);


