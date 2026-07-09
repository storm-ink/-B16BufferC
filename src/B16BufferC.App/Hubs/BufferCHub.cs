using Microsoft.AspNetCore.SignalR;

namespace B16BufferC.App.Hubs;

/// <summary>SignalR Hub — PLC 状态变更推送 Web 前端</summary>
public sealed class BufferCHub : Hub
{
    public async Task SendUnitUpdate(object data)
        => await Clients.All.SendAsync("UnitUpdate", data);

    public async Task SendCarrierEvent(int ceid, string carrierId, int unitId)
        => await Clients.All.SendAsync("CarrierEvent", new
        {
            Ceid = ceid, CarrierId = carrierId, UnitId = unitId,
            Timestamp = DateTimeOffset.UtcNow
        });

    public async Task SendAlarmEvent(int alarmCode, string alarmText, int unitId, bool isSet)
        => await Clients.All.SendAsync("AlarmEvent", new
        {
            AlarmCode = alarmCode, AlarmText = alarmText,
            UnitId = unitId, IsSet = isSet, Timestamp = DateTimeOffset.UtcNow
        });

    public async Task SendSCStateChange(int fromState, int toState,
        int fromControlState, int toControlState)
        => await Clients.All.SendAsync("SCStateChange", new
        {
            FromState = fromState, ToState = toState,
            FromControlState = fromControlState, ToControlState = toControlState,
            Timestamp = DateTimeOffset.UtcNow
        });
}
