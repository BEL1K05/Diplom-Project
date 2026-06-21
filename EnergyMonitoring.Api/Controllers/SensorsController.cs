using System.Security.Claims;
using EnergyMonitoring.Application.DTOs;
using EnergyMonitoring.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnergyMonitoring.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize]
public class SensorsController : ControllerBase
{
    private readonly ISensorService _svc;

    public SensorsController(ISensorService svc)
    {
        _svc = svc;
    }

    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpPost("devices/{deviceId:guid}/sensor/connect")]
    public async Task<IActionResult> Connect(Guid deviceId, [FromBody] ConnectSensorRequest req)
    {
        try
        {
            return Ok(await _svc.ConnectAsync(deviceId, req, UserId));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost("devices/{deviceId:guid}/sensor/disconnect")]
    public async Task<IActionResult> Disconnect(Guid deviceId)
    {
        try
        {
            await _svc.DisconnectAsync(deviceId, UserId);
            return NoContent();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpGet("devices/{deviceId:guid}/sensor")]
    public async Task<IActionResult> GetByDevice(Guid deviceId)
    {
        var result = await _svc.GetByDeviceAsync(deviceId, UserId);
        return result == null ? NotFound() : Ok(result);
    }

    [HttpGet("sensors/{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var result = await _svc.GetByIdAsync(id);
        return result == null ? NotFound() : Ok(result);
    }
}