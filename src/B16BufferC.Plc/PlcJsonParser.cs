using B16BufferC.Core;
using B16BufferC.Core.Models;

namespace B16BufferC.Plc;

/// <summary>PLC JSON 解析器 — 解析 16 条 25 字段固定格式 JSON</summary>
public static class PlcJsonParser
{
    /// <summary>解析并校验 PLC JSON 数据，根据 PLC 类型强制设置 port_exists</summary>
    public static List<PlcUnitData> ParseAndValidate(string json, PlcType plcType)
    {
        var data = PlcUnitData.Parse(json);
        if (data.Count == 0)
            throw new FormatException("PLC JSON 解析结果为空");

        int maxValidPorts = (int)plcType;
        for (int i = 0; i < data.Count; i++)
        {
            if (i >= maxValidPorts)
                data[i] = data[i] with { PortExists = false };
        }

        foreach (var entry in data)
        {
            if (!entry.IsValid)
                throw new FormatException($"Unit {entry.UnitId}: 数据不合法");
        }

        return data;
    }
}
