using Microsoft.EntityFrameworkCore;

namespace B16BufferC.App.Data;

public sealed class AppDbContext : DbContext
{
    public DbSet<CarrierEventEntity> CarrierEvents => Set<CarrierEventEntity>();
    public DbSet<AlarmEventEntity> AlarmEvents => Set<AlarmEventEntity>();
    public DbSet<OperationLogEntity> OperationLogs => Set<OperationLogEntity>();
    public DbSet<SCStateChangeEntity> SCStateChanges => Set<SCStateChangeEntity>();

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CarrierEventEntity>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Timestamp).IsDescending();
            e.HasIndex(x => new { x.UnitId, x.Timestamp });
            e.HasIndex(x => x.CarrierId);
        });
        modelBuilder.Entity<AlarmEventEntity>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.IsCleared, x.Timestamp });
        });
        modelBuilder.Entity<OperationLogEntity>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Timestamp).IsDescending();
        });
        modelBuilder.Entity<SCStateChangeEntity>(e =>
        {
            e.HasKey(x => x.Id);
        });
    }
}

public sealed class CarrierEventEntity
{
    public int Id { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public int CEID { get; set; }
    public int UnitId { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public string? CarrierId { get; set; }
    public string? CarrierLocation { get; set; }
    public int? IdReadStatus { get; set; }
}

public sealed class AlarmEventEntity
{
    public int Id { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public int AlarmCode { get; set; }
    public string AlarmText { get; set; } = string.Empty;
    public int UnitId { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public bool IsCleared { get; set; }
    public DateTimeOffset? ClearedAt { get; set; }
}

public sealed class OperationLogEntity
{
    public int Id { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public string Direction { get; set; } = string.Empty;
    public string StreamFunction { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
}

public sealed class SCStateChangeEntity
{
    public int Id { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public int FromState { get; set; }
    public int ToState { get; set; }
    public int FromControlState { get; set; }
    public int ToControlState { get; set; }
}
