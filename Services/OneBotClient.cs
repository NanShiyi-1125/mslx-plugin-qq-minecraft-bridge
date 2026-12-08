using System.Net.WebSockets;
using System.Text;
using Newtonsoft.Json.Linq;

namespace MSLX.Plugin.QqBridge.Services;

/// <summary>
/// 极简 OneBot v11 正向 WebSocket 客户端
/// 只实现群消息接收与群/私聊消息发送，够群服互通使用
/// </summary>
public sealed class OneBotClient : IAsyncDisposable
{
    private readonly string _url;
    private readonly string _token;
    private readonly Func<JObject, Task> _onEvent;
    private readonly CancellationTokenSource _cts = new();
    private ClientWebSocket? _socket;
    private Task? _loop;
    private int _echo;

    public bool Connected => _socket?.State == WebSocketState.Open;
    public string Url => _url;

    public OneBotClient(string url, string token, Func<JObject, Task> onEvent)
    {
        _url = url;
        _token = token;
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
                if (!string.IsNullOrWhiteSpace(_token))
                {
                    socket.Options.SetRequestHeader("Authorization", $"Bearer {_token}");
                }

                await socket.ConnectAsync(new Uri(_url), ct);
                _socket = socket;
                SDK.MSLX.Logger.Info($"[QqBridge] 已连接 OneBot：{_url}");

                await ReceiveLoopAsync(socket, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                SDK.MSLX.Logger.Warn($"[QqBridge] OneBot 连接异常：{ex.Message}");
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

    private async Task ReceiveLoopAsync(ClientWebSocket socket, CancellationToken ct)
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
                await _onEvent(json);
            }
            catch (Exception ex)
            {
                SDK.MSLX.Logger.Warn($"[QqBridge] 解析 OneBot 事件失败：{ex.Message}");
            }
        }
    }

    public Task SendGroupMessageAsync(string groupId, string text)
    {
        // group_id 用字符串传入会被部分实现拒绝，这里尽量转成数字
        object groupValue = long.TryParse(groupId, out var gid) ? gid : groupId;
        return SendActionAsync("send_group_msg", new JObject
        {
            ["group_id"] = JToken.FromObject(groupValue),
            ["message"] = text
        });
    }

    public Task SendPrivateMessageAsync(string userId, string text)
    {
        object userValue = long.TryParse(userId, out var uid) ? uid : userId;
        return SendActionAsync("send_private_msg", new JObject
        {
            ["user_id"] = JToken.FromObject(userValue),
            ["message"] = text
        });
    }

    private async Task SendActionAsync(string action, JObject parameters)
    {
        var socket = _socket;
        if (socket == null || socket.State != WebSocketState.Open)
        {
            SDK.MSLX.Logger.Warn($"[QqBridge] OneBot 未连接，丢弃 {action}");
            return;
        }

        var payload = new JObject
        {
            ["action"] = action,
            ["params"] = parameters,
            ["echo"] = Interlocked.Increment(ref _echo).ToString()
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
