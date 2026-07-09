using B16BufferC.App.Data;
using B16BufferC.App.Hubs;
using B16BufferC.Core.Interfaces;
using B16BufferC.Plc;
using B16BufferC.Secs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace B16BufferC.App;

/// <summary>DI 容器配置</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddBufferC(this IServiceCollection services,
        IConfiguration configuration)
    {
        var connStr = configuration.GetConnectionString("Default")
                      ?? "Data Source=data/buffer-c.db";
        services.AddPooledDbContextFactory<AppDbContext>(opts =>
            opts.UseSqlite(connStr, sqliteOpts =>
                sqliteOpts.CommandTimeout(30)));

        services.AddSignalR();

        var plcConfigs = configuration.GetSection("PlcConnections")
            .Get<List<PlcConfiguration>>() ?? new();
        services.AddSingleton(plcConfigs);

        var secsConfig = configuration.GetSection("Secs").Get<SecsConfiguration>()
                         ?? new SecsConfiguration();
        services.AddSingleton(secsConfig);
        services.AddSingleton<SecsConnectionManager>();
        services.AddSingleton<IStateCache, InMemoryStateCache>();
        services.AddSingleton<IEventRouter, EventRouter>();
        services.AddSingleton<EdgeDetector>();
        services.AddSingleton<PlcCommandWriter>();
        services.AddHostedService<BufferCService>();

        return services;
    }
}
