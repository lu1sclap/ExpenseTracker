using System.Diagnostics;

namespace ExpenseTracker.Api.Infrastructure;

public class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    // _next 代表洋蔥管線中的「下一層」
    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // 【進去之前】啟動碼表
        var stopwatch = Stopwatch.StartNew();
        var method = context.Request.Method;
        var path = context.Request.Path;

        try
        {
            // 把球交給下一層（可能是 ExceptionHandler、Routing、或你的 Controller）
            await _next(context);
        }
        finally
        {
            // 【出來之後】無論成功或發生例外，都會經過這裡停止碼表並紀錄
            stopwatch.Stop();
            var statusCode = context.Response.StatusCode;

            _logger.LogInformation(
                "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs} ms",
                method,
                path,
                statusCode,
                stopwatch.ElapsedMilliseconds
            );
        }
    }
}
