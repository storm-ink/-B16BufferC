namespace B16BufferC.Core.Models;

/// <summary>Buffer Unit 领域模型 — SVID 29 EnhancedUnits</summary>
public sealed class UnitInfo
{
    public string DeviceName { get; set; } = string.Empty;
    public int UnitId { get; set; }
    public bool PortExists { get; set; }
    public DeviceStatus DeviceStatus { get; set; } = DeviceStatus.OFFLINE;
    public UnitServiceStatus ServiceStatus { get; set; } = UnitServiceStatus.OUT_OF_SERVICE;
    public SCState SCState { get; set; } = SCState.INIT;
    public ControlState ControlState { get; set; } = ControlState.OFFLINE;
    public SubState SubState { get; set; } = SubState.NO_ALARM;
    public bool PositionSensor { get; set; }
    public bool LightCurtain { get; set; }
    public DoorStatus DoorStatus { get; set; } = DoorStatus.CLOSED;
}
