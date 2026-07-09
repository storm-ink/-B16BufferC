using System.Collections.Concurrent;
using B16BufferC.Core.Interfaces;
using B16BufferC.Core.Models;

namespace B16BufferC.App;

/// <summary>内存状态缓存 — 存储最新 PLC 数据供 S1F3 查询和边缘检测</summary>
public sealed class InMemoryStateCache : IStateCache
{
    private readonly ConcurrentDictionary<string, PlcUnitData> _cache = new();
    private readonly ConcurrentDictionary<string, object?> _fieldCache = new();

    public void Update(string deviceName, int unitId, PlcUnitData data)
    {
        var key = $"{deviceName}_{unitId}";
        _cache[key] = data;
        foreach (var prop in typeof(PlcUnitData).GetProperties())
            _fieldCache[$"{key}_{prop.Name}"] = prop.GetValue(data);
    }

    public PlcUnitData? Get(string deviceName, int unitId)
    {
        _cache.TryGetValue($"{deviceName}_{unitId}", out var data);
        return data;
    }

    public object? GetFieldValue(string deviceName, int unitId, string fieldName)
    {
        _fieldCache.TryGetValue($"{deviceName}_{unitId}_{fieldName}", out var val);
        return val;
    }

    public IEnumerable<PlcUnitData> GetAll() => _cache.Values;
    public IEnumerable<UnitInfo> GetAllUnits() => Array.Empty<UnitInfo>();
    public IEnumerable<CarrierInfo> GetAllCarriers() => Array.Empty<CarrierInfo>();
    public IEnumerable<AlarmInfo> GetActiveAlarms() => Array.Empty<AlarmInfo>();
}
