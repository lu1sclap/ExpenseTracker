using System.Text.Json;
using ExpenseTracker.Api.BackgroundJobs;
using ExpenseTracker.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;

namespace ExpenseTracker.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class ReportsController : ControllerBase
{
    private readonly ReportExportQueue _queue;
    private readonly IDistributedCache _cache;
    private readonly ICurrentUserService _currentUser;

    public ReportsController(
        ReportExportQueue queue,
        IDistributedCache cache,
        ICurrentUserService currentUser)
    {
        _queue = queue;
        _cache = cache;
        _currentUser = currentUser;
    }

    // 1. 發起非同步匯出任務（立刻回傳 202 Accepted）
    [HttpPost("export")]
    public async Task<IActionResult> RequestExport([FromQuery] int year)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("無法識別目前使用者身分。");

        var jobId = Guid.NewGuid().ToString("N");
        var status = new ReportExportStatus(jobId, "Pending");

        await _cache.SetStringAsync(
            $"export_job_{jobId}",
            JsonSerializer.Serialize(status),
            new DistributedCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromHours(1)));

        await _queue.EnqueueAsync(new ReportExportJob(jobId, userId, year));

        return Accepted(new
        {
            jobId,
            status = "Pending",
            statusUrl = Url.Action(nameof(GetExportStatus), new { jobId })
        });
    }

    // 2. 查詢任務狀態
    [HttpGet("export/{jobId}/status")]
    public async Task<IActionResult> GetExportStatus(string jobId)
    {
        var json = await _cache.GetStringAsync($"export_job_{jobId}");
        if (string.IsNullOrEmpty(json))
            return NotFound(new { message = "找不到該匯出任務或已過期。" });

        return Ok(JsonSerializer.Deserialize<ReportExportStatus>(json));
    }

    // 3. 下載產好的 CSV 檔案
    [HttpGet("export/{jobId}/download")]
    public async Task<IActionResult> DownloadExport(string jobId)
    {
        var json = await _cache.GetStringAsync($"export_job_{jobId}");
        if (string.IsNullOrEmpty(json))
            return NotFound(new { message = "找不到該匯出任務或已過期。" });

        var status = JsonSerializer.Deserialize<ReportExportStatus>(json)!;
        if (status.Status != "Completed" || string.IsNullOrEmpty(status.FilePath) || !System.IO.File.Exists(status.FilePath))
            return Conflict(new { message = $"任務尚未完成，目前狀態：{status.Status}" });

        var bytes = await System.IO.File.ReadAllBytesAsync(status.FilePath);
        return File(bytes, "text/csv; charset=utf-8", $"expense_report_{jobId}.csv");
    }
}
