# MSLX QQ 群服互通插件

通过 OneBot v11 与鹊桥（QueQiao）协议把 QQ 群和 Minecraft 服务端连起来：游戏内聊天同步到群，群消息同步进服，群管理员还能直接执行服务器命令。

- **插件 ID**：`mslx-plugin-qq-minecraft-bridge`
- **程序集**：`MSLX.Plugin.QqBridge`
- **最低 SDK**：1.7.6
- **目标框架**：.NET 10

## 前置条件

1. 服务端安装 **鹊桥（QueQiao）** mod 或插件（Fabric / Forge / NeoForge / Spigot / Paper / Velocity），并开启 WebSocket（默认 `ws://127.0.0.1:8080`）。
2. 有一个支持 **OneBot v11 正向 WebSocket** 的机器人端，例如 NapCat、Lagrange.OneBot、LLOneBot，默认地址常见为 `ws://127.0.0.1:3001`。

## 功能

- **双向消息同步**：游戏聊天 → 群、群消息 → 游戏，格式可自定义。
- **事件播报**：玩家进出、死亡、成就（可分别开关）。
- **群内执行命令**：以命令前缀开头的消息会下发给服务端控制台，仅管理员 QQ 可用，支持黑白名单前缀。
- **多实例**：每个实例绑定一个群、一个鹊桥地址，互不影响。
- **状态与测试**：面板显示 OneBot 与鹊桥连接状态，可一键发测试消息。
- **配置热重载**：保存后自动重连，无需重启面板。

## 安装

1. 从 Releases 下载 `MSLX.Plugin.QqBridge-*.dll`。
2. 放入面板 `plugins` 目录，重启面板。
3. 在实例设置的「群服互通」里填写 OneBot 与鹊桥参数，保存。

## 配置项

| 配置 | 说明 |
| --- | --- |
| OneBot WebSocket 地址 | 机器人端的正向 WS 地址 |
| Access Token | OneBot 鉴权 token，留空表示不鉴权 |
| 机器人 QQ | 仅用于展示 |
| 启用群服互通 | 实例级总开关 |
| 鹊桥 WebSocket 地址 | 该实例服务端的鹊桥地址 |
| 服务端名 | 连接时发送的 `x-self-name`，留空使用实例名 |
| 绑定 QQ 群号 | 与该实例互通的群 |
| 命令前缀 | 例如 `#`，`#list` 会被当作命令 |
| 在线玩家查询关键词 | 群内所有人发送该词即可查看在线列表（读取面板玩家数据，不含 Carpet 假人）；留空关闭，默认「在线玩家」 |
| 管理员 QQ | 允许执行命令的 QQ，每行一个 |
| 命令白名单前缀 | 非空时只允许这些前缀 |
| 命令黑名单前缀 | 默认拦截 `stop`、`restart`、`op`、`deop`、`ban`、`pardon`、`kick`、`whitelist` |
| 游戏 → 群格式 | 占位符 `{server}` `{player}` `{message}` |
| 群 → 游戏格式 | 占位符 `{nick}` `{qq}` `{message}` |

## 协议说明

- 连接鹊桥时使用 `x-self-name` 头声明服务端名。
- 接收事件：`post_type=message/sub_type=player_chat`、`post_type=notice/sub_type=player_join|player_quit|player_death|player_achievement`。
- 发送聊天：`{"action":"send_msg","params":{"message":[{"type":"text","data":{"text":"..."}}]}}`。
- 群内命令通过 MSLX 实例控制台服务下发，不依赖 RCON。

## 注意事项

- **服务端名必须与鹊桥 `config.yml` 的 `server_name` 完全一致**（区分大小写）。插件连接时会把该值放在 `x-self-name` 头里，与配置不符会被鹊桥直接断开，日志表现为「连接请求头中服务器名：xxx 错误，将断开连接」。留空时插件会回退到 MSLX 实例名，实例名通常不等于 `server_name`，所以建议显式填写。
- 面板与服务端不在同一台机器时，鹊桥地址要填服务端的可达地址，不能用 `127.0.0.1`。
- 鹊桥 `websocket_server.host` 保持 `127.0.0.1`。改成 `0.0.0.0` 必须同时设置 `access_token`，而本插件目前还不支持令牌鉴权，会连不上。
- 群内命令走面板的实例控制台，服务端无需开启 RCON。
- 命令前缀、管理员 QQ、黑白名单按实例独立生效；黑名单默认拦截 `stop`、`op`、`whitelist` 等高危指令。

## 从源码构建

```bash
dotnet restore
dotnet build -c Release
# 产物：bin/Release/net10.0/MSLX.Plugin.QqBridge.dll

cd Frontend
npm install --legacy-peer-deps
npm run build
```

## 致谢

- 协议参考：[17TheWord/QueQiao](https://github.com/17TheWord/QueQiao)、[nonebot-adapter-minecraft](https://github.com/17TheWord/nonebot-adapter-minecraft)
- 设计参考：[MineJPGcraft/UniBot](https://github.com/MineJPGcraft/UniBot)
