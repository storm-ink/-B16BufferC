using B16BufferC.Core.Models;

namespace B16BufferC.Plc;

/// <summary>检测到的字段变化</summary>
public sealed record FieldChange(
    string DeviceName, int UnitId, string FieldName, object? OldValue, object? NewValue
);

/// <summary>边缘检测器 — 对比两次 PLC 数据，检测字段跳变沿</summary>
public sealed class EdgeDetector
{
    private static readonly string[] MonitoredFields =
    {
        nameof(PlcUnitData.PositionSensor), nameof(PlcUnitData.CarrierPresent),
        nameof(PlcUnitData.CarrierId), nameof(PlcUnitData.CarrierState),
        nameof(PlcUnitData.AlarmCode), nameof(PlcUnitData.UnitAlarm),
        nameof(PlcUnitData.SCState), nameof(PlcUnitData.ControlState),
        nameof(PlcUnitData.UnitServiceStatus), nameof(PlcUnitData.SubState),
        nameof(PlcUnitData.BcrStatus), nameof(PlcUnitData.BcrReadResult),
        nameof(PlcUnitData.InstallInProgress), nameof(PlcUnitData.RemoveInProgress),
    };

    public List<FieldChange> DetectChanges(string deviceName, int unitId,
        PlcUnitData oldData, PlcUnitData newData)
    {
        var changes = new List<FieldChange>();
        foreach (var field in MonitoredFields)
        {
            var oldValue = GetFieldValue(oldData, field);
            var newValue = GetFieldValue(newData, field);
            if (!Equals(oldValue, newValue))
                changes.Add(new FieldChange(deviceName, unitId, field, oldValue, newValue));
        }
        return changes;
    }

    private static object? GetFieldValue(PlcUnitData data, string fieldName) => fieldName switch
    {
        nameof(PlcUnitData.PositionSensor) => data.PositionSensor,
        nameof(PlcUnitData.CarrierPresent) => data.CarrierPresent,
        nameof(PlcUnitData.CarrierId) => data.CarrierId,
        nameof(PlcUnitData.CarrierState) => data.CarrierState,
        nameof(PlcUnitData.AlarmCode) => data.AlarmCode,
        nameof(PlcUnitData.UnitAlarm) => data.UnitAlarm,
        nameof(PlcUnitData.SCState) => data.SCState,
        nameof(PlcUnitData.ControlState) => data.ControlState,
        nameof(PlcUnitData.UnitServiceStatus) => data.UnitServiceStatus,
        nameof(PlcUnitData.SubState) => data.SubState,
        nameof(PlcUnitData.BcrStatus) => data.BcrStatus,
        nameof(PlcUnitData.BcrReadResult) => data.BcrReadResult,
        nameof(PlcUnitData.InstallInProgress) => data.InstallInProgress,
        nameof(PlcUnitData.RemoveInProgress) => data.RemoveInProgress,
        _ => null
    };
}
