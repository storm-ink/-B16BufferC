namespace B16BufferC.App;

/// <summary>
/// SECS-II HSMS Equipment 连接管理器 (Secs4Net 封装)。
/// 完整实现参见 docs/plans/ 中的 Phase 4 Task 11-12。
/// </summary>
public sealed class SecsConnectionManager : IAsyncDisposable
{
    private readonly Secs.SecsConfiguration _config;
    public bool IsConnected { get; private set; }

    public SecsConnectionManager(Secs.SecsConfiguration config) => _config = config;

    public async Task StartAsync(CancellationToken ct = default)
    {
        // TODO: Initialize Secs4Net HSMS Equipment on _config.Port
        // _secsGem = new SecsGem(new SecsGemOptions { DeviceId = _config.DeviceId, ... });
        // await _secsGem.StartAsync(ct);
        IsConnected = true;
        await Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        IsConnected = false;
        await Task.CompletedTask;
    }
}
