using B16BufferC.Core;

namespace B16BufferC.Secs;

/// <summary>领域事件 → SECS-II CEID 映射</summary>
public static class SecsEventBuilder
{
    public static int? GetCEIDFromFieldChange(string fieldName, object? oldValue, object? newValue)
    {
        return fieldName switch
        {
            "PositionSensor" when oldValue is false && newValue is true => CEID.CarrierInstalled,
            "PositionSensor" when oldValue is true && newValue is false => CEID.CarrierRemoved,
            "AlarmCode" when oldValue is 0 && newValue is int n && n > 0 => CEID.AlarmSet,
            "AlarmCode" when oldValue is int n && n > 0 && newValue is 0 => CEID.AlarmCleared,
            "UnitAlarm" when oldValue is false && newValue is true => CEID.UnitAlarmSet,
            "UnitAlarm" when oldValue is true && newValue is false => CEID.UnitAlarmCleared,
            "SCState" when newValue is int to && oldValue is int from =>
                GetSCStateCEID(from, to),
            "UnitServiceStatus" when Equals(newValue, "IN_SERVICE") => CEID.UnitInService,
            "UnitServiceStatus" when Equals(newValue, "OUT_OF_SERVICE") => CEID.UnitOutOfService,
            "BcrReadResult" when Equals(newValue, "FAIL") => CEID.CarrierIDRead,
            "BcrReadResult" when Equals(newValue, "ERROR") => CEID.CarrierIDRead,
            "InstallInProgress" when oldValue is true && newValue is false => CEID.CarrierInstallCompleted,
            "RemoveInProgress" when oldValue is true && newValue is false => CEID.CarrierRemoveCompleted,
            _ => null
        };
    }

    private static int? GetSCStateCEID(int from, int to) => (from, to) switch
    {
        (2, 3) => CEID.SCAutoCompleted,
        (3, 2) => CEID.SCPauseCompleted,
        (3, 4) => CEID.SCPauseInitiated,
        _ => null
    };
}
