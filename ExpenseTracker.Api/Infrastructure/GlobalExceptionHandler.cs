using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ExpenseTracker.Api.Infrastructure;

public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // 1. 根據不同的例外型別，決定要回傳什麼 HTTP 狀態碼與標題
        var (statusCode, title) = exception switch
        {
            ArgumentException => (StatusCodes.Status400BadRequest, "請求參數錯誤"),
            InvalidOperationException => (StatusCodes.Status409Conflict, "操作衝突"),
            UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "驗證失敗"),
            _ => (StatusCodes.Status500InternalServerError, "伺服器內部錯誤")
			
        };

        // 2. 在伺服器後台紀錄錯誤（500 記 Error，商業邏輯擋下來的記 Warning）
        if (statusCode == StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "發生未預期的伺服器錯誤: {Message}", exception.Message);
        }
        else
        {
            _logger.LogWarning("業務邏輯攔截 ({StatusCode}): {Message}", statusCode, exception.Message);
        }

        // 3. 組裝標準的 ProblemDetails JSON
        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            // 安全性原則：500 錯誤不要把真實例外細節吐給前端，避免洩漏敏感資訊
            Detail = statusCode == StatusCodes.Status500InternalServerError
                ? "系統發生錯誤，請稍後再試。"
                : exception.Message,
            Instance = httpContext.Request.Path
        };

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);

        // 回傳 true 代表「這個錯誤我已經處理好了，不要再往下傳或噴黃頁」
        return true;
    }
}
