using B16BufferC.Core.Models;

namespace B16BufferC.Core.Interfaces;

/// <summary>PLC 状态缓存 — 存储最近 PLC 数据，供 S1F3 查询和边缘检测</summary>
public interface IStateCache
{
    void Update(string deviceName, int unitId, PlcUnitData data);
    PlcUnitData? Get(string deviceName, int unitId);
    object? GetFieldValue(string deviceName, int unitId, string fieldName);
    IEnumerable<PlcUnitData> GetAll();
    IEnumerable<UnitInfo> GetAllUnits();
    IEnumerable<CarrierInfo> GetAllCarriers();
    IEnumerable<AlarmInfo> GetActiveAlarms();
}
