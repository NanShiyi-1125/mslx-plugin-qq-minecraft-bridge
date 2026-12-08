using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using MSLX.Plugin.QqBridge.Models;
using MSLX.SDK.IServices;
using Newtonsoft.Json.Linq;

namespace MSLX.Plugin.QqBridge.Services;

/// <summary>
/// 群服互通核心：负责 OneBot 与鹊桥两端的连接、消息转发与会话命令执行
/// </summary>
public class BridgeService
{
    private static readonly Regex CqCodeRegex = new(@"\[CQ:[^\]]+\]", RegexOptions.Compiled);

    private readonly IServiceProvider _serviceProvider;
    private readonly BridgeConfigService _configService;
    private readonly ConcurrentDictionary<uint, QueQiaoClient> _servers = new();
    private readonly SemaphoreSlim _reloadLock = new(1, 1);
    private OneBotClient? _oneBot;
    private readonly ConcurrentDictionary<uint, CommandCapture> _captures = new();
    private static readonly Regex LogPrefixRegex = new(@"^\[\d{2}:\d{2}:\d{2}\] \[[^\]]+\]: ?", RegexOptions.Compiled);

    /// <summary>
    /// 命令执行的输出捕获
    /// </summary>
    private sealed class CommandCapture
    {
        public string GroupId { get; set; } = "";
        public bool Active { get; set; } = true;
        public List<string> Lines { get; } = new();

        public void Add(string line)
        {
            lock (Lines)
            {
                if (Lines.Count < 30) Lines.Add(line);
            }
        }

        public List<string> Snapshot()
        {
            lock (Lines)
            {
                return Lines.ToList();
            }
        }
    }

    public BridgeService(IServiceProvider serviceProvider, BridgeConfigService configService)
    {
        _serviceProvider = serviceProvider;
        _configService = configService;
    }

    private IInstanceConsoleService? ConsoleService => _serviceProvider.GetService<IInstanceConsoleService>();

    public async Task ReloadAsync()
    {
        await _reloadLock.WaitAsync();
        try
        {
            await StopInternalAsync();

            var oneBotConfig = _configService.GetOneBot();
            if (!string.IsNullOrWhiteSpace(oneBotConfig.Url))
            {
                _oneBot = new OneBotClient(oneBotConfig.Url, oneBotConfig.Token, HandleOneBotEventAsync);
                _oneBot.Start();
            }

            foreach (var instance in _configService.GetEnabledInstances())
            {
                if (string.IsNullOrWhiteSpace(instance.QueQiaoUrl)) continue;

                SDK.MSLX.Logger.Info(
                    $"[QqBridge] 实例 {instance.ServerId} 绑定群 {instance.GroupId}，在线查询关键词「{instance.ListCommandKeyword}」");

                var client = new QueQiaoClient(instance.ServerId, instance.QueQiaoUrl, instance.SelfName, HandleServerEventAsync);
                _servers[instance.ServerId] = client;
                client.Start();
            }

            SDK.MSLX.Logger.Info($"[QqBridge] 互通已启动：OneBot {( _oneBot != null ? "已配置" : "未配置" )}，服务端连接 {_servers.Count} 个");
        }
        finally
        {
            _reloadLock.Release();
        }
    }

    public async Task StopAsync()
    {
        await _reloadLock.WaitAsync();
        try
        {
            await StopInternalAsync();
        }
        finally
        {
            _reloadLock.Release();
        }
    }

    private async Task StopInternalAsync()
    {
        if (_oneBot != null)
        {
            await _oneBot.DisposeAsync();
            _oneBot = null;
        }

        foreach (var client in _servers.Values)
        {
            await client.DisposeAsync();
        }

        _servers.Clear();
    }

    public BridgeStatusDto GetStatus()
    {
        var oneBotConfig = _configService.GetOneBot();
        var status = new BridgeStatusDto
        {
            OneBotConnected = _oneBot?.Connected ?? false,
            OneBotUrl = oneBotConfig.Url
        };

        foreach (var (serverId, client) in _servers)
        {
            status.ServerConnected[serverId] = client.Connected;
        }

        return status;
    }

    /// <summary>
    /// 主动向绑定群发送一条文本（供后台测试使用）
    /// </summary>
    public async Task<bool> SendTestToGroupAsync(uint serverId, string text)
    {
        var config = _configService.GetInstanceConfig(serverId);
        if (_oneBot == null || !_oneBot.Connected || string.IsNullOrWhiteSpace(config.GroupId)) return false;

        await _oneBot.SendGroupMessageAsync(config.GroupId, text);
        return true;
    }

    #region OneBot -> Minecraft

    private async Task HandleOneBotEventAsync(JObject evt)
    {
        try
        {
            if ((string?)evt["post_type"] != "message") return;
            if ((string?)evt["message_type"] != "group") return;

            var groupId = evt["group_id"]?.ToString() ?? "";
            if (string.IsNullOrWhiteSpace(groupId)) return;

            var targets = _configService.GetEnabledInstances()
                .Where(x => string.Equals(x.GroupId, groupId, StringComparison.Ordinal))
                .ToList();

            if (targets.Count == 0) return;

            var userId = evt["user_id"]?.ToString() ?? "";
            // 群名片可能为空字符串，需要逐个回退，否则消息里会没有发送者
            var nickname = FirstNonEmpty(
                (string?)evt["sender"]?["card"],
                (string?)evt["sender"]?["nickname"],
                userId);
            var content = BuildReadableMessage(evt["message"], evt["raw_message"]?.ToString());

            if (string.IsNullOrWhiteSpace(content)) return;

            foreach (var config in targets)
            {
                await HandleGroupMessageAsync(config, userId, nickname, content);
            }
        }
        catch (Exception ex)
        {
            SDK.MSLX.Logger.Error($"[QqBridge] 处理 OneBot 事件异常：{ex.Message}");
        }
    }

    private async Task HandleGroupMessageAsync(BridgeInstanceConfig config, string userId, string nickname, string content)
    {
        // 群内所有人都可用的在线玩家查询
        if (!string.IsNullOrWhiteSpace(config.ListCommandKeyword) &&
            content.Trim().Equals(config.ListCommandKeyword.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            await ReplyAsync(config.GroupId, BuildOnlinePlayerList(config));
            return;
        }

        var prefix = config.CommandPrefix;
        if (!string.IsNullOrWhiteSpace(prefix) && content.StartsWith(prefix, StringComparison.Ordinal))
        {
            var command = content[prefix.Length..].Trim();
            if (string.IsNullOrWhiteSpace(command)) return;

            if (!config.AdminQq.Contains(userId))
            {
                await ReplyAsync(config.GroupId, $"你没有执行服务器命令的权限（QQ {userId}）");
                return;
            }

            if (!IsCommandAllowed(config, command))
            {
                await ReplyAsync(config.GroupId, $"该命令被服务器策略拒绝：{command}");
                return;
            }

            var console = ConsoleService;
            if (console == null)
            {
                await ReplyAsync(config.GroupId, "面板控制台服务不可用，命令未执行");
                return;
            }

            var capture = new CommandCapture { GroupId = config.GroupId };
            _captures[config.ServerId] = capture;

            var ok = console.SendCommand(config.ServerId, command);
            if (!ok)
            {
                _captures.TryRemove(config.ServerId, out _);
                await ReplyAsync(config.GroupId, $"命令发送失败：{command}");
                return;
            }

            // 收集控制台在接下来一小段时间内的输出，回传到群里
            await Task.Delay(1200);
            capture.Active = false;
            _captures.TryRemove(config.ServerId, out _);

            var output = capture.Snapshot();
            if (output.Count == 0)
            {
                await ReplyAsync(config.GroupId, $"已执行：{command}");
            }
            else
            {
                await ReplyAsync(config.GroupId, string.Join("\n", output));
            }
            return;
        }

        if (!config.SyncGroupChatToGame) return;
        if (!_servers.TryGetValue(config.ServerId, out var server) || !server.Connected) return;

        var text = Format(config.GroupToGameFormat, new Dictionary<string, string>
        {
            ["nick"] = nickname,
            ["qq"] = userId,
            ["message"] = content
        });

        await server.SendChatAsync(text);
    }

    private string BuildOnlinePlayerList(BridgeInstanceConfig config)
    {
        try
        {
            // 1.8.1 起 GetOnlinePlayers 位于 IInstanceLifecycleService
            var lifecycle = _serviceProvider.GetService<IInstanceLifecycleService>();
            if (lifecycle == null) return "面板实例服务不可用，无法读取在线列表";

            var players = lifecycle.GetOnlinePlayers(config.ServerId) ?? new List<string>();
            if (players.Count == 0)
            {
                return $"【{config.SelfName}】当前没有玩家在线";
            }

            var lines = players
                .Select((name, index) => $"{index + 1}. {name}")
                .ToList();

            return $"【{config.SelfName}】当前在线 {players.Count} 人\n" + string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"读取在线列表失败：{ex.Message}";
        }
    }

    private static string FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
        }

        return "";
    }

    private static bool IsCommandAllowed(BridgeInstanceConfig config, string command)
    {
        var head = command.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";

        if (config.CommandWhitelist.Count > 0 &&
            !config.CommandWhitelist.Any(x => MatchesPrefix(head, x)))
        {
            return false;
        }

        if (config.CommandBlacklist.Any(x => MatchesPrefix(head, x)))
        {
            return false;
        }

        return true;
    }

    private static bool MatchesPrefix(string command, string rule)
    {
        if (string.IsNullOrWhiteSpace(rule)) return false;
        var clean = rule.Trim().TrimStart('/');
        return command.Equals(clean, StringComparison.OrdinalIgnoreCase) ||
               command.StartsWith(clean + " ", StringComparison.OrdinalIgnoreCase);
    }

    private async Task ReplyAsync(string groupId, string text)
    {
        if (_oneBot == null || !_oneBot.Connected || string.IsNullOrWhiteSpace(groupId)) return;
        await _oneBot.SendGroupMessageAsync(groupId, text);
    }

    #endregion

    /// <summary>
    /// 接收面板转发来的服务端日志，用于捕获命令输出
    /// </summary>
    public void HandleServerLog(uint serverId, string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;
        if (!_captures.TryGetValue(serverId, out var capture) || !capture.Active) return;

        var text = LogPrefixRegex.Replace(line, "").Trim();
        if (string.IsNullOrWhiteSpace(text)) return;
        if (text.Contains("[QqBridge]", StringComparison.OrdinalIgnoreCase)) return;

        capture.Add(text);
    }

    #region Minecraft -> OneBot

    private async Task HandleServerEventAsync(uint serverId, JObject evt)
    {
        try
        {
            // 鹊桥的 API 调用响应，便于排查广播是否被拒绝
            if ((string?)evt["post_type"] == "response")
            {
                SDK.MSLX.Logger.Info(
                    $"[QqBridge] 实例 {serverId} 鹊桥响应：code={evt["code"]} status={evt["status"]} message={evt["message"]}");
                return;
            }
            var config = _configService.GetInstanceConfig(serverId);
            if (!config.Enabled || string.IsNullOrWhiteSpace(config.GroupId)) return;

            var postType = (string?)evt["post_type"];
            var subType = (string?)evt["sub_type"];
            var player = (string?)evt["player"]?["nickname"] ?? "";

            string? text = null;

            if (postType == "message" && subType == "player_chat")
            {
                if (!config.SyncGameChatToGroup) return;
                var content = evt["raw_message"]?.ToString() ?? ExtractMessageText(evt["message"]);
                if (string.IsNullOrWhiteSpace(content)) return;

                text = Format(config.GameToGroupFormat, new Dictionary<string, string>
                {
                    ["player"] = player,
                    ["message"] = content,
                    ["server"] = config.SelfName
                });
            }
            else if (postType == "notice")
            {
                text = subType switch
                {
                    "player_join" when config.SyncPlayerJoinQuit => $"[{config.SelfName}] {player} 加入了服务器",
                    "player_quit" when config.SyncPlayerJoinQuit => $"[{config.SelfName}] {player} 离开了服务器",
                    "player_death" when config.SyncPlayerDeath => $"[{config.SelfName}] {BuildDeathText(evt, player)}",
                    "player_achievement" when config.SyncPlayerAdvancement => $"[{config.SelfName}] {player} 达成了成就",
                    _ => null
                };
            }

            if (string.IsNullOrWhiteSpace(text)) return;
            await ReplyAsync(config.GroupId, text);
        }
        catch (Exception ex)
        {
            SDK.MSLX.Logger.Error($"[QqBridge] 处理实例 {serverId} 事件异常：{ex.Message}");
        }
    }

    private static string BuildDeathText(JObject evt, string player)
    {
        var death = evt["death"];
        var text = (string?)death?["text"];
        if (!string.IsNullOrWhiteSpace(text)) return text;

        var translate = (string?)death?["translate"];
        return string.IsNullOrWhiteSpace(translate) ? $"{player} 死亡了" : $"{player} 死亡了（{translate}）";
    }

    /// <summary>
    /// 把 OneBot 消息段转成可读文本：图片、表情等非文本段用占位符表示，避免整条消息被丢掉
    /// </summary>
    private static string BuildReadableMessage(JToken? message, string? rawMessage)
    {
        if (message is JArray segments && segments.Count > 0)
        {
            var builder = new System.Text.StringBuilder();

            foreach (var segment in segments)
            {
                var type = (string?)segment["type"] ?? "";
                var data = segment["data"] as JObject;

                switch (type)
                {
                    case "text":
                        builder.Append((string?)data?["text"] ?? "");
                        break;
                    case "face":
                    case "mface":
                    case "bface":
                    case "sface":
                        builder.Append("[表情]");
                        break;
                    case "image":
                        builder.Append("[图片]");
                        break;
                    case "record":
                        builder.Append("[语音]");
                        break;
                    case "video":
                        builder.Append("[视频]");
                        break;
                    case "file":
                        builder.Append("[文件]");
                        break;
                    case "forward":
                        builder.Append("[聊天记录]");
                        break;
                    case "json":
                    case "xml":
                        builder.Append("[卡片消息]");
                        break;
                    case "at":
                        builder.Append('@').Append((string?)data?["qq"] ?? "某人").Append(' ');
                        break;
                    case "reply":
                        break;
                }
            }

            var text = builder.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(text)) return text;
        }

        return CqCodeRegex.Replace(rawMessage ?? "", "").Trim();
    }

    private static string ExtractMessageText(JToken? message)
    {
        if (message is not JArray array) return "";

        var parts = new List<string>();
        foreach (var segment in array)
        {
            var type = (string?)segment["type"];
            if (type == "text")
            {
                parts.Add((string?)segment["data"]?["text"] ?? "");
            }
        }

        return string.Concat(parts);
    }

    private static string Format(string template, IDictionary<string, string> values)
    {
        var result = string.IsNullOrWhiteSpace(template) ? "{message}" : template;

        foreach (var (key, value) in values)
        {
            result = result.Replace("{" + key + "}", value);
        }

        return result;
    }

    #endregion
}
