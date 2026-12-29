using System.Text;
using System.Text.Json;
using ExpenseTracker.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;

namespace ExpenseTracker.Api.BackgroundJobs;

public class ReportExportBackgroundService : BackgroundService
{
    private readonly ReportExportQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ReportExportBackgroundService> _logger;
    private readonly string _exportFolder;

    public ReportExportBackgroundService(
        ReportExportQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<ReportExportBackgroundService> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _exportFolder = Path.Combine(Path.GetTempPath(), "ExpenseTrackerExports");
        Directory.CreateDirectory(_exportFolder);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("報表匯出背景服務已啟動");

        while (!stoppingToken.IsCancellationRequested)
        {
            ReportExportJob job;
            try
            {
                job = await _queue.DequeueAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            await ProcessJobAsync(job, stoppingToken);
        }
    }

    private async Task ProcessJobAsync(ReportExportJob job, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cache = scope.ServiceProvider.GetRequiredService<IDistributedCache>();
        var statusKey = $"export_job_{job.JobId}";

        try
        {
            // 1. 更新狀態為 Processing
            await SaveStatusAsync(cache, statusKey, new ReportExportStatus(job.JobId, "Processing"), ct);

            // 2. 查詢該使用者與年份的資料（記得 IgnoreQueryFilters，因為背景執行緒沒有 HttpContext）
            var startDate = new DateTime(job.Year, 1, 1);
            var endDate = startDate.AddYears(1);

            var transactions = await dbContext.Transactions
                .AsNoTracking()
                .IgnoreQueryFilters()
                .Include(t => t.Category)
                .Where(t => t.UserId == job.UserId && t.Date >= startDate && t.Date < endDate)
                .OrderBy(t => t.Date)
                .Select(t => new
                {
                    t.Date,
                    CategoryName = t.Category.Name,
                    CategoryType = t.Category.Type,
                    t.Amount,
                    t.Note
                })
                .ToListAsync(ct);

            // 3. 組裝 CSV 內容（加上 UTF-8 BOM，避免 Excel 開啟中文變亂碼）
            var sb = new StringBuilder();
            sb.AppendLine("Date,Category,Type,Amount,Note");
            foreach (var t in transactions)
            {
                var safeNote = (t.Note ?? string.Empty).Replace("\"", "\"\"");
                sb.AppendLine($"{t.Date:yyyy-MM-dd},{t.CategoryName},{t.CategoryType},{t.Amount},\"{safeNote}\"");
            }

            var filePath = Path.Combine(_exportFolder, $"report_{job.UserId}_{job.Year}_{job.JobId}.csv");
            await File.WriteAllTextAsync(filePath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), ct);

            // 4. 更新狀態為 Completed
            await SaveStatusAsync(cache, statusKey, new ReportExportStatus(job.JobId, "Completed", filePath), ct);
            _logger.LogInformation("報表匯出完成: JobId={JobId}, Rows={Count}", job.JobId, transactions.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "報表匯出失敗: JobId={JobId}", job.JobId);
            await SaveStatusAsync(cache, statusKey, new ReportExportStatus(job.JobId, "Failed", ErrorMessage: ex.Message), ct);
        }
    }

    private static Task SaveStatusAsync(IDistributedCache cache, string key, ReportExportStatus status, CancellationToken ct)
    {
        var options = new DistributedCacheEntryOptions()
            .SetAbsoluteExpiration(TimeSpan.FromHours(1));

        return cache.SetStringAsync(key, JsonSerializer.Serialize(status), options, ct);
    }
}
