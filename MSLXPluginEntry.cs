using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.DependencyInjection;
using MSLX.Plugin.QqBridge.Services;
using MSLX.SDK;
using MSLX.SDK.Events;
using MSLX.SDK.Interfaces;
using MSLX.SDK.Models.Plugins;

[assembly: ApplicationPart("MSLX.Plugin.QqBridge")]

namespace MSLX.Plugin.QqBridge;

public class MSLXPluginEntry : IPlugin
{
    public static MSLXPluginEntry Instance { get; private set; } = null!;

    public string Id => "mslx-plugin-qq-minecraft-bridge";
    public string Name => "QQ 群服互通";
    public string Description => "通过 OneBot 与鹊桥（QueQiao）协议连接 QQ 群与 Minecraft 服务端：双向消息同步，群内可按权限执行服务器命令";
    public string Version => "0.3.3";
    public string Icon => "icon.png";
    public bool HasPublicPages => false;
    public string MinSDKVersion => "1.8.1";
    public string Developer => "NanShiyi";
    public string AuthorUrl => "https://github.com/NanShiyi-1125";
    public string PluginUrl => "https://github.com/NanShiyi-1125";
    public PluginMultiNodeSupport SupportsMultiNode => PluginMultiNodeSupport.Supported;

    public IServiceProvider ServiceProvider { get; private set; } = null!;

    public void OnRegisterServices(IServiceCollection services)
    {
        services.AddSingleton(BridgeConfigService.Instance);
        services.AddSingleton<BridgeService>();
    }

    public void OnPluginInitialize(IServiceProvider serviceProvider)
    {
        Instance = this;
        ServiceProvider = serviceProvider;

        var dataDir = this.Config().GetDataPath();
        if (!Directory.Exists(dataDir))
        {
            Directory.CreateDirectory(dataDir);
        }
    }

    public void OnLoad()
    {
        SDK.MSLX.Logger.Info("[QqBridge] QQ 群服互通插件已加载");

        SDK.MSLX.Events.OnServerLogReceived += HandleServerLogReceived;

        Task.Run(async () =>
        {
            try
            {
                var bridge = ServiceProvider.GetService<BridgeService>();
                if (bridge != null)
                {
                    await bridge.ReloadAsync();
                }
            }
            catch (Exception ex)
            {
                SDK.MSLX.Logger.Error($"[QqBridge] 启动互通失败：{ex.Message}");
            }
        });
    }

    public void OnUnload()
    {
        SDK.MSLX.Events.OnServerLogReceived -= HandleServerLogReceived;
        try
        {
            ServiceProvider.GetService<BridgeService>()?.StopAsync().GetAwaiter().GetResult();
        }
        catch
        {
            // ignore
        }

        SDK.MSLX.Logger.Info("[QqBridge] QQ 群服互通插件已卸载");
    }

    private void HandleServerLogReceived(object? sender, ServerLogEventArgs e)
    {
        try
        {
            ServiceProvider.GetService<BridgeService>()?.HandleServerLog(e.InstanceId, e.LogLine);
        }
        catch (Exception ex)
        {
            SDK.MSLX.Logger.Warn($"[QqBridge] 处理实例 {e.InstanceId} 日志失败：{ex.Message}");
        }
    }

    public void OnRegisterEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}
