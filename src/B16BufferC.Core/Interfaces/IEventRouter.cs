using B16BufferC.Core.Models;

namespace B16BufferC.Core.Interfaces;

/// <summary>事件路由器 — 将 PLC 事件分发到 Secs/SignalR/DB</summary>
public interface IEventRouter
{
    Task RouteCarrierEventAsync(int ceid, PlcUnitData data, CancellationToken ct = default);
    Task RouteUnitEventAsync(int ceid, PlcUnitData data, CancellationToken ct = default);
    Task RouteSCStateEventAsync(int ceid, SCState from, SCState to, CancellationToken ct = default);
    Task RouteAlarmEventAsync(int ceid, PlcUnitData data, CancellationToken ct = default);
}
