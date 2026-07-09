namespace B16BufferC.Core.Interfaces;

/// <summary>PLC 连接抽象 — 管理单路 Modbus TCP 连接</summary>
public interface IPlcConnection : IAsyncDisposable
{
    string DeviceName { get; }
    string IpAddress { get; }
    int Port { get; }
    bool IsConnected { get; }

    Task ConnectAsync(CancellationToken ct = default);
    Task DisconnectAsync();
    event Func<string, Task>? OnDataReceived;
    event Func<bool, Task>? OnConnectionChanged;
    Task WriteAsync(int unitId, string command, object? value = null, CancellationToken ct = default);
}
