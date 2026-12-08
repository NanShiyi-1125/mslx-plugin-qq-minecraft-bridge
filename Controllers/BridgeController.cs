using Microsoft.AspNetCore.Mvc;
using MSLX.Plugin.QqBridge.Models;
using MSLX.Plugin.QqBridge.Services;

namespace MSLX.Plugin.QqBridge.Controllers;

[ApiController]
[Route("api/plugin/mslx-plugin-qq-minecraft-bridge/bridge")]
public class BridgeController : ControllerBase
{
    private readonly BridgeConfigService _configService;
    private readonly BridgeService _bridgeService;

    public BridgeController(BridgeConfigService configService, BridgeService bridgeService)
    {
        _configService = configService;
        _bridgeService = bridgeService;
    }

    [HttpGet("onebot-config")]
    public IActionResult GetOneBotConfig()
    {
        try
        {
            var config = _configService.GetOneBot();
            return Ok(new { code = 200, data = config, message = "获取成功" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { code = 400, message = ex.Message });
        }
    }

    [HttpPost("onebot-config")]
    public async Task<IActionResult> SaveOneBotConfig([FromBody] OneBotConfig config)
    {
        try
        {
            _configService.SaveOneBot(config);
            await _bridgeService.ReloadAsync();
            return Ok(new { code = 200, message = "配置已保存并重连" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { code = 400, message = ex.Message });
        }
    }

    [HttpGet("instance-config/{serverId}")]
    public IActionResult GetInstanceConfig(uint serverId)
    {
        try
        {
            var config = _configService.GetInstanceConfig(serverId);
            return Ok(new { code = 200, data = config, message = "获取成功" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { code = 400, message = ex.Message });
        }
    }

    [HttpPost("instance-config/{serverId}")]
    public async Task<IActionResult> SaveInstanceConfig(uint serverId, [FromBody] BridgeInstanceConfigDto dto)
    {
        try
        {
            _configService.SaveInstanceConfig(serverId, dto);
            await _bridgeService.ReloadAsync();
            return Ok(new { code = 200, message = "配置已保存并重连" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { code = 400, message = ex.Message });
        }
    }

    [HttpGet("status")]
    public IActionResult GetStatus()
    {
        try
        {
            return Ok(new { code = 200, data = _bridgeService.GetStatus(), message = "获取成功" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { code = 400, message = ex.Message });
        }
    }

    [HttpPost("test-group/{serverId}")]
    public async Task<IActionResult> TestGroup(uint serverId)
    {
        try
        {
            var ok = await _bridgeService.SendTestToGroupAsync(
                serverId,
                "【群服互通】这是一条来自 MSLX 面板的测试消息");

            return ok
                ? Ok(new { code = 200, message = "测试消息已发送" })
                : BadRequest(new { code = 400, message = "发送失败：OneBot 未连接或未配置群号" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { code = 400, message = ex.Message });
        }
    }
}
