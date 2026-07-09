using System.Net.Sockets;
using B16BufferC.Core.Interfaces;

namespace B16BufferC.Plc;

/// <summary>PLC Modbus TCP 连接管理器 — 管理单路连接的生命周期</summary>
public sealed class PlcConnectionManager : IPlcConnection
{
    private readonly PlcConfiguration _config;
    private TcpClient? _client;
    private NetworkStream? _stream;
    private CancellationTokenSource? _cts;
    private int _reconnectAttempts;

    public string DeviceName => _config.Name;
    public string IpAddress => _config.Ip;
    public int Port => _config.Port;
    public bool IsConnected => _client?.Connected ?? false;

    public event Func<string, Task>? OnDataReceived;
    public event Func<bool, Task>? OnConnectionChanged;

    public PlcConnectionManager(PlcConfiguration config) => _config = config;

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        while (!_cts.Token.IsCancellationRequested)
        {
            try
            {
                _client = new TcpClient { NoDelay = true };
                await _client.ConnectAsync(_config.Ip, _config.Port, _cts.Token);
                _stream = _client.GetStream();
                if (OnConnectionChanged != null) await OnConnectionChanged.Invoke(true);
                _reconnectAttempts = 0;
                return;
            }
            catch (Exception) when (!_cts.Token.IsCancellationRequested)
            {
                _reconnectAttempts++;
                int delay = Math.Min(1000 * (int)Math.Pow(2, _reconnectAttempts - 1), 30000);
                await Task.Delay(delay, _cts.Token);
            }
        }
    }

    public async Task DisconnectAsync()
    {
        _cts?.Cancel();
        _stream?.Dispose();
        _client?.Dispose();
        if (OnConnectionChanged != null) await OnConnectionChanged.Invoke(false);
    }

    public async Task WriteAsync(int unitId, string command, object? value = null,
        CancellationToken ct = default)
    {
        if (_stream == null || !IsConnected)
            throw new InvalidOperationException($"PLC {DeviceName} 未连接");
        await Task.CompletedTask; // Modbus write via NModbusAsync
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync();
        _cts?.Dispose();
        GC.SuppressFinalize(this);
    }
}
