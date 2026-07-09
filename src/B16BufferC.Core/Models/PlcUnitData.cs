using System.Text.Json;
using System.Text.Json.Serialization;

namespace B16BufferC.Core.Models;

/// <summary>PLC 上报的单个 Unit JSON 数据 (25 字段固定结构)</summary>
public record PlcUnitData
{
    // --- 基础标识 (1-3) ---
    [JsonPropertyName("devicename")]
    public string DeviceName { get; init; } = string.Empty;
    public int UnitId { get; init; }
    public bool PortExists { get; init; }

    // --- 设备主状态 (4-8) ---
    public string DeviceStatus { get; init; } = string.Empty;
    public string UnitServiceStatus { get; init; } = string.Empty;
    public int ControlState { get; init; }
    public int SCState { get; init; }
    public string SubState { get; init; } = string.Empty;

    // --- Carrier 数据 (9-15) ---
    public bool CarrierPresent { get; init; }
    public string CarrierId { get; init; } = string.Empty;
    public int CarrierIdReadStatus { get; init; }
    public string CarrierState { get; init; } = string.Empty;
    public string CarrierLocation { get; init; } = string.Empty;
    public bool InstallInProgress { get; init; }
    public bool RemoveInProgress { get; init; }

    // --- 传感器信号 (16-18) ---
    public bool PositionSensor { get; init; }
    public bool LightCurtain { get; init; }
    public string DoorStatus { get; init; } = string.Empty;

    // --- BCR 数据 (19-22) ---
    public string BcrStatus { get; init; } = string.Empty;
    public string BcrReadResult { get; init; } = string.Empty;
    public string BarcodeData { get; init; } = string.Empty;
    public int BcrErrorCode { get; init; }

    // --- 告警数据 (23-25) ---
    public int AlarmCode { get; init; }
    public string AlarmText { get; init; } = string.Empty;
    public bool UnitAlarm { get; init; }

    /// <summary>所有字段非空且类型正确</summary>
    public bool IsValid =>
        !string.IsNullOrEmpty(DeviceName) &&
        UnitId >= 1 && UnitId <= 16 &&
        !string.IsNullOrEmpty(DeviceStatus) &&
        !string.IsNullOrEmpty(UnitServiceStatus) &&
        ControlState >= 1 && ControlState <= 5;

    /// <summary>从 PLC JSON 数组解析</summary>
    public static List<PlcUnitData> Parse(string json)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        };
        return JsonSerializer.Deserialize<List<PlcUnitData>>(json, options) ?? new List<PlcUnitData>();
    }
}
