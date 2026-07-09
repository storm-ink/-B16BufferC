using B16BufferC.Core.Interfaces;

namespace B16BufferC.Plc;

/// <summary>PLC 指令下发 — 通过 Modbus 写寄存器控制 PLC</summary>
public sealed class PlcCommandWriter
{
    private readonly Dictionary<string, IPlcConnection> _connections;

    public PlcCommandWriter(Dictionary<string, IPlcConnection> connections)
        => _connections = connections;

    public async Task SendPauseAsync(string deviceName, CancellationToken ct = default)
        => await GetConnection(deviceName).WriteAsync(0, "PAUSE", null, ct);

    public async Task SendResumeAsync(string deviceName, CancellationToken ct = default)
        => await GetConnection(deviceName).WriteAsync(0, "RESUME", null, ct);

    public async Task SendUnlockAsync(string deviceName, int unitId, CancellationToken ct = default)
        => await GetConnection(deviceName).WriteAsync(unitId, "UNLOCK", null, ct);

    public async Task SendInventoryAsync(string deviceName, int unitId,
        string carrierId, string carrierLocation, CancellationToken ct = default)
        => await GetConnection(deviceName).WriteAsync(unitId, "INVENTORY",
            new { CarrierId = carrierId, CarrierLocation = carrierLocation }, ct);

    private IPlcConnection GetConnection(string deviceName)
        => _connections.TryGetValue(deviceName, out var conn)
            ? conn
            : throw new ArgumentException($"PLC {deviceName} 未找到");
}
