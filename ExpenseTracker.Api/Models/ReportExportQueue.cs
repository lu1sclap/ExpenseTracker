using System.Threading.Channels;

namespace ExpenseTracker.Api.BackgroundJobs;

public class ReportExportQueue
{
    private readonly Channel<ReportExportJob> _channel;

    public ReportExportQueue()
    {
        // 使用 BoundedChannel 限制最大排隊數量，避免瞬間大量請求把記憶體撐爆
        var options = new BoundedChannelOptions(100)
        {
            FullMode = BoundedChannelFullMode.Wait
        };
        _channel = Channel.CreateBounded<ReportExportJob>(options);
    }

    public ValueTask EnqueueAsync(ReportExportJob job, CancellationToken ct = default)
        => _channel.Writer.WriteAsync(job, ct);

    public ValueTask<ReportExportJob> DequeueAsync(CancellationToken ct)
        => _channel.Reader.ReadAsync(ct);
}
