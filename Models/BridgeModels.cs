namespace MSLX.Plugin.QqBridge.Models;

/// <summary>
/// OneBot v11 连接配置（全局）
/// </summary>
public class OneBotConfig
{
    /// <summary>OneBot WebSocket 正向地址，如 ws://127.0.0.1:3001</summary>
    public string Url { get; set; } = "ws://127.0.0.1:3001";

    /// <summary>Access Token，留空表示不鉴权</summary>
    public string Token { get; set; } = "";

    /// <summary>机器人 QQ 号，仅用于展示</summary>
    public string SelfId { get; set; } = "";
}

/// <summary>
/// 单个实例的群服互通配置
/// </summary>
public class BridgeInstanceConfig
{
    public uint ServerId { get; set; }

    /// <summary>是否启用该实例的互通</summary>
    public bool Enabled { get; set; }

    /// <summary>连接鹊桥时使用的服务端名（x-self-name）</summary>
    public string SelfName { get; set; } = "";

    /// <summary>鹊桥 WebSocket 地址</summary>
    public string QueQiaoUrl { get; set; } = "ws://127.0.0.1:8080";

    /// <summary>绑定的 QQ 群号</summary>
    public string GroupId { get; set; } = "";

    /// <summary>群内执行服务器命令的前缀</summary>
    public string CommandPrefix { get; set; } = "#";

    /// <summary>允许执行命令的 QQ 号</summary>
    public List<string> AdminQq { get; set; } = new();

    /// <summary>命令白名单前缀，留空表示不限制</summary>
    public List<string> CommandWhitelist { get; set; } = new();

    /// <summary>命令黑名单前缀，默认拦掉高危指令</summary>
    public List<string> CommandBlacklist { get; set; } = new()
    {
        "stop", "restart", "op", "deop", "ban", "pardon", "kick", "whitelist"
    };

    public bool SyncGameChatToGroup { get; set; } = true;
    public bool SyncGroupChatToGame { get; set; } = true;
    public bool SyncPlayerJoinQuit { get; set; } = true;
    public bool SyncPlayerDeath { get; set; } = true;
    public bool SyncPlayerAdvancement { get; set; } = false;

    /// <summary>游戏 → 群 的格式，占位符 {player} {message} {server}</summary>
    public string GameToGroupFormat { get; set; } = "[{server}] {player}: {message}";

    /// <summary>群 → 游戏 的格式，占位符 {nick} {qq} {message}</summary>
    public string GroupToGameFormat { get; set; } = "[QQ] {nick}: {message}";

    /// <summary>群内所有人都可使用的在线玩家查询关键词，留空则关闭</summary>
    public string ListCommandKeyword { get; set; } = "在线玩家";
}

/// <summary>
/// 配置保存 DTO
/// </summary>
public class BridgeInstanceConfigDto : BridgeInstanceConfig
{
}

/// <summary>
/// 连接状态
/// </summary>
public class BridgeStatusDto
{
    public bool OneBotConnected { get; set; }
    public string OneBotUrl { get; set; } = "";
    public Dictionary<uint, bool> ServerConnected { get; set; } = new();
}
