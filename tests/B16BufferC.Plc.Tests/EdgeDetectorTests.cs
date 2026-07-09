using B16BufferC.Core.Models;
using B16BufferC.Plc;
using Xunit;

namespace B16BufferC.Plc.Tests;

public class EdgeDetectorTests
{
    [Fact]
    public void DetectChanges_PositionSensorRisingEdge_FindsChange()
    {
        var detector = new EdgeDetector();
        var old = DefaultData();
        var @new = DefaultData() with { PositionSensor = true };
        var changes = detector.DetectChanges("b1", 1, old, @new);
        Assert.Contains(changes, c => c.FieldName == nameof(PlcUnitData.PositionSensor)
            && c.OldValue is false && c.NewValue is true);
    }

    [Fact]
    public void DetectChanges_SameValues_ReturnsEmpty()
    {
        var detector = new EdgeDetector();
        var data = DefaultData();
        Assert.Empty(detector.DetectChanges("b1", 1, data, data));
    }

    [Fact]
    public void DetectChanges_AlarmCodeChanged_DetectsAlarm()
    {
        var detector = new EdgeDetector();
        var old = DefaultData();
        var @new = DefaultData() with { AlarmCode = 1015 };
        var changes = detector.DetectChanges("b1", 1, old, @new);
        Assert.Contains(changes, c => c.FieldName == nameof(PlcUnitData.AlarmCode));
    }

    private static PlcUnitData DefaultData() => new()
    {
        DeviceName = "buffer01", UnitId = 1, PortExists = true,
        DeviceStatus = "ONLINE", UnitServiceStatus = "IN_SERVICE",
        ControlState = 5, SCState = 3, SubState = "NO_ALARM",
        CarrierPresent = false, CarrierId = "", CarrierIdReadStatus = 0,
        CarrierState = "INSTALLED", CarrierLocation = "",
        InstallInProgress = false, RemoveInProgress = false,
        PositionSensor = false, LightCurtain = false, DoorStatus = "CLOSED",
        BcrStatus = "IDLE", BcrReadResult = "", BarcodeData = "",
        BcrErrorCode = 0, AlarmCode = 0, AlarmText = "", UnitAlarm = false
    };
}
