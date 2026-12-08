using System.Text.Encodings.Web;
using System.Text.Json;
using MSLX.Plugin.QqBridge.Models;
using Newtonsoft.Json.Linq;

namespace MSLX.Plugin.QqBridge.Services;

/// <summary>
/// 群服互通配置持久化
/// </summary>
public class BridgeConfigService
{
    private static BridgeConfigService? _instance;
    public static BridgeConfigService Instance => _instance ??= new BridgeConfigService();

    private readonly object _lock = new();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static MSLX.SDK.Interfaces.IPluginConfigBridge GetBridge()
    {
        return SDK.MSLX.Config.GetPluginConfig("mslx-plugin-qq-minecraft-bridge");
    }

    private JObject GetRoot()
    {
        try
        {
            return GetBridge()?.ReadConfig() ?? new JObject();
        }
        catch
        {
            return new JObject();
        }
    }

    private void SaveRoot(JObject root)
    {
        GetBridge()?.WriteConfig(root);
    }

    public OneBotConfig GetOneBot()
    {
        lock (_lock)
        {
            try
            {
                var root = GetRoot();
                if (root.TryGetValue("OneBot", StringComparison.OrdinalIgnoreCase, out var token) && token is JObject obj)
                {
                    return obj.ToObject<OneBotConfig>() ?? new OneBotConfig();
                }
            }
            catch (Exception ex)
            {
                SDK.MSLX.Logger.Error($"[QqBridge] 读取 OneBot 配置失败: {ex.Message}");
            }

            return new OneBotConfig();
        }
    }

    public void SaveOneBot(OneBotConfig config)
    {
        lock (_lock)
        {
            var root = GetRoot();
            var current = GetOneBot();

            current.Url = (config.Url ?? "").Trim();
            current.Token = config.Token ?? "";
            current.SelfId = (config.SelfId ?? "").Trim();

            root["OneBot"] = JObject.FromObject(current);
            SaveRoot(root);
        }
    }

    private JObject GetInstancesContainer(JObject root)
    {
        if (root.TryGetValue("Instances", StringComparison.OrdinalIgnoreCase, out var token) && token is JObject container)
        {
            return container;
        }

        var created = new JObject();
        root["Instances"] = created;
        return created;
    }

    public BridgeInstanceConfig GetInstanceConfig(uint serverId)
    {
        lock (_lock)
        {
            var server = SDK.MSLX.Config.Servers.GetServer(serverId);
            var defaultSelfName = server?.Name ?? $"server-{serverId}";

            try
            {
                var container = GetInstancesContainer(GetRoot());
                if (container.TryGetValue(serverId.ToString(), out var item) && item is JObject obj)
                {
                    var config = obj.ToObject<BridgeInstanceConfig>() ?? new BridgeInstanceConfig();
                    config.ServerId = serverId;
                    if (string.IsNullOrWhiteSpace(config.SelfName)) config.SelfName = defaultSelfName;
                    if (string.IsNullOrWhiteSpace(config.QueQiaoUrl)) config.QueQiaoUrl = "ws://127.0.0.1:8080";
                    if (string.IsNullOrWhiteSpace(config.CommandPrefix)) config.CommandPrefix = "#";
                    return config;
                }
            }
            catch (Exception ex)
            {
                SDK.MSLX.Logger.Error($"[QqBridge] 读取实例 {serverId} 配置失败: {ex.Message}");
            }

            return new BridgeInstanceConfig
            {
                ServerId = serverId,
                SelfName = defaultSelfName
            };
        }
    }

    public void SaveInstanceConfig(uint serverId, BridgeInstanceConfigDto dto)
    {
        lock (_lock)
        {
            var config = GetInstanceConfig(serverId);

            config.Enabled = dto.Enabled;
            config.SelfName = string.IsNullOrWhiteSpace(dto.SelfName) ? config.SelfName : dto.SelfName.Trim();
            config.QueQiaoUrl = string.IsNullOrWhiteSpace(dto.QueQiaoUrl) ? "ws://127.0.0.1:8080" : dto.QueQiaoUrl.Trim();
            config.GroupId = (dto.GroupId ?? "").Trim();
            config.CommandPrefix = string.IsNullOrWhiteSpace(dto.CommandPrefix) ? "#" : dto.CommandPrefix.Trim();
            config.AdminQq = CleanList(dto.AdminQq);
            config.CommandWhitelist = CleanList(dto.CommandWhitelist);
            config.CommandBlacklist = CleanList(dto.CommandBlacklist);
            config.SyncGameChatToGroup = dto.SyncGameChatToGroup;
            config.SyncGroupChatToGame = dto.SyncGroupChatToGame;
            config.SyncPlayerJoinQuit = dto.SyncPlayerJoinQuit;
            config.SyncPlayerDeath = dto.SyncPlayerDeath;
            config.SyncPlayerAdvancement = dto.SyncPlayerAdvancement;
            config.GameToGroupFormat = string.IsNullOrWhiteSpace(dto.GameToGroupFormat) ? "[{server}] {player}: {message}" : dto.GameToGroupFormat;
            config.GroupToGameFormat = string.IsNullOrWhiteSpace(dto.GroupToGameFormat) ? "[QQ] {nick}: {message}" : dto.GroupToGameFormat;
            // 旧前端不会携带该字段，此时保留原值而不是清空
            if (dto.ListCommandKeyword != null)
            {
                config.ListCommandKeyword = dto.ListCommandKeyword.Trim();
            }

            var root = GetRoot();
            var container = GetInstancesContainer(root);
            container[serverId.ToString()] = JObject.FromObject(config);
            SaveRoot(root);
        }
    }

    public List<BridgeInstanceConfig> GetEnabledInstances()
    {
        lock (_lock)
        {
            var result = new List<BridgeInstanceConfig>();
            try
            {
                var container = GetInstancesContainer(GetRoot());
                foreach (var prop in container.Properties())
                {
                    if (!uint.TryParse(prop.Name, out var serverId)) continue;
                    var config = GetInstanceConfig(serverId);
                    if (config.Enabled) result.Add(config);
                }
            }
            catch (Exception ex)
            {
                SDK.MSLX.Logger.Error($"[QqBridge] 读取启用实例失败: {ex.Message}");
            }

            return result;
        }
    }

    private static List<string> CleanList(IEnumerable<string>? source)
    {
        if (source == null) return new List<string>();

        return source
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
