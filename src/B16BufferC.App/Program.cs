using B16BufferC.App;
using B16BufferC.App.Hubs;
using B16BufferC.Core;
using B16BufferC.Core.Interfaces;
using B16BufferC.Core.Models;
using B16BufferC.Plc;
using Microsoft.AspNetCore.SignalR;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddBufferC(builder.Configuration);

var app = builder.Build();
app.MapHub<BufferCHub>("/bufferhub");
app.MapGet("/", () => "Buffer C Service Running");

// --- 模拟 PLC 数据接口 (开发/测试用) ---
app.MapPost("/api/simulate", async (
    HttpRequest request,
    IStateCache cache,
    IEventRouter router,
    IHubContext<BufferCHub> hub,
    CancellationToken ct) =>
{
    var json = await new StreamReader(request.Body).ReadToEndAsync(ct);
    if (string.IsNullOrWhiteSpace(json))
        return Results.BadRequest("Empty body");

    List<PlcUnitData> dataList;
    try
    {
        var plcType = request.Query["type"] == "16" ? PlcType.Port16 : PlcType.Port8;
        dataList = PlcJsonParser.ParseAndValidate(json, plcType);
    }
    catch (Exception ex)
    {
        return Results.BadRequest($"Parse error: {ex.Message}");
    }

    var detector = new EdgeDetector();
    var results = new List<object>();

    foreach (var data in dataList)
    {
        if (!data.PortExists) continue;

        var old = cache.Get(data.DeviceName, data.UnitId);
        if (old != null)
        {
            var changes = detector.DetectChanges(data.DeviceName, data.UnitId, old, data);
            foreach (var c in changes)
            {
                var ceid = B16BufferC.Secs.SecsEventBuilder.GetCEIDFromFieldChange(c.FieldName, c.OldValue, c.NewValue);
                if (ceid.HasValue)
                {
                    await router.RouteCarrierEventAsync(ceid.Value, data, ct);
                }
            }
        }
        cache.Update(data.DeviceName, data.UnitId, data);

        // Push to dashboard
        await hub.Clients.All.SendAsync("UnitUpdate", new
        {
            DeviceName = data.DeviceName,
            UnitId = data.UnitId,
            PortExists = data.PortExists,
            CarrierPresent = data.CarrierPresent,
            CarrierId = data.CarrierId,
            UnitAlarm = data.UnitAlarm
        }, ct);

        results.Add(new { data.DeviceName, data.UnitId, changes = old != null ? "detected" : "initial" });
    }

    return Results.Ok(new { count = results.Count, units = results });
});

// --- 生成模拟数据接口 (自动填充) ---
app.MapPost("/api/simulate/auto", async (
    IStateCache cache,
    IHubContext<BufferCHub> hub) =>
{
    var random = new Random();
    var results = new List<object>();

    for (int plc = 1; plc <= 15; plc++)
    {
        var plcName = $"PLC-{plc:D2}";
        var maxPorts = plc <= 11 ? 8 : 16;

        for (int port = 1; port <= 16; port++)
        {
            var portExists = port <= maxPorts;
            var hasCarrier = portExists && random.Next(3) == 0; // 1/3 chance
            var hasAlarm = portExists && random.Next(20) == 0;   // 1/20 chance

            var data = new PlcUnitData
            {
                DeviceName = plcName,
                UnitId = port,
                PortExists = portExists,
                DeviceStatus = portExists ? "ONLINE" : "OFFLINE",
                UnitServiceStatus = portExists ? "IN_SERVICE" : "OUT_OF_SERVICE",
                ControlState = portExists ? 5 : 1,
                SCState = portExists ? 3 : 1,
                SubState = hasAlarm ? "ALARM" : "NO_ALARM",
                CarrierPresent = hasCarrier,
                CarrierId = hasCarrier ? $"CARR-{random.Next(10000, 99999)}" : "",
                CarrierIdReadStatus = 0,
                CarrierState = hasCarrier ? "STORED" : "INSTALLED",
                CarrierLocation = $"BUFFER{port:D2}",
                PositionSensor = hasCarrier,
                LightCurtain = false,
                DoorStatus = "CLOSED",
                BcrStatus = "IDLE",
                AlarmCode = hasAlarm ? 1015 : 0,
                AlarmText = hasAlarm ? "Simulated Alarm" : "",
                UnitAlarm = hasAlarm
            };

            cache.Update(plcName, port, data);

            await hub.Clients.All.SendAsync("UnitUpdate", new
            {
                DeviceName = plcName,
                UnitId = port,
                PortExists = portExists,
                CarrierPresent = hasCarrier,
                CarrierId = data.CarrierId,
                UnitAlarm = hasAlarm
            });

            results.Add(new { plcName, port, hasCarrier, hasAlarm });
        }
    }

    return Results.Ok(new { count = results.Count, carriers = results.Count(r => ((dynamic)r).hasCarrier), alarms = results.Count(r => ((dynamic)r).hasAlarm) });
});

app.Run();
