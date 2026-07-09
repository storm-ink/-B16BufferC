using B16BufferC.App.Data;
using B16BufferC.App.Hubs;
using B16BufferC.Core;
using B16BufferC.Core.Interfaces;
using B16BufferC.Core.Models;
using B16BufferC.Secs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace B16BufferC.App;

/// <summary>事件路由器 — PLC 事件分发到 Secs/SignalR/DB</summary>
public sealed class EventRouter : IEventRouter
{
    private readonly SecsConnectionManager _secs;
    private readonly IHubContext<BufferCHub> _hub;
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ILogger<EventRouter> _logger;

    public EventRouter(SecsConnectionManager secs, IHubContext<BufferCHub> hub,
        IDbContextFactory<AppDbContext> dbFactory, ILogger<EventRouter> logger)
    {
        _secs = secs; _hub = hub; _dbFactory = dbFactory; _logger = logger;
    }

    public async Task RouteCarrierEventAsync(int ceid, PlcUnitData data,
        CancellationToken ct = default)
    {
        _logger.LogInformation("Carrier event CEID={Ceid} Unit={Unit}", ceid, data.UnitId);
        await _hub.Clients.All.SendAsync("CarrierEvent", new { Ceid = ceid, CarrierId = data.CarrierId, UnitId = data.UnitId, Timestamp = DateTimeOffset.UtcNow }, ct);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        db.CarrierEvents.Add(new CarrierEventEntity
        {
            Timestamp = DateTimeOffset.UtcNow, CEID = ceid,
            UnitId = data.UnitId, DeviceName = data.DeviceName,
            CarrierId = data.CarrierId, CarrierLocation = data.CarrierLocation,
            IdReadStatus = ceid == CEID.CarrierIDRead ? data.CarrierIdReadStatus : null
        });
        await db.SaveChangesAsync(ct);
    }

    public Task RouteUnitEventAsync(int ceid, PlcUnitData data,
        CancellationToken ct = default)
    {
        _logger.LogInformation("Unit event CEID={Ceid} Unit={Unit}", ceid, data.UnitId);
        return Task.CompletedTask;
    }

    public async Task RouteSCStateEventAsync(int ceid, SCState from, SCState to,
        CancellationToken ct = default)
    {
        _logger.LogInformation("SCState {From}→{To}", from, to);
        await _hub.Clients.All.SendAsync("SCStateChange", new { FromState = (int)from, ToState = (int)to, Timestamp = DateTimeOffset.UtcNow }, ct);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        db.SCStateChanges.Add(new SCStateChangeEntity
        {
            Timestamp = DateTimeOffset.UtcNow, FromState = (int)from, ToState = (int)to
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task RouteAlarmEventAsync(int ceid, PlcUnitData data,
        CancellationToken ct = default)
    {
        _logger.LogWarning("Alarm CEID={Ceid} Code={Code} Unit={Unit}",
            ceid, data.AlarmCode, data.UnitId);
        await _hub.Clients.All.SendAsync("AlarmEvent", new { AlarmCode = data.AlarmCode, AlarmText = data.AlarmText, UnitId = data.UnitId, IsSet = ceid == CEID.AlarmSet || ceid == CEID.UnitAlarmSet, Timestamp = DateTimeOffset.UtcNow }, ct);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        db.AlarmEvents.Add(new AlarmEventEntity
        {
            Timestamp = DateTimeOffset.UtcNow, AlarmCode = data.AlarmCode,
            AlarmText = data.AlarmText, UnitId = data.UnitId,
            DeviceName = data.DeviceName,
            IsCleared = ceid == CEID.AlarmCleared || ceid == CEID.UnitAlarmCleared
        });
        await db.SaveChangesAsync(ct);
    }
}
