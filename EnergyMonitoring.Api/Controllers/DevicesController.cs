using System.Security.Claims;
using EnergyMonitoring.Application.DTOs;
using EnergyMonitoring.Application.Interfaces;
using EnergyMonitoring.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnergyMonitoring.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize]
public class DevicesController : ControllerBase
{
    private readonly IDeviceService _svc;

    public DevicesController(IDeviceService svc)
    {
        _svc = svc;
    }

    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("buildings/{buildingId:guid}/devices")]
    public async Task<IActionResult> GetAll(
        Guid buildingId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] DeviceCategory? category = null,
        [FromQuery] DeviceStatus? status = null)
    {
        return Ok(await _svc.GetByBuildingAsync(buildingId, UserId, page, pageSize, category, status));
    }

    [HttpGet("devices/{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var result = await _svc.GetByIdAsync(id, UserId);
        return result == null ? NotFound() : Ok(result);
    }

    [HttpPost("buildings/{buildingId:guid}/devices")]
    public async Task<IActionResult> Create(Guid buildingId, [FromBody] CreateDeviceRequest req)
    {
        return Ok(await _svc.CreateAsync(buildingId, req, UserId));
    }

    [HttpPut("devices/{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateDeviceRequest req)
    {
        try
        {
            return Ok(await _svc.UpdateAsync(id, req, UserId));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpDelete("devices/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        try
        {
            await _svc.DeleteAsync(id, UserId);
            return NoContent();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPatch("devices/{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] DeviceStatus status)
    {
        try
        {
            return Ok(await _svc.UpdateStatusAsync(id, status, UserId));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }
}