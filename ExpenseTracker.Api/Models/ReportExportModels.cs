namespace ExpenseTracker.Api.BackgroundJobs;

// 丟進 Channel<T> 的排隊任務
public record ReportExportJob(string JobId, int UserId, int Year);

// 存在 Redis 裡的任務狀態
public record ReportExportStatus(
    string JobId,
    string Status,      // "Pending" | "Processing" | "Completed" | "Failed"
    string? FilePath = null,
    string? ErrorMessage = null
);
