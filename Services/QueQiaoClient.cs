using System.Net.WebSockets;
using System.Text;
using Newtonsoft.Json.Linq;

namespace MSLX.Plugin.QqBridge.Services;

/// <summary>
/// 单个实例的鹊桥（QueQiao）WebSocket 连接
/// 服务端安装鹊桥 mod/plugin 后开启 WS，本插件作为客户端连接，
/// 通过 x-self-name 头声明服务端名，收发聊天与事件
/// </summary>
public sealed class QueQiaoClient : IAsyncDisposable
{
    private readonly uint _serverId;
    private readonly string _url;
    private readonly string _selfName;
    private readonly Func<uint, JObject, Task> _onEvent;
    private readonly CancellationTokenSource _cts = new();
    private ClientWebSocket? _socket;
    private Task? _loop;

    public bool Connected => _socket?.State == WebSocketState.Open;
    public uint ServerId => _serverId;

    public QueQiaoClient(uint serverId, string url, string selfName, Func<uint, JObject, Task> onEvent)
    {
        _serverId = serverId;
        _url = url;
        _selfName = selfName;
        _onEvent = onEvent;
    }

    public void Start()
    {
        if (_loop != null) return;
        _loop = Task.Run(() => RunAsync(_cts.Token));
    }

    private async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var socket = new ClientWebSocket();
                socket.Options.SetRequestHeader("x-self-name", Uri.EscapeDataString(_selfName));

                await socket.ConnectAsync(new Uri(_url), ct);
                _socket = socket;
                SDK.MSLX.Logger.Info($"[QqBridge] 实例 {_serverId} 已连接鹊桥：{_url}（{_selfName}）");

                await ReceiveLoopAsync(socket, _serverId, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                SDK.MSLX.Logger.Warn($"[QqBridge] 实例 {_serverId} 鹊桥连接异常：{ex.Message}");
            }
            finally
            {
                _socket = null;
            }

            if (ct.IsCancellationRequested) break;

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task ReceiveLoopAsync(ClientWebSocket socket, uint serverId, CancellationToken ct)
    {
        var buffer = new byte[8192];
        var builder = new StringBuilder();

        while (socket.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            builder.Clear();
            WebSocketReceiveResult result;

            do
            {
                result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "", ct);
                    return;
                }

                builder.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
            }
            while (!result.EndOfMessage);

            var text = builder.ToString();
            if (string.IsNullOrWhiteSpace(text)) continue;

            try
            {
                var json = JObject.Parse(text);
                await _onEvent(serverId, json);
            }
            catch (Exception ex)
            {
                SDK.MSLX.Logger.Warn($"[QqBridge] 解析实例 {serverId} 鹊桥事件失败：{ex.Message}");
            }
        }
    }

    /// <summary>
    /// 向服务端发送一条聊天消息（由服务端按服务端名广播）
    /// </summary>
    public async Task SendChatAsync(string text)
    {
        var socket = _socket;
        if (socket == null || socket.State != WebSocketState.Open) return;

        // 鹊桥协议：{"api": "...", "data": {...}, "echo": "..."}
        var payload = new JObject
        {
            ["api"] = "send_msg",
            ["data"] = new JObject
            {
                ["message"] = new JArray
                {
                    new JObject
                    {
                        ["type"] = "text",
                        ["data"] = new JObject { ["text"] = text }
                    }
                }
            },
            ["echo"] = Guid.NewGuid().ToString("N")
        };

        var bytes = Encoding.UTF8.GetBytes(payload.ToString(Newtonsoft.Json.Formatting.None));
        await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();

        try
        {
            if (_socket is { State: WebSocketState.Open })
            {
                await _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "shutdown", CancellationToken.None);
            }
        }
        catch
        {
            // ignore
        }

        _socket?.Dispose();
        _cts.Dispose();
    }
}
