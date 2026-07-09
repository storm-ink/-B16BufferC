namespace B16BufferC.Secs;

/// <summary>SECS-II/HSMS 连接配置</summary>
public sealed class SecsConfiguration
{
    public int DeviceId { get; set; } = 0;
    public bool IsActive { get; set; } = false;
    public int Port { get; set; } = 5000;
}
