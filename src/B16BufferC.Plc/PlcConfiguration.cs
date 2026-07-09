using B16BufferC.Core;

namespace B16BufferC.Plc;

/// <summary>PLC 连接配置</summary>
public sealed class PlcConfiguration
{
    public string Name { get; set; } = string.Empty;
    public string Ip { get; set; } = string.Empty;
    public int Port { get; set; } = 502;
    public PlcType Type { get; set; } = PlcType.Port8;
    public int MaxPortCount => (int)Type;
}
