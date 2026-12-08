using Newtonsoft.Json.Linq;

namespace MSLX.Plugin.QqBridge.Models;

/// <summary>
/// 从鹊桥事件中提取出来的一条服务端消息
/// </summary>
public class ServerChatMessage
{
    public uint ServerId { get; set; }
    public string ServerName { get; set; } = "";
    public string PlayerName { get; set; } = "";
    public string Content { get; set; } = "";
    public string Kind { get; set; } = "chat";
}

/// <summary>
/// 从 OneBot 事件中提取出来的一条群消息
/// </summary>
public class GroupChatMessage
{
    public string GroupId { get; set; } = "";
    public string UserId { get; set; } = "";
    public string Nickname { get; set; } = "";
    public string Content { get; set; } = "";
    public JObject Raw { get; set; } = new();
}
