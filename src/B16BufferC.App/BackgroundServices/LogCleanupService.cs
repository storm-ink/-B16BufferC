using B16BufferC.App.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace B16BufferC.App.BackgroundServices;

/// <summary>90 天日志清理后台服务</summary>
public sealed class LogCleanupService : BackgroundService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly int _retentionDays;

    public LogCleanupService(IDbContextFactory<AppDbContext> dbFactory,
        IConfiguration config)
    {
        _dbFactory = dbFactory;
        _retentionDays = config.GetValue("LogRetentionDays", 90);
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromHours(24), ct);
            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(ct);
                var cutoff = DateTimeOffset.UtcNow.AddDays(-_retentionDays);
                await db.CarrierEvents.Where(e => e.Timestamp < cutoff).ExecuteDeleteAsync(ct);
                await db.AlarmEvents.Where(e => e.Timestamp < cutoff).ExecuteDeleteAsync(ct);
                await db.OperationLogs.Where(e => e.Timestamp < cutoff).ExecuteDeleteAsync(ct);
                await db.SCStateChanges.Where(e => e.Timestamp < cutoff).ExecuteDeleteAsync(ct);
            }
            catch (Exception)
            {
                // Log and continue — cleanup should never crash the service
            }
        }
    }
}
