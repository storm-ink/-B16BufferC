namespace B16BufferC.Core;

/// <summary>SC State (SVID 21)</summary>
public enum SCState
{
    INIT = 1,
    PAUSED = 2,
    AUTO = 3,
    PAUSING = 4
}

/// <summary>Control State (SVID 14)</summary>
public enum ControlState
{
    OFFLINE = 1,
    GOING_OFFLINE = 2,
    HOST_OFFLINE = 3,
    ONLINE_LOCAL = 4,
    ONLINE_REMOTE = 5
}

/// <summary>Carrier State</summary>
public enum CarrierState
{
    INSTALLED = 0,
    WAIT_IN = 1,
    WAIT_OUT = 2,
    TRANSFERRING = 3,
    STORED = 4,
    COMPLETED = 5,
    ALTERNATE = 6
}

/// <summary>Unit Service Status</summary>
public enum UnitServiceStatus
{
    OUT_OF_SERVICE = 0,
    IN_SERVICE = 1
}

/// <summary>Device Status</summary>
public enum DeviceStatus
{
    OFFLINE = 0,
    ONLINE = 1,
    FAULT = 2
}

/// <summary>Sub State (Alarm)</summary>
public enum SubState
{
    NO_ALARM = 0,
    ALARM = 1
}

/// <summary>BCR Status</summary>
public enum BcrStatus
{
    IDLE = 0,
    READING = 1,
    COMPLETED = 2,
    ERROR = 3
}

/// <summary>BCR Read Result</summary>
public enum BcrReadResult
{
    SUCCESS = 0,
    FAIL = 1,
    TIMEOUT = 2
}

/// <summary>Carrier ID Read Status</summary>
public enum CarrierIdReadStatus
{
    OK = 0,
    NG = 1,
    UNK = 2
}

/// <summary>Door Status</summary>
public enum DoorStatus
{
    OPEN = 0,
    CLOSED = 1
}

/// <summary>PLC Type</summary>
public enum PlcType
{
    Port8 = 8,
    Port16 = 16
}

/// <summary>CEID values</summary>
public static class CEID
{
    public const int ControlStateChange1 = 1;
    public const int ControlStateChange2 = 2;
    public const int ControlStateChange3 = 3;
    public const int AlarmCleared = 101;
    public const int AlarmSet = 102;
    public const int SCAutoCompleted = 103;
    public const int SCPauseCompleted = 105;
    public const int SCPauseInitiated = 107;
    public const int CarrierInstallCompleted = 201;
    public const int CarrierRemoveCompleted = 202;
    public const int CarrierInstalled = 203;
    public const int CarrierRemoved = 204;
    public const int UnitInService = 301;
    public const int UnitOutOfService = 302;
    public const int UnitAlarmCleared = 401;
    public const int UnitAlarmSet = 402;
    public const int CarrierIDRead = 501;
    public const int InventoryUpdateRequest = 502;
}

/// <summary>SVID values</summary>
public static class SVID
{
    public const int AlarmSet = 3;
    public const int ControlState = 14;
    public const int EnhancedCarriers = 15;
    public const int SCState = 21;
    public const int EnhancedUnits = 29;
}

/// <summary>RCMD values</summary>
public static class RCMD
{
    public const string PAUSE = "PAUSE";
    public const string RESUME = "RESUME";
    public const string CarrierDataInstall = "CarrierDataInstall";
    public const string CarrierDataRemove = "CarrierDataRemove";
    public const string InventoryDataSend = "InventoryDataSend";
}

/// <summary>HCACK values</summary>
public static class HCACK
{
    public const byte Completed = 0;
    public const byte CommandNotExist = 1;
    public const byte CannotExecuteNow = 2;
    public const byte InvalidParameter = 3;
    public const byte AcknowledgedWillReport = 4;
    public const byte RejectedAlreadyRequested = 5;
}
