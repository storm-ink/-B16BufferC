using B16BufferC.Core.Interfaces;
using B16BufferC.Plc;
using B16BufferC.Secs;
using Microsoft.Extensions.Hosting;

namespace B16BufferC.App;

/// <summary>Buffer C 主服务 — 编排 SECS + PLC + 事件路由</summary>
public sealed class BufferCService : IHostedService
{
    private readonly SecsConnectionManager _secs;
    private readonly List<PlcConfiguration> _plcConfigs;
    private readonly IEventRouter _eventRouter;
    private readonly ILogger<BufferCService> _logger;

    public BufferCService(SecsConnectionManager secs, List<PlcConfiguration> plcConfigs,
        IEventRouter eventRouter, ILogger<BufferCService> logger)
    {
        _secs = secs; _plcConfigs = plcConfigs;
        _eventRouter = eventRouter; _logger = logger;
    }

    public async Task StartAsync(CancellationToken ct)
    {
        _logger.LogInformation("Buffer C 启动中... PLC 数量: {Count}", _plcConfigs.Count);
        await _secs.StartAsync(ct);
        _logger.LogInformation("Buffer C 启动完成");
    }

    public async Task StopAsync(CancellationToken ct)
    {
        _logger.LogInformation("Buffer C 停止中...");
        await _secs.DisposeAsync();
        _logger.LogInformation("Buffer C 已停止");
    }
}
